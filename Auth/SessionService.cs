using System.Security.Cryptography;
using System.Text;
using ContactTogetherApi.Data;
using ContactTogetherApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ContactTogetherApi.Auth;

/// <summary>
/// <see cref="ISessionService"/> over <see cref="ApplicationDbContext"/>. Times are Thai local time
/// (<see cref="DateTime.Now"/>), like <c>TblService</c>.
/// </summary>
public class SessionService : ISessionService
{
    /// <summary>
    /// <c>HttpContext.Items</c> key holding the session expiry (<see cref="DateTime"/>) found by
    /// <see cref="ReSignAsync"/> for the current request.
    /// </summary>
    public const string SessionExpiresAtItem = "Session.ExpiresAt";

    public const string RemarkSuccess = "Success";

    private const int ServerNameMaxLength = 100; // TblSession.ServerName nvarchar(100)
    private const int IpAddressMaxLength = 50;   // IpAddress nvarchar(50) in both tables
    private const int UserNameMaxLength = 100;   // TblLoginHistory.UserName nvarchar(100)

    private readonly ApplicationDbContext _db;
    private readonly JwtSettings _jwt;
    private readonly SessionSettings _session;
    private readonly ILogger<SessionService> _logger;

    public SessionService(
        ApplicationDbContext db,
        IOptions<JwtSettings> jwt,
        IOptions<SessionSettings> session,
        ILogger<SessionService> logger)
    {
        _db = db;
        _jwt = jwt.Value;
        _session = session.Value;
        _logger = logger;
    }

    private TimeSpan IdleTimeout => TimeSpan.FromMinutes(Math.Max(1, _session.IdleMinutes));

    private TimeSpan MaxLifetime => TimeSpan.FromMinutes(Math.Max(1, _jwt.ExpiresMinutes));

    public async Task StartAsync(TblEmployee employee, AccessToken token, HttpContext httpContext, CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var ipAddress = GetClientIp(httpContext);

        _db.TblSessions.Add(new TblSession
        {
            // The jti is the session id, so ReSignAsync finds the row by primary key.
            Id = Guid.Parse(token.TokenId),
            EmployeeId = employee.Id ?? string.Empty,
            // A browser never sends its computer name; the User-Agent (browser and OS) is the closest.
            ServerName = Truncate(httpContext.Request.Headers.UserAgent.ToString(), ServerNameMaxLength),
            SessionTime = now,
            TokenHash = HashToken(token.Token),
            LastActiveAt = now,
            ExpiresAt = Earliest(now + IdleTimeout, now + MaxLifetime),
            IpAddress = ipAddress,
        });
        _db.TblLoginHistories.Add(NewHistory(employee, RemarkSuccess, ipAddress, now));

        // One SaveChanges is one transaction: both rows or neither.
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordFailedLoginAsync(TblEmployee employee, string remark, HttpContext httpContext, CancellationToken cancellationToken)
    {
        try
        {
            _db.TblLoginHistories.Add(NewHistory(employee, remark, GetClientIp(httpContext), DateTime.Now));
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Could not save the failed login of employee {EmployeeId}.", employee.Id);
        }
    }

    public async Task<DateTime?> ReSignAsync(Guid sessionId, string rawToken, bool extend, CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var session = await _db.TblSessions
            .AsNoTracking()
            .Where(s => s.Id == sessionId)
            .Select(s => new { s.TokenHash, s.SessionTime, s.LastActiveAt, s.ExpiresAt })
            .FirstOrDefaultAsync(cancellationToken);

        if (session is null || session.ExpiresAt < now || !HashMatches(session.TokenHash, rawToken))
        {
            return null;
        }

        if (!extend || now - session.LastActiveAt < TimeSpan.FromSeconds(Math.Max(0, _session.ReSignIntervalSeconds)))
        {
            return session.ExpiresAt;
        }

        var expiresAt = Earliest(now + IdleTimeout, session.SessionTime + MaxLifetime);

        // "ExpiresAt >= now" stops this from reviving a session that a logout ended in the meantime.
        var updated = await _db.TblSessions
            .Where(s => s.Id == sessionId && s.ExpiresAt >= now)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(s => s.LastActiveAt, now)
                    .SetProperty(s => s.ExpiresAt, expiresAt),
                cancellationToken);

        return updated == 0 ? null : expiresAt;
    }

    public async Task EndAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        await _db.TblSessions
            .Where(s => s.Id == sessionId && s.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.ExpiresAt, now), cancellationToken);
    }

    public async Task EndAllAsync(string employeeId, CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        await _db.TblSessions
            .Where(s => s.EmployeeId == employeeId && s.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.ExpiresAt, now), cancellationToken);
    }

    /// <summary>
    /// The caller's address: the first <c>X-Forwarded-For</c> entry when there is one (the frontend calls
    /// through its Vercel rewrite), else the connection's address. The header is not verified, so a
    /// client can fake it; treat the value as information only.
    /// </summary>
    public static string GetClientIp(HttpContext httpContext)
    {
        var forwarded = httpContext.Request.Headers["X-Forwarded-For"].ToString();
        var first = forwarded.Split(',', 2)[0].Trim();
        if (first.Length > 0)
        {
            return Truncate(first, IpAddressMaxLength);
        }

        var remote = httpContext.Connection.RemoteIpAddress;
        if (remote is null)
        {
            return string.Empty;
        }

        return Truncate((remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote).ToString(), IpAddressMaxLength);
    }

    /// <summary>SHA-256 of the token as 64 lower-case hex digits. The raw token is never stored.</summary>
    private static string HashToken(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(token)));

    private static bool HashMatches(string storedHash, string rawToken) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(storedHash),
            Encoding.ASCII.GetBytes(HashToken(rawToken)));

    private static TblLoginHistory NewHistory(TblEmployee employee, string remark, string ipAddress, DateTime now) => new()
    {
        EmployeeId = employee.Id ?? string.Empty,
        UserName = employee.UserName is null ? null : Truncate(employee.UserName, UserNameMaxLength),
        IpAddress = ipAddress,
        LoginDate = now,
        Remark = remark,
    };

    private static DateTime Earliest(DateTime a, DateTime b) => a < b ? a : b;

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}

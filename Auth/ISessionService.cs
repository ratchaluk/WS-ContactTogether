using ContactTogetherApi.Models;

namespace ContactTogetherApi.Auth;

/// <summary>
/// Login sessions in <c>TblSession</c> and the login log in <c>TblLoginHistory</c>. A session's id is
/// the token's <c>jti</c>. It expires after <see cref="SessionSettings.IdleMinutes"/> without a call, and
/// at the latest when the token does (<see cref="JwtSettings.ExpiresMinutes"/>).
/// </summary>
public interface ISessionService
{
    /// <summary>
    /// Saves a successful login: a new <c>TblSession</c> row for <paramref name="token"/> and a
    /// <c>Success</c> row in <c>TblLoginHistory</c>, in one transaction.
    /// </summary>
    Task StartAsync(TblEmployee employee, AccessToken token, HttpContext httpContext, CancellationToken cancellationToken);

    /// <summary>
    /// Logs a failed login of an existing employee in <c>TblLoginHistory</c>. A failure to save is logged,
    /// not thrown, so the caller still gets its 401.
    /// </summary>
    Task RecordFailedLoginAsync(TblEmployee employee, string remark, HttpContext httpContext, CancellationToken cancellationToken);

    /// <summary>
    /// ReSignToken: checks the session of the token, and when <paramref name="extend"/> is true moves
    /// its expiry forward (at most one UPDATE per <see cref="SessionSettings.ReSignIntervalSeconds"/>).
    /// </summary>
    /// <returns>When the session now expires (Thai local time), or <c>null</c> when it is missing,
    /// expired, logged out or belongs to another token.</returns>
    Task<DateTime?> ReSignAsync(Guid sessionId, string rawToken, bool extend, CancellationToken cancellationToken);

    /// <summary>Ends the session now (logout). The row stays for the record.</summary>
    Task EndAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>
    /// Ends every live session of the employee, so that the next call of each gets 401 and they log in again.
    /// For a change that the tokens already issued would hide, such as a new role.
    /// </summary>
    Task EndAllAsync(string employeeId, CancellationToken cancellationToken);
}

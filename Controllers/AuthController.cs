using System.Globalization;
using System.Security.Claims;
using ContactTogetherApi.Auth;
using ContactTogetherApi.Data;
using ContactTogetherApi.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ContactTogetherApi.Controllers;

[ApiController]
[Route("[controller]")]
public class AuthController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IPasswordVerifier _passwordVerifier;
    private readonly ITokenService _tokenService;
    private readonly ITokenRevocationStore _revocationStore;
    private readonly ISessionService _sessions;
    private readonly ILogger<AuthController> _logger;
    private readonly IHostEnvironment _environment;

    public AuthController(
        ApplicationDbContext db,
        IPasswordVerifier passwordVerifier,
        ITokenService tokenService,
        ITokenRevocationStore revocationStore,
        ISessionService sessions,
        ILogger<AuthController> logger,
        IHostEnvironment environment)
    {
        _db = db;
        _passwordVerifier = passwordVerifier;
        _tokenService = tokenService;
        _revocationStore = revocationStore;
        _sessions = sessions;
        _logger = logger;
        _environment = environment;
    }

    /// <summary>
    /// Authenticates an employee by user name and password and issues a JWT. Every attempt for an existing
    /// employee is logged in <c>TblLoginHistory</c>, and a success opens a <c>TblSession</c> row. The session
    /// expires after <c>Session:IdleMinutes</c> without a call (each authorized call extends it) and at the
    /// latest at <c>expiresAtUtc</c>.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EndpointSummary("เข้าสู่ระบบด้วยชื่อผู้ใช้และรหัสผ่าน รับ JWT")]
    [EndpointDescription("""
        ตรวจชื่อผู้ใช้และรหัสผ่านของพนักงาน (`TblEmployee`) แล้วออก JWT และเปิด session (`TblSession`)
        ทุกครั้งที่ login ของพนักงานที่มีอยู่จริงจะถูกบันทึกใน `TblLoginHistory` ทั้งสำเร็จและไม่สำเร็จ

        **Body** `userName`, `password` (บังคับทั้งคู่)

        **ผลลัพธ์** 200 `token`, `tokenType` (`Bearer`), `expiresAtUtc`, `employeeId`, `userName`, `roleId`
        ส่ง token ใน header `Authorization: Bearer <token>` ของทุก request (ใน Swagger: กดปุ่ม Authorize แล้ววาง token)

        **อายุ session** ไม่มีการเรียก API เกิน 60 นาที = หมดอายุ (ทุกการเรียกต่ออายุให้)
        และหมดแน่นอนที่ `expiresAtUtc` (12 ชั่วโมงหลัง login) หมดแล้วได้ 401 ต้อง login ใหม่

        **Error** 401 ชื่อผู้ใช้หรือรหัสผ่านผิด บัญชีถูกปิดใช้งาน หรือบัญชีหมดอายุ (`DateExpire`)
        · 500 บันทึก session ไม่สำเร็จ

        เอกสารเต็ม: `docs/Session.md`
        """)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        // The DB collation is Thai_100_CS_AI, so this comparison is case-sensitive in SQL.
        var employee = await _db.TblEmployees
            .AsNoTracking()
            .Where(e => e.IsEnable == "T")
            .FirstOrDefaultAsync(e => e.UserName == request.UserName, cancellationToken);

        if (employee is null || !_passwordVerifier.Verify(employee, request.Password))
        {
            _logger.LogInformation("Failed login attempt for user name {UserName}.", request.UserName);

            // TblLoginHistory.EmployeeId is NOT NULL, so an unknown user name is only logged above.
            if (employee is not null)
            {
                await _sessions.RecordFailedLoginAsync(employee, "Failed: wrong password", HttpContext, cancellationToken);
            }

            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Invalid user name or password."));
        }

        if (!IsFlagTrue(employee.IsEnable))
        {
            await _sessions.RecordFailedLoginAsync(employee, "Failed: account disabled", HttpContext, cancellationToken);
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "This account is disabled."));
        }

        if (IsExpired(employee.DateExpire))
        {
            await _sessions.RecordFailedLoginAsync(employee, "Failed: account expired", HttpContext, cancellationToken);
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "This account has expired."));
        }

        var token = _tokenService.CreateToken(employee);

        try
        {
            await _sessions.StartAsync(employee, token, HttpContext, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Without its TblSession row the token would be rejected on its first call anyway.
            _logger.LogError(ex, "Could not save the session of employee {EmployeeId}.", employee.Id);
            return StatusCode(StatusCodes.Status500InternalServerError, new MessageResponse(
                StatusCodes.Status500InternalServerError,
                "เกิดข้อผิดพลาดภายในระบบ"));
        }

        _logger.LogInformation("Employee {EmployeeId} logged in.", employee.Id);

        return Ok(new LoginResponse
        {
            StatusCode = StatusCodes.Status200OK,
            Token = token.Token,
            ExpiresAtUtc = token.ExpiresAtUtc,
            EmployeeId = employee.Id ?? string.Empty,
            UserName = employee.UserName ?? string.Empty,
            RoleId = employee.RoleId ?? string.Empty,
        });
    }

    /// <summary>
    /// Development only: hashes a password and checks it against the employee's stored password with
    /// the same check as <see cref="Login"/>. Answers 404 outside Development.
    /// </summary>
    [HttpPost("hash-password")]
    [AllowAnonymous]
    [EndpointSummary("(Development เท่านั้น) ทดสอบเข้ารหัสและตรวจรหัสผ่าน")]
    [EndpointDescription("""
        สำหรับนักพัฒนา: เข้ารหัส `password` แบบเดียวกับที่ระบบบันทึก และตรวจกับรหัสผ่านที่เก็บไว้ของ `userName`
        ด้วยวิธีเดียวกับ `login` ใช้ไล่ปัญหา login ไม่ผ่าน ไม่เปิด session และไม่บันทึกประวัติ login

        **Body** แบบเดียวกับ `login`

        **ผลลัพธ์** 200 `hash` (รหัสผ่านที่เข้ารหัสแล้ว), `userFound`, `storedFormat` (`hash`/`plaintext`/`empty`), `matches`

        นอก Development (เช่น production) ตอบ 404 เสมอ
        """)]
    [ProducesResponseType(typeof(PasswordCheckResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> HashPassword([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var employee = await _db.TblEmployees
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserName == request.UserName, cancellationToken);

        var stored = employee?.UserPassword;
        return Ok(new PasswordCheckResponse
        {
            Hash = _passwordVerifier.Hash(request.Password),
            UserFound = employee is not null,
            StoredFormat = employee is null ? null
                : string.IsNullOrEmpty(stored) ? "empty"
                : _passwordVerifier.IsHash(stored) ? "hash"
                : "plaintext",
            Matches = employee is not null && _passwordVerifier.Verify(employee, request.Password),
        });
    }

    /// <summary>
    /// Ends the session of the JWT presented in the Authorization header (<c>TblSession.ExpiresAt</c> = now)
    /// and revokes the token for the rest of its lifetime.
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    [EndpointSummary("ออกจากระบบ ยกเลิก token ที่ใช้อยู่")]
    [EndpointDescription("""
        ปิด session ของ token ใน header `Authorization` (`TblSession.ExpiresAt` = ตอนนี้)
        หลังจากนี้ token เดิมจะได้ 401 ทุก endpoint และ `Home/InboxStream` ที่เปิดอยู่จะถูกปิด

        **ผลลัพธ์** 200 ข้อความยืนยัน · **Error** 401 ไม่มี token หรือ token หมดอายุ/ออกจากระบบไปแล้ว
        """)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var tokenId = User.FindFirstValue(JwtRegisteredClaimNames.Jti);
        if (string.IsNullOrEmpty(tokenId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no jti claim and cannot be revoked."));
        }

        // The DB session ends it on every instance; the memory store also closes this instance's
        // open InboxStreams at their next heartbeat.
        if (Guid.TryParse(tokenId, out var sessionId))
        {
            await _sessions.EndAsync(sessionId, cancellationToken);
        }

        _revocationStore.Revoke(tokenId, GetExpiry());
        _logger.LogInformation(
            "Employee {EmployeeId} logged out, token {TokenId} revoked.",
            User.FindFirstValue(JwtRegisteredClaimNames.Sub),
            tokenId);

        return Ok(new MessageResponse(StatusCodes.Status200OK, "Logged out. This token is no longer valid."));
    }

    /// <summary>Expiry of the current token, from its <c>exp</c> claim (Unix seconds).</summary>
    private DateTime GetExpiry()
    {
        var exp = User.FindFirstValue(JwtRegisteredClaimNames.Exp);
        if (long.TryParse(exp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds))
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
        }

        // Should not happen - every issued token carries exp - but never revoke for less than the
        // longest lifetime the API hands out.
        return DateTime.UtcNow.AddDays(1);
    }

    /// <summary>
    /// <c>DateExpire</c> is <c>nvarchar</c>; empty means "never expires". A value that is set but
    /// cannot be parsed is treated as expired, so bad data locks an account rather than opening it.
    /// </summary>
    private static bool IsExpired(string? dateExpire)
    {
        if (string.IsNullOrWhiteSpace(dateExpire))
        {
            return false;
        }

        return !DateTime.TryParseExact(
                dateExpire.Trim(),
                [UserManagementController.LegacyDateFormat, "M/d/yyyy H:mm", "M/d/yyyy"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var expiry)
            || expiry < DateTime.Now;
    }

    /// <summary>
    /// The schema stores flags as <c>nvarchar(10)</c>, so accept the usual truthy spellings.
    /// </summary>
    private static bool IsFlagTrue(string? flag) =>
        flag is not null
        && (flag.Equals("1", StringComparison.OrdinalIgnoreCase)
            || flag.Equals("Y", StringComparison.OrdinalIgnoreCase)
            || flag.Equals("T", StringComparison.OrdinalIgnoreCase)
            || flag.Equals("true", StringComparison.OrdinalIgnoreCase)
            || flag.Equals("yes", StringComparison.OrdinalIgnoreCase));
}

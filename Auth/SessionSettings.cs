namespace ContactTogetherApi.Auth;

/// <summary>Bound from the "Session" configuration section (sliding sessions in <c>TblSession</c>).</summary>
public class SessionSettings
{
    public const string SectionName = "Session";

    /// <summary>
    /// A session expires after this many minutes without an authorized call. Every call moves the
    /// expiry forward again, up to <see cref="JwtSettings.ExpiresMinutes"/> after login.
    /// </summary>
    public int IdleMinutes { get; set; } = 60;

    /// <summary>
    /// <c>TblSession</c> is updated at most once per this many seconds per session, so a burst of calls
    /// costs one UPDATE. The expiry can therefore lag the last call by up to this long.
    /// </summary>
    public int ReSignIntervalSeconds { get; set; } = 60;
}

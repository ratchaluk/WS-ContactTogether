namespace ContactTogetherApi.Auth;

/// <summary>
/// The session is checked on this endpoint but not extended: calling it does not count as activity.
/// For connections the client opens by itself, such as <c>GET /Home/InboxStream</c> (EventSource
/// reconnects every 30 minutes), which would otherwise keep an idle page logged in forever.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class SkipSessionReSignAttribute : Attribute
{
}

using System.Security.Claims;
using ContactTogetherApi.Dtos;

namespace ContactTogetherApi.Auth;

/// <summary>
/// The page rights of a role (<c>TblRolePage</c> joined to <c>TblPage</c>), cached per role. The role is the
/// token's <c>role</c> claim, so it is the one the employee had at login.
/// </summary>
public interface IPagePermissionService
{
    /// <summary>
    /// The role and the pages it can open. Rows, pages and roles that are disabled give no rights, and an
    /// unknown role gives none. The result is shared through the cache: do not change it.
    /// </summary>
    Task<MyPermissionResponse> GetAsync(string? roleId, CancellationToken cancellationToken);

    /// <summary>Whether the user's role has the right, whatever <see cref="PermissionSettings.Enforce"/> says.</summary>
    Task<bool> HasRightAsync(ClaimsPrincipal user, string page, PageRight right, CancellationToken cancellationToken);

    /// <summary>
    /// Whether to let the request through: its user has the right on one of the pages, or rights are not
    /// enforced yet, in which case the missing right is logged.
    /// </summary>
    Task<bool> IsAllowedAsync(HttpContext httpContext, PageRight right, bool alwaysEnforce, params string[] pages);

    /// <summary>
    /// Forgets the cached rights of the role after they were saved. Other instances keep theirs until the
    /// cache expires.
    /// </summary>
    void Evict(string roleId);
}

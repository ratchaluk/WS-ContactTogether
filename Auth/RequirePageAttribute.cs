using Microsoft.AspNetCore.Authorization;

namespace ContactTogetherApi.Auth;

/// <summary>
/// The caller must be logged in and their role must have <see cref="Right"/> on <see cref="Page"/>
/// (<c>TblRolePage</c>), otherwise 403. While <see cref="PermissionSettings.Enforce"/> is off a missing right is
/// only logged; the token is required either way.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequirePageAttribute : AuthorizeAttribute, IAuthorizationRequirement, IAuthorizationRequirementData
{
    /// <param name="page">One of <see cref="PageCodes"/>.</param>
    /// <param name="right">The flag that must be <c>T</c>, besides <see cref="PageRight.Open"/>.</param>
    public RequirePageAttribute(string page, PageRight right = PageRight.Open)
    {
        Page = page;
        Right = right;
    }

    public string Page { get; }

    public PageRight Right { get; }

    /// <summary>A second page whose same right is enough on its own.</summary>
    public string? OrPage { get; set; }

    /// <summary>
    /// 403 even while <see cref="PermissionSettings.Enforce"/> is off. For actions that must never be open to
    /// everyone who is logged in, such as changing the rights themselves.
    /// </summary>
    public bool AlwaysEnforce { get; set; }

    /// <summary>Every page that grants access, for the check and for the text in Swagger.</summary>
    public string[] Pages => OrPage is null ? [Page] : [Page, OrPage];

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [this];
}

/// <summary>Checks <see cref="RequirePageAttribute"/> with <see cref="IPagePermissionService"/>.</summary>
public sealed class RequirePageHandler : AuthorizationHandler<RequirePageAttribute>
{
    private readonly IPagePermissionService _permissions;

    public RequirePageHandler(IPagePermissionService permissions)
    {
        _permissions = permissions;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        RequirePageAttribute requirement)
    {
        // Without a valid token the policy's "authenticated user" requirement already fails, which gives 401.
        if (context.User.Identity?.IsAuthenticated != true || context.Resource is not HttpContext httpContext)
        {
            return;
        }

        if (await _permissions.IsAllowedAsync(
                httpContext, requirement.Right, requirement.AlwaysEnforce, requirement.Pages))
        {
            context.Succeed(requirement);
        }
    }
}

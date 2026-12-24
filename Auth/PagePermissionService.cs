using System.Security.Claims;
using ContactTogetherApi.Data;
using ContactTogetherApi.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ContactTogetherApi.Auth;

/// <summary><see cref="IPagePermissionService"/> over <see cref="ApplicationDbContext"/> and the memory cache.</summary>
public class PagePermissionService : IPagePermissionService
{
    /// <summary>Text of every 403 for a missing page right. It can be shown to the user.</summary>
    public const string ForbiddenMessage = "ไม่มีสิทธิ์ใช้งานส่วนนี้";

    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    private readonly ApplicationDbContext _db;
    private readonly IMemoryCache _cache;
    private readonly PermissionSettings _settings;
    private readonly ILogger<PagePermissionService> _logger;

    public PagePermissionService(
        ApplicationDbContext db,
        IMemoryCache cache,
        IOptionsSnapshot<PermissionSettings> settings,
        ILogger<PagePermissionService> logger)
    {
        _db = db;
        _cache = cache;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<MyPermissionResponse> GetAsync(string? roleId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(roleId))
        {
            return new MyPermissionResponse();
        }

        if (_cache.TryGetValue(CacheKey(roleId), out MyPermissionResponse? cached) && cached is not null)
        {
            return cached;
        }

        var permission = await LoadAsync(roleId, cancellationToken);
        _cache.Set(CacheKey(roleId), permission, CacheDuration);
        return permission;
    }

    public async Task<bool> HasRightAsync(
        ClaimsPrincipal user,
        string page,
        PageRight right,
        CancellationToken cancellationToken)
    {
        var permission = await GetAsync(user.FindFirst(AuthClaimTypes.Role)?.Value, cancellationToken);

        // GetAsync only returns pages that can be opened.
        var rights = permission.Pages.Find(p => p.Code == page);
        return rights is not null && right switch
        {
            PageRight.Open => true,
            PageRight.Insert => rights.IsInsert == "T",
            PageRight.Update => rights.IsUpdate == "T",
            PageRight.Delete => rights.IsDelete == "T",
            _ => false,
        };
    }

    public async Task<bool> IsAllowedAsync(
        HttpContext httpContext,
        PageRight right,
        bool alwaysEnforce,
        params string[] pages)
    {
        foreach (var page in pages)
        {
            if (await HasRightAsync(httpContext.User, page, right, httpContext.RequestAborted))
            {
                return true;
            }
        }

        var allowed = !_settings.Enforce && !alwaysEnforce;
        _logger.LogWarning(
            "Employee {EmployeeId} (role {RoleId}) has no {Right} right on page {Pages} for {Endpoint}: {Outcome}.",
            httpContext.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value,
            httpContext.User.FindFirst(AuthClaimTypes.Role)?.Value,
            right,
            string.Join(" or ", pages),
            httpContext.GetEndpoint()?.DisplayName,
            allowed ? "let through, Permissions:Enforce is off" : "403");
        return allowed;
    }

    public void Evict(string roleId) => _cache.Remove(CacheKey(roleId));

    private static string CacheKey(string roleId) => $"RolePermission:{roleId}";

    private async Task<MyPermissionResponse> LoadAsync(string roleId, CancellationToken cancellationToken)
    {
        var role = await _db.TblRoles.AsNoTracking()
            .Where(r => r.Id == roleId && r.IsEnable == "T")
            .Select(r => new { r.Id, r.NameTh, r.NameEn })
            .FirstOrDefaultAsync(cancellationToken);
        if (role is null)
        {
            return new MyPermissionResponse { RoleId = roleId };
        }

        var rows = await (
            from rp in _db.TblRolePages.AsNoTracking()
            join p in _db.TblPages.AsNoTracking() on rp.PageId equals p.Id
            where rp.RoleId == role.Id && rp.IsEnable == "T" && rp.IsOpen == "T" && p.IsEnable == "T"
            orderby p.PageAdmin, p.PageFileName, rp.Created, rp.Id
            select new PagePermissionResponse
            {
                Code = p.PageFileName,
                NameTh = p.PageNameTh,
                NameEn = p.PageNameEn,
                PageAdmin = p.PageAdmin,
                IsOpen = rp.IsOpen,
                IsInsert = rp.IsInsert,
                IsUpdate = rp.IsUpdate,
                IsDelete = rp.IsDelete,
                IsSearch = rp.IsSearch,
                IsDownload = rp.IsDownload,
                IsPrint = rp.IsPrint,
                IsAdmin = rp.IsAdmin,
            })
            .ToListAsync(cancellationToken);

        return new MyPermissionResponse
        {
            RoleId = role.Id,
            RoleNameTh = role.NameTh,
            RoleNameEn = role.NameEn,

            // Nothing in the database stops a role from having two rows for one page. The oldest one counts.
            Pages = rows.DistinctBy(p => p.Code).ToList(),
        };
    }
}

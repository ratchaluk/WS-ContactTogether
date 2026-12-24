namespace ContactTogetherApi.Dtos;

/// <summary>
/// The caller's role and every page it can open (<c>GET /UserManagement/GetMyPermission</c>). No pages = the role
/// has no rights, is disabled or does not exist.
/// </summary>
public class MyPermissionResponse
{
    /// <summary><c>TblRole.Id</c> from the token. Null when the employee has no role.</summary>
    public string? RoleId { get; set; }

    public string? RoleNameTh { get; set; }

    public string? RoleNameEn { get; set; }

    /// <summary>Tabs, admin sub-menus and the pages behind neither, one entry per page.</summary>
    public List<PagePermissionResponse> Pages { get; set; } = [];
}

/// <summary>One page and the role's flags on it, each <c>T</c> or <c>F</c>.</summary>
public class PagePermissionResponse
{
    /// <summary><c>TblPage.PageFileName</c>, e.g. <c>Calls</c>. Match menus on this, not on the name.</summary>
    public string Code { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    /// <summary><c>T</c> for the admin tab and its sub-menus.</summary>
    public string PageAdmin { get; set; } = string.Empty;

    public string IsOpen { get; set; } = string.Empty;

    public string IsInsert { get; set; } = string.Empty;

    public string IsUpdate { get; set; } = string.Empty;

    public string IsDelete { get; set; } = string.Empty;

    public string IsSearch { get; set; } = string.Empty;

    public string IsDownload { get; set; } = string.Empty;

    public string IsPrint { get; set; } = string.Empty;

    public string IsAdmin { get; set; } = string.Empty;
}

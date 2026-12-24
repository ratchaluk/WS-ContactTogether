namespace ContactTogetherApi.Dtos;

/// <summary>A role's rights on every enabled page, for the admin page's Role Page menu.</summary>
public class RolePageResponse
{
    public string RoleId { get; set; } = string.Empty;

    public string RoleNameTh { get; set; } = string.Empty;

    public string? RoleNameEn { get; set; }

    public List<RolePageItemResponse> Pages { get; set; } = [];
}

/// <summary>One enabled page and the role's flags on it, all <c>F</c> when the role has no row for it.</summary>
public class RolePageItemResponse : PagePermissionResponse
{
    /// <summary><c>TblPage.Id</c>, the value <c>PUT /Admin/UpdateRolePage</c> takes.</summary>
    public string PageId { get; set; } = string.Empty;

    /// <summary>Whether the role has a <c>TblRolePage</c> row for the page.</summary>
    public bool HasRow { get; set; }
}

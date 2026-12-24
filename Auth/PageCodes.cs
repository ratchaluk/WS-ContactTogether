namespace ContactTogetherApi.Auth;

/// <summary>
/// Codes of the pages a role can be given rights to: <c>TblPage.PageFileName</c>, compared letter for letter.
/// The rights themselves are rows of <c>TblRolePage</c>. A new page needs a row in <c>TblPage</c> as well.
/// </summary>
public static class PageCodes
{
    // Sub-menus of the admin tab, each guarding its own actions of AdminController / UserManagementController.
    public const string Broadcast = "Broadcast";
    public const string Category = "Category";
    public const string Channel = "Channel";
    public const string Employee = "Employee";
    public const string Gender = "Gender";
    public const string Group = "Group";
    public const string Level = "Level";
    public const string Organization = "Organization";
    public const string Page = "Page";
    public const string Role = "Role";
    public const string RolePage = "RolePage";
    public const string Status = "Status";

    /// <summary>ยกเลิกเคส, <c>POST /Services/CancelServices</c>. Added by docs/sql/patch-role-permission.sql.</summary>
    public const string CancelCase = "CancelCase";

    /// <summary>ตรวจข้อมูล, <c>GET /Admin/Secret/*</c>. Added by docs/sql/patch-role-permission.sql.</summary>
    public const string Secret = "Secret";

    /// <summary>The รายงาน tab, all of <c>ReportController</c>.</summary>
    public const string Report = "Report";
}

/// <summary>
/// The flags of <c>TblRolePage</c> the API checks. Every right also needs <see cref="Open"/>, as in the legacy
/// application, which never showed the buttons of a page that could not be opened.
/// </summary>
public enum PageRight
{
    Open,
    Insert,
    Update,
    Delete,
}

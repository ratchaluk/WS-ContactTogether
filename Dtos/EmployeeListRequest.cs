using System.ComponentModel;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Query string of <c>GET /UserManagement/GetAllEmployee</c>. An employee must match every filter sent;
/// without filters, every employee is listed. Text filters match any part of the value and ignore case.
/// </summary>
public class EmployeeListRequest
{
    /// <summary>Part of <c>TblEmployee.UserName</c>.</summary>
    public string? UserName { get; set; }

    /// <summary>Part of the Thai or English first name.</summary>
    public string? Firstname { get; set; }

    /// <summary>Part of the Thai or English last name.</summary>
    public string? Lastname { get; set; }

    /// <summary>
    /// Part of the user name or of the Thai full name (salutation, first name, last name). Not case-sensitive,
    /// and spaces in the name are ignored, so <c>นายสมชาย ใจดี</c> matches however it is spaced.
    /// </summary>
    public string? Search { get; set; }

    /// <summary><c>T</c> = enabled only, <c>F</c> = disabled only, not sent = both.</summary>
    public string? IsEnable { get; set; }

    /// <summary><c>TblUserGroup.GroupId</c>: direct members of that group only, not of its sub-groups.</summary>
    public int? GroupId { get; set; }

    /// <summary>Page to return, starting at 1.</summary>
    [DefaultValue(1)]
    public int PageNumber { get; set; } = 1;

    /// <summary>Rows per page, 1 to 100.</summary>
    [DefaultValue(20)]
    public int PageSize { get; set; } = 20;
}

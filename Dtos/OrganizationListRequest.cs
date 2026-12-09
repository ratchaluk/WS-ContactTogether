using System.ComponentModel;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Query string of <c>GET /Admin/GetOrganization</c>. A row must match every filter sent; without filters, every
/// organization is listed, disabled ones included.
/// </summary>
public class OrganizationListRequest
{
    /// <summary>
    /// Part of the Thai or English name. Not case-sensitive. Matches the row itself only: a matching sub-organization
    /// is listed without its main organization (whose name is in <c>refNameTh</c>).
    /// </summary>
    public string? Search { get; set; }

    /// <summary>
    /// A main organization's id: that organization and its sub-organizations (every row whose <c>RefId</c> is it).
    /// </summary>
    public string? RefId { get; set; }

    /// <summary><c>T</c> = enabled only, <c>F</c> = disabled only, not sent = both.</summary>
    public string? IsEnable { get; set; }

    /// <summary>Page to return, starting at 1.</summary>
    [DefaultValue(1)]
    public int PageNumber { get; set; } = 1;

    /// <summary>Rows per page, 1 to 100.</summary>
    [DefaultValue(20)]
    public int PageSize { get; set; } = 20;
}

using System.ComponentModel;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Query string of <c>GET /Admin/Secret/Contacts</c>. A row must match every filter sent; without filters, every
/// contact (call) is listed.
/// </summary>
public class SecretContactListRequest
{
    /// <summary><c>TblContact.ID</c>, exactly.</summary>
    public string? Id { get; set; }

    /// <summary><c>TblEmployee.Id</c> of the agent who took the call (<c>CreatedBy</c>).</summary>
    public string? CreatedBy { get; set; }

    /// <summary>Earliest <c>ContactStart</c>, Thai local time such as <c>2026-12-10T00:00:00</c>. Included.</summary>
    public DateTime? From { get; set; }

    /// <summary>Latest <c>ContactStart</c>, Thai local time. Included.</summary>
    public DateTime? To { get; set; }

    /// <summary><c>IsService</c>: <c>T</c> or <c>F</c>, not sent = both.</summary>
    public string? IsService { get; set; }

    /// <summary>Page to return, starting at 1.</summary>
    [DefaultValue(1)]
    public int PageNumber { get; set; } = 1;

    /// <summary>Rows per page, 1 to 100.</summary>
    [DefaultValue(20)]
    public int PageSize { get; set; } = 20;
}

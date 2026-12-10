using System.ComponentModel;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Query string of <c>GET /Admin/Secret/Services</c>. A row must match every filter sent; without filters, every
/// service is listed, disabled ones included.
/// </summary>
public class SecretServiceListRequest
{
    /// <summary>Part of <c>Code</c> (the service number), as typed.</summary>
    public string? Code { get; set; }

    /// <summary><c>TblEmployee.Id</c> of the creator (<c>CreatedBy</c>).</summary>
    public string? CreatedBy { get; set; }

    /// <summary>Earliest <c>Created</c>, Thai local time such as <c>2026-12-10T00:00:00</c>. Included.</summary>
    public DateTime? From { get; set; }

    /// <summary>Latest <c>Created</c>, Thai local time. Included.</summary>
    public DateTime? To { get; set; }

    /// <summary><c>T</c> = enabled only, <c>F</c> = disabled only, not sent = both.</summary>
    public string? IsEnable { get; set; }

    /// <summary>Page to return, starting at 1.</summary>
    [DefaultValue(1)]
    public int PageNumber { get; set; } = 1;

    /// <summary>Rows per page, 1 to 100.</summary>
    [DefaultValue(20)]
    public int PageSize { get; set; } = 20;
}

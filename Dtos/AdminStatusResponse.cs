namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblStatus</c>, disabled ones included, for the admin page's สถานะ menu.</summary>
public class AdminStatusResponse
{
    public string Id { get; set; } = string.Empty;

    /// <summary>The main status's id. A main status points at itself (<c>refId == id</c>).</summary>
    public string RefId { get; set; } = string.Empty;

    /// <summary><c>SERVICE</c> (of a service request) or <c>ACTIVITY</c> (of an operation).</summary>
    public string StatusType { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    /// <summary>The kind of state: <c>OPEN</c>, <c>PENDING</c>, <c>CLOSE</c> or <c>CANCEL</c>.</summary>
    public string IsType { get; set; } = string.Empty;

    /// <summary>
    /// <c>T</c> or <c>F</c>. At most one is <c>T</c> among the main statuses of a type, and among the
    /// sub-statuses of a main status.
    /// </summary>
    public string IsDefault { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsEnable { get; set; } = string.Empty;
}

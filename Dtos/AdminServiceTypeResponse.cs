namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblCategory</c>, disabled ones included, for the admin page's ประเภท menu.</summary>
public class AdminServiceTypeResponse
{
    public string Id { get; set; } = string.Empty;

    /// <summary>The parent category's id. A main category points at itself (<c>refId == id</c>).</summary>
    public string RefId { get; set; } = string.Empty;

    /// <summary><c>SERVICE</c> (of a service), <c>CONTACT</c> (of a call) or <c>ACTIVITY</c> (of an operation).</summary>
    public string CategoryType { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    public string? Remark { get; set; }

    /// <summary><c>T</c> or <c>F</c>. Several siblings are <c>T</c> in the legacy data.</summary>
    public string IsDefault { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsEnable { get; set; } = string.Empty;
}

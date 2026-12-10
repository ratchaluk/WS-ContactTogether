namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblOrganization</c>, disabled ones included, for the admin page's หน่วยงาน menu.</summary>
public class AdminOrganizationResponse
{
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// The main organization (กระทรวง). A main organization points at itself (<c>refId == id</c>); a
    /// sub-organization (กรม) points at its main organization. There are exactly these two levels.
    /// </summary>
    public string RefId { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    public string? Remark { get; set; }

    /// <summary><c>T</c> or <c>F</c>. No row is <c>T</c> in the legacy data, and nothing reads it yet.</summary>
    public string IsDefault { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsEnable { get; set; } = string.Empty;
}

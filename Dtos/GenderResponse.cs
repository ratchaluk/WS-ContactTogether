namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblGender</c>, for the gender drop-down and the admin page.</summary>
public class GenderResponse
{
    /// <summary><c>TblGender.Id</c>, the value to send back as <c>GenderId</c>.</summary>
    public string Id { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    /// <summary>"T" for the entry the drop-down selects by default, otherwise "F" (a string flag, as in the table).</summary>
    public string IsDefault { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>. Always <c>T</c> unless <c>GetGender</c> was asked for disabled rows.</summary>
    public string IsEnable { get; set; } = string.Empty;
}

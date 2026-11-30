namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblGender</c>, disabled ones included, for the admin page's เพศ menu.</summary>
public class AdminGenderResponse
{
    public string Id { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    /// <summary><c>T</c> or <c>F</c>. At most one row is <c>T</c>.</summary>
    public string IsDefault { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsEnable { get; set; } = string.Empty;
}

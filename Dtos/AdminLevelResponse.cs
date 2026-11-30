namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblLevel</c>, disabled ones included, for the admin page's ระดับ menu.</summary>
public class AdminLevelResponse
{
    public string Id { get; set; } = string.Empty;

    /// <summary><c>SEVERITY</c>, <c>PRIORITY</c> or <c>SECRET</c>.</summary>
    public string LevelType { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    /// <summary>The rank within the type; lists are sorted by it. See <see cref="LevelResponse.Multiplier"/>.</summary>
    public float? Multiplier { get; set; }

    /// <summary><c>T</c> or <c>F</c>. At most one row of a type is <c>T</c>.</summary>
    public string IsDefault { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsEnable { get; set; } = string.Empty;
}

using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>POST /Admin/AddLevel</c>. The new level is enabled.</summary>
public class CreateLevelRequest
{
    /// <summary><c>SEVERITY</c>, <c>PRIORITY</c> or <c>SECRET</c>. Cannot be changed later.</summary>
    [Required]
    [RegularExpression("^(SEVERITY|PRIORITY|SECRET)$")]
    public string? LevelType { get; set; }

    [Required]
    [MaxLength(200)]
    public string? NameTh { get; set; }

    /// <summary>Null or empty stores <see cref="NameTh"/>, as the legacy application did.</summary>
    [MaxLength(200)]
    public string? NameEn { get; set; }

    /// <summary>The rank within the type; lists are sorted by it.</summary>
    [Required]
    [Range(0d, 999d)]
    public float? Multiplier { get; set; }

    /// <summary><c>T</c> or <c>F</c>. <c>T</c> takes the default away from the level of the type that has it.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDefault { get; set; } = "F";
}

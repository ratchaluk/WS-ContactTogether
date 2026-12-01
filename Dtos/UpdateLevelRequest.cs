using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Body of <c>PUT /Admin/UpdateLevel</c>. Every field is replaced, so all but <see cref="NameEn"/> are
/// required. The <c>LevelType</c> of a level cannot be changed.
/// </summary>
public class UpdateLevelRequest
{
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
    public string? IsDefault { get; set; }

    /// <summary><c>T</c> = enabled, <c>F</c> = disabled.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsEnable { get; set; }
}

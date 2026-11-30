using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Body of <c>PUT /ListOfValues/UpdateGroup</c>. Every field is replaced, so all are required. A group
/// cannot be moved to another main group.
/// </summary>
public class UpdateGroupRequest
{
    [Required]
    [MaxLength(100)]
    public string? Name { get; set; }

    /// <summary><c>T</c> or <c>F</c>.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDefault { get; set; }

    /// <summary><c>T</c> = enabled, <c>F</c> = disabled.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsEnable { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>POST /ListOfValues/AddGroup</c>. The new group is enabled.</summary>
public class CreateGroupRequest
{
    /// <summary>The main group to add a sub-group to. Null or empty creates a main group.</summary>
    public string? RefId { get; set; }

    [Required]
    [MaxLength(100)]
    public string? Name { get; set; }

    /// <summary><c>T</c> or <c>F</c>.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDefault { get; set; } = "F";
}

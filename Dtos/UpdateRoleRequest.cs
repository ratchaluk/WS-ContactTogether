using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Body of <c>PUT /Admin/UpdateRole</c>. Every field is replaced, so all but <see cref="NameEn"/> are required.
/// </summary>
public class UpdateRoleRequest
{
    [Required]
    [MaxLength(200)]
    public string? NameTh { get; set; }

    /// <summary>Null or empty stores <see cref="NameTh"/>, as the legacy application did.</summary>
    [MaxLength(200)]
    public string? NameEn { get; set; }

    /// <summary>An enabled <c>TblLevel.Id</c> of type <c>SECRET</c>, or the role's current value.</summary>
    [Required]
    [MaxLength(50)]
    public string? LevelSecretId { get; set; }

    /// <summary><c>T</c> or <c>F</c>. <c>T</c> takes the default away from the role that has it.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDefault { get; set; }

    /// <summary><c>T</c> or <c>F</c>. Stored only, it gives no rights.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsAdmin { get; set; }

    /// <summary><c>T</c> = enabled, <c>F</c> = disabled.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsEnable { get; set; }
}

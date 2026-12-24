using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>POST /Admin/AddRole</c>. The new role is enabled and has no page rights yet.</summary>
public class CreateRoleRequest
{
    [Required]
    [MaxLength(200)]
    public string? NameTh { get; set; }

    /// <summary>Null or empty stores <see cref="NameTh"/>, as the legacy application did.</summary>
    [MaxLength(200)]
    public string? NameEn { get; set; }

    /// <summary>An enabled <c>TblLevel.Id</c> of type <c>SECRET</c>.</summary>
    [Required]
    [MaxLength(50)]
    public string? LevelSecretId { get; set; }

    /// <summary><c>T</c> or <c>F</c>. <c>T</c> takes the default away from the role that has it.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDefault { get; set; } = "F";

    /// <summary><c>T</c> or <c>F</c>. Stored only, it gives no rights.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsAdmin { get; set; } = "F";
}

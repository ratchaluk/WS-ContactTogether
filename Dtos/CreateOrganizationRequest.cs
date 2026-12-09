using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>POST /Admin/AddOrganization</c>. The new organization is enabled.</summary>
public class CreateOrganizationRequest
{
    /// <summary>
    /// The enabled main organization to add this one under. Null or empty creates a main organization.
    /// Cannot be changed later.
    /// </summary>
    public string? RefId { get; set; }

    [Required]
    [MaxLength(200)]
    public string? NameTh { get; set; }

    /// <summary>Null or empty stores <see cref="NameTh"/>, as the legacy application did.</summary>
    [MaxLength(200)]
    public string? NameEn { get; set; }

    [MaxLength(255)]
    public string? Remark { get; set; }

    /// <summary><c>T</c> or <c>F</c>. <c>T</c> takes the default away from the siblings.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDefault { get; set; } = "F";
}

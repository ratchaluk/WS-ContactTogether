using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>POST /Admin/AddServiceType</c>. The new category is enabled.</summary>
public class CreateServiceTypeRequest
{
    /// <summary>The category to add this one under. Null or empty creates a main category.</summary>
    public string? RefId { get; set; }

    /// <summary><c>SERVICE</c>, <c>CONTACT</c> or <c>ACTIVITY</c>, the same as the parent's. Cannot be changed later.</summary>
    [Required]
    [RegularExpression("^(SERVICE|CONTACT|ACTIVITY)$")]
    public string? CategoryType { get; set; }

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

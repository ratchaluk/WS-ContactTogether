using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>POST /ListOfValues/AddGender</c>. The new gender is enabled.</summary>
public class CreateGenderRequest
{
    [Required]
    [MaxLength(200)]
    public string? NameTh { get; set; }

    /// <summary>Null or empty stores <see cref="NameTh"/>, as the legacy application did.</summary>
    [MaxLength(200)]
    public string? NameEn { get; set; }

    /// <summary><c>T</c> or <c>F</c>. <c>T</c> takes the default away from the gender that has it.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDefault { get; set; } = "F";
}

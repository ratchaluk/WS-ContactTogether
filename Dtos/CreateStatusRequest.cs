using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>POST /Admin/AddStatus</c>. The new status is enabled.</summary>
public class CreateStatusRequest
{
    /// <summary>The main status to add a sub-status to. Null or empty creates a main status.</summary>
    public string? RefId { get; set; }

    /// <summary><c>SERVICE</c> or <c>ACTIVITY</c>, the same as the main status's.</summary>
    [Required]
    [RegularExpression("^(SERVICE|ACTIVITY)$")]
    public string? StatusType { get; set; }

    [Required]
    [MaxLength(200)]
    public string? NameTh { get; set; }

    /// <summary>Null or empty stores <see cref="NameTh"/>, as the legacy application did.</summary>
    [MaxLength(200)]
    public string? NameEn { get; set; }

    /// <summary>What the status means: <c>OPEN</c>, <c>PENDING</c>, <c>CLOSE</c> or <c>CANCEL</c>. Cannot be changed later.</summary>
    [Required]
    [RegularExpression("^(OPEN|PENDING|CLOSE|CANCEL)$")]
    public string? IsType { get; set; }

    /// <summary><c>T</c> or <c>F</c>. <c>T</c> takes the default away from the sibling that has it.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDefault { get; set; } = "F";
}

using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>POST /Admin/AddChannel</c>. The new channel is enabled.</summary>
public class CreateChannelRequest
{
    [Required]
    [MaxLength(200)]
    public string? NameTh { get; set; }

    /// <summary>Null or empty stores <see cref="NameTh"/>, as the legacy application did.</summary>
    [MaxLength(200)]
    public string? NameEn { get; set; }

    /// <summary><c>T</c> or <c>F</c>. <c>T</c> takes the default away from the channel that has it.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDefault { get; set; } = "F";

    /// <summary>Regular expression that checks the contact detail on the call page. Null or empty = no check.</summary>
    [MaxLength(255)]
    public string? Remark { get; set; }
}

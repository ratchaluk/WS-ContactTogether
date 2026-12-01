using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Body of <c>PUT /Admin/UpdateChannel</c>. Every field is replaced, so all but <see cref="NameEn"/>
/// and <see cref="Remark"/> are required.
/// </summary>
public class UpdateChannelRequest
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
    public string? IsDefault { get; set; }

    /// <summary><c>T</c> = enabled, <c>F</c> = disabled.</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsEnable { get; set; }

    /// <summary>Regular expression that checks the contact detail on the call page. Null keeps it, empty clears it.</summary>
    [MaxLength(255)]
    public string? Remark { get; set; }
}

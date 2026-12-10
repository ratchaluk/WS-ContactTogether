using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Body of <c>PUT /Admin/UpdateBroadcast</c>. Fields are replaced as in <see cref="CreateBroadcastRequest"/>,
/// except the ones whose null means "keep": <see cref="Seq"/>, <see cref="BroadcastType"/>, <see cref="Remark"/>
/// and <see cref="GroupIds"/>.
/// </summary>
public class UpdateBroadcastRequest
{
    /// <summary>New position among the enabled broadcasts, from 1. Null keeps its place.</summary>
    [Range(1, 10000)]
    public int? Seq { get; set; }

    [Required]
    [MaxLength(250)]
    public string? TitleTh { get; set; }

    /// <summary>Null or empty stores <see cref="TitleTh"/>.</summary>
    [MaxLength(250)]
    public string? TitleEn { get; set; }

    [Required]
    [MaxLength(BroadcastLimits.MaxDescriptionLength)]
    public string? DescriptionTh { get; set; }

    /// <summary>Null or empty stores <see cref="DescriptionTh"/>.</summary>
    [MaxLength(BroadcastLimits.MaxDescriptionLength)]
    public string? DescriptionEn { get; set; }

    [Required]
    public DateOnly? DateStart { get; set; }

    /// <summary>Null = no end.</summary>
    public DateOnly? DateExpire { get; set; }

    /// <summary>Null keeps it, empty clears it.</summary>
    [MaxLength(50)]
    public string? BroadcastType { get; set; }

    /// <summary>Null keeps it, empty clears it.</summary>
    [MaxLength(255)]
    public string? Remark { get; set; }

    /// <summary><c>T</c> = enabled, <c>F</c> = disabled (leaves the order).</summary>
    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsEnable { get; set; }

    /// <summary>The groups after the update. Null keeps them, an empty list = shown to everyone.</summary>
    public List<string?>? GroupIds { get; set; }
}

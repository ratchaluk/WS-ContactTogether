using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Body of <c>POST /Admin/AddBroadcast</c>. The descriptions are HTML from the admin page's rich-text editor,
/// stored as sent; the page that shows them must sanitize them.
/// </summary>
public class CreateBroadcastRequest
{
    /// <summary>
    /// Position among the enabled broadcasts, from 1. Null or larger than their count puts it last; the others
    /// move down to make room.
    /// </summary>
    [Range(1, 10000)]
    public int? Seq { get; set; }

    [Required]
    [MaxLength(250)]
    public string? TitleTh { get; set; }

    /// <summary>Null or empty stores <see cref="TitleTh"/>, as the legacy application did.</summary>
    [MaxLength(250)]
    public string? TitleEn { get; set; }

    [Required]
    [MaxLength(BroadcastLimits.MaxDescriptionLength)]
    public string? DescriptionTh { get; set; }

    /// <summary>Null or empty stores <see cref="DescriptionTh"/>, as the legacy application did.</summary>
    [MaxLength(BroadcastLimits.MaxDescriptionLength)]
    public string? DescriptionEn { get; set; }

    /// <summary>First day it is shown, <c>yyyy-MM-dd</c>.</summary>
    [Required]
    public DateOnly? DateStart { get; set; }

    /// <summary>Last day it is shown (included), <c>yyyy-MM-dd</c>. Null = no end. Not before <see cref="DateStart"/>.</summary>
    public DateOnly? DateExpire { get; set; }

    /// <summary>Free text the legacy page offered (<c>varchar(50)</c>). Nothing reads it.</summary>
    [MaxLength(50)]
    public string? BroadcastType { get; set; }

    [MaxLength(255)]
    public string? Remark { get; set; }

    /// <summary>
    /// <c>TblUserGroup.GroupId</c>s, as <c>GET /ListOfValues/GetEmployeeGroup</c> lists them. Null or empty = shown
    /// to everyone; otherwise only to members of one of these groups.
    /// </summary>
    public List<string?>? GroupIds { get; set; }
}

/// <summary>Limits shared by the broadcast requests.</summary>
public static class BroadcastLimits
{
    /// <summary>The column is <c>nvarchar(max)</c>; this keeps a pasted picture from filling it.</summary>
    public const int MaxDescriptionLength = 50000;
}

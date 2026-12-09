namespace ContactTogetherApi.Dtos;

/// <summary>A broadcast (<c>TblBroadcast</c>) as the admin page edits it, disabled ones included.</summary>
public class AdminBroadcastResponse
{
    public string Id { get; set; } = string.Empty;

    /// <summary>Position among the enabled broadcasts, from 1. A disabled one keeps the number it last had.</summary>
    public int? Seq { get; set; }

    public string TitleTh { get; set; } = string.Empty;

    public string? TitleEn { get; set; }

    /// <summary>HTML. Sanitize it before rendering.</summary>
    public string DescriptionTh { get; set; } = string.Empty;

    /// <summary>HTML. Sanitize it before rendering.</summary>
    public string? DescriptionEn { get; set; }

    /// <summary>First day it is shown, <c>yyyy-MM-dd</c>.</summary>
    public DateOnly DateStart { get; set; }

    /// <summary>Last day it is shown (included), <c>yyyy-MM-dd</c>. Null = no end.</summary>
    public DateOnly? DateExpire { get; set; }

    public string? BroadcastType { get; set; }

    public string? Remark { get; set; }

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsEnable { get; set; } = string.Empty;

    /// <summary>Who sees it. Empty = everyone.</summary>
    public List<BroadcastGroupItemResponse> Groups { get; set; } = [];

    /// <summary>Thai local time of the last change.</summary>
    public DateTime Updated { get; set; }
}

/// <summary>A group a broadcast is shown to (<c>TblBroadcastGroup</c> + <c>TblUserGroup</c>).</summary>
public class BroadcastGroupItemResponse
{
    /// <summary><c>TblUserGroup.GroupId</c> as text; send it back in <c>groupIds</c>.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Empty when the group no longer exists.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c> (<c>TblUserGroup.Enable</c>); a disabled group keeps its members.</summary>
    public string IsEnable { get; set; } = string.Empty;
}

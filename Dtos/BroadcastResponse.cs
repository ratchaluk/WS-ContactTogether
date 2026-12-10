namespace ContactTogetherApi.Dtos;

/// <summary>A broadcast the caller should see now (<c>GET /ListOfValues/GetBroadcast</c>).</summary>
public class BroadcastResponse
{
    public string Id { get; set; } = string.Empty;

    public int? Seq { get; set; }

    public string TitleTh { get; set; } = string.Empty;

    public string? TitleEn { get; set; }

    /// <summary>HTML. Sanitize it before rendering.</summary>
    public string DescriptionTh { get; set; } = string.Empty;

    /// <summary>HTML. Sanitize it before rendering.</summary>
    public string? DescriptionEn { get; set; }

    public DateOnly DateStart { get; set; }

    public DateOnly? DateExpire { get; set; }

    /// <summary>True for the first 4 days (the start day and the 3 after it), when the legacy page marked it new.</summary>
    public bool IsNew { get; set; }
}

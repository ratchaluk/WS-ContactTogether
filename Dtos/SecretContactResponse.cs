namespace ContactTogetherApi.Dtos;

/// <summary>
/// A <c>TblContact</c> row (one call) for <c>/Admin/Secret/*</c>: every column as stored, and next to each id the
/// name it points at (null when the id is null or matches no row).
/// </summary>
public class SecretContactResponse
{
    public string? Id { get; set; }

    /// <summary>The caller's number.</summary>
    public string? ContactDetail { get; set; }

    public string? CategoryId { get; set; }
    /// <summary><c>TblCategory.NameTh</c>.</summary>
    public string? CategoryName { get; set; }

    public string? ChannelId { get; set; }
    /// <summary><c>TblChannel.NameTh</c>.</summary>
    public string? ChannelName { get; set; }

    public Guid? RegionId { get; set; }
    /// <summary><c>TblRegion.RegionName</c>.</summary>
    public string? RegionName { get; set; }

    public string? MenuIvr { get; set; }
    public string? IsService { get; set; }

    public DateTime? ContactStart { get; set; }
    public DateTime? ContactEnd { get; set; }

    public string? CreatedBy { get; set; }
    public string? CreatedByName { get; set; }
}

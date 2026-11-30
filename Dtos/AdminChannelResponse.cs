namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblChannel</c>, disabled ones included, for the admin page's ช่องทางติดต่อ menu.</summary>
public class AdminChannelResponse
{
    public string Id { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    /// <summary><c>T</c> or <c>F</c>. At most one row is <c>T</c>.</summary>
    public string IsDefault { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsEnable { get; set; } = string.Empty;

    /// <summary>Regular expression that checks the contact detail, empty or null = no check.</summary>
    public string? Remark { get; set; }
}

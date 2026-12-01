namespace ContactTogetherApi.Dtos;

/// <summary>ภูมิภาค (<c>TblRegion</c>) ของเบอร์โทร</summary>
public class RegionByPhoneNoResponse
{
    /// <summary><c>TblRegion.Id</c></summary>
    public Guid RegionId { get; set; }

    public string RegionName { get; set; } = string.Empty;
}

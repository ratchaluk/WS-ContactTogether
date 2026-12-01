namespace ContactTogetherApi.Dtos;

/// <summary>รายการติดต่อที่ <c>AddNewAccount</c> บันทึก: <see cref="AccountContactResponse"/> พร้อมภูมิภาค</summary>
public class CreatedAccountContactResponse : AccountContactResponse
{
    /// <summary><c>TblRegion.Id</c>; <c>null</c> = หาภูมิภาคไม่พบ</summary>
    public Guid? RegionId { get; set; }

    public string? RegionName { get; set; }
}

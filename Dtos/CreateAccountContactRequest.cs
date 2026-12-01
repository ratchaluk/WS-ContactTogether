using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// รายการติดต่อของ <c>AddNewAccount</c>: <see cref="AccountContactRequest"/> พร้อมภูมิภาค
/// (<c>AddAccountDetail</c> / <c>UpdateAccountDetail</c> ยังไม่รับภูมิภาค)
/// </summary>
public class CreateAccountContactRequest : AccountContactRequest
{
    /// <summary>
    /// <c>TblRegion.Id</c> ที่เปิดใช้งาน ไม่ส่งหรือค่าว่าง = หาจากเบอร์ด้วย <c>TblPhoneRegion</c>
    /// (อีเมลและเบอร์ที่หาไม่พบบันทึกเป็น NULL)
    /// </summary>
    [MaxLength(50)]
    public string? RegionId { get; set; }
}

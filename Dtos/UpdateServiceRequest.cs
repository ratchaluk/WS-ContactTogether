using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Payload ของ <c>PUT /Services/UpdateService?id=...</c> แก้เฉพาะช่องที่ส่งมา
/// <list type="bullet">
/// <item>ช่องที่ไม่ส่ง (<c>null</c>) คงค่าเดิม</item>
/// <item>ช่องข้อความที่ส่งเป็น <c>""</c> ล้างค่าเป็น NULL (ยกเว้น <see cref="ServiceTitleId"/> ซึ่งล้างไม่ได้)</item>
/// <item>วันที่ (<c>DateOpened</c>/<c>OnScene</c>) ล้างไม่ได้</item>
/// <item><c>DateClosed</c> รับจาก client ไม่ได้ server ตั้งให้เมื่อเปลี่ยนเป็นสถานะปิด/ยกเลิก และล้างให้เมื่อเปิดเรื่องซ้ำ
/// (ดู <see cref="ReOpenComment"/>)</item>
/// </list>
/// </summary>
public class UpdateServiceRequest : ServiceFieldsRequest
{
    /// <summary><c>TblServiceTitles.Id</c> (หัวข้อเรื่อง) ไม่ส่งหรือส่งค่าว่าง = คงค่าเดิม</summary>
    [MaxLength(50)]
    public string? ServiceTitleId { get; set; }

    /// <summary>
    /// <c>TblContact.Id</c> ของการรับสายที่ผูกกับเรื่องนี้ (<c>TblService.ContactId</c>) ไม่ส่ง = คงค่าเดิม
    /// <c>""</c> = ล้างเป็น NULL ค่าอื่นต้องมีอยู่ใน <c>TblContact</c> และเป็น UUID
    /// ไม่แก้ <c>ContactId</c> ของงานแรก (<c>TblActivity</c> Line 1) และไม่แก้ <c>ContactEnd</c>
    /// </summary>
    [MaxLength(50)]
    public string? ContactId { get; set; }

    /// <summary>
    /// เหตุผลที่เปิดเรื่องซ้ำ ใช้เมื่อส่ง <c>StatusId</c> ที่ <c>IsType</c> เป็น <c>OPEN</c> (เช่น "เปิดเรื่อง")
    /// ให้เรื่องที่ปิดไปแล้ว (<c>DateClosed</c> มีค่า) ซึ่งระบบจะบันทึกลง <c>TblReOpenService</c> และล้าง
    /// <c>DateClosed</c> ไม่ส่งก็ได้ (บันทึกเป็นค่าว่าง) ยาวสุด 100 ตามคอลัมน์
    /// </summary>
    [MaxLength(100)]
    public string? ReOpenComment { get; set; }
}

namespace ContactTogetherApi.Helper;

/// <summary>
/// แปลง <c>TblService.ContactId</c> (โมเดลเป็น <c>Guid?</c> คอลัมน์ใน DB เป็นข้อความ — ดู <c>ApplicationDbContext.Keys.cs</c>)
/// กับ <c>TblContact.ID</c> (<c>varchar</c>, 32 ตัวอักษร hex ตัวพิมพ์ใหญ่ ไม่มีขีด ตามที่ <c>GuidStringValueGenerator</c> สร้าง
/// และ <c>POST /Contact/AddNewContact</c> คืนเป็น <c>id</c>)
/// API รับและคืนค่าในรูปแบบของ <c>TblContact.ID</c> เสมอ เพื่อให้ frontend เทียบกับ id ของการรับสายได้ตรง ๆ
/// </summary>
public static class ContactIds
{
    /// <summary><c>TblService.ContactId</c> ในรูปแบบ <c>TblContact.ID</c> (<c>N</c>, ตัวพิมพ์ใหญ่) หรือ <c>null</c>
    /// ใช้ทั้งตอนคืนค่าให้ frontend และตอนเขียนลงคอลัมน์ (ค่าเดียวกับ <c>TblContact.ID</c> join ตรงได้)</summary>
    public static string? Format(Guid? id) => id?.ToString("N").ToUpperInvariant();

    /// <summary>อ่าน <c>TblContact.ID</c> เป็น Guid เพื่อเก็บลง <c>TblService.ContactId</c></summary>
    public static bool TryParse(string? value, out Guid id) => Guid.TryParse(value, out id);

    /// <summary>
    /// ค่าที่อ่านจากคอลัมน์ <c>TblService.ContactId</c> → Guid รับได้ทั้ง hex 32 ตัว และแบบมีขีด (ค่าที่ INSERT เป็น
    /// <c>uniqueidentifier</c> ก่อน 16 ธ.ค. 2569 ถูก SQL แปลงเป็นข้อความแบบมีขีด) ค่าที่อ่านไม่ได้ (เช่น <c>""</c>) = <c>null</c>
    /// เหมือนเรื่องที่ไม่มีสาย แทนที่จะทำให้ทั้งรายการ error
    /// </summary>
    public static Guid? ParseStored(string? value) => Guid.TryParse(value, out var id) ? id : null;
}

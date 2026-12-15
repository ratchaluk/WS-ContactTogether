namespace ContactTogetherApi.Helper;

/// <summary>
/// แปลง <c>TblService.ContactId</c> (<c>uniqueidentifier</c>) กับ <c>TblContact.ID</c> (<c>varchar</c>, 32 ตัวอักษร hex
/// ตัวพิมพ์ใหญ่ ไม่มีขีด ตามที่ <c>GuidStringValueGenerator</c> สร้าง และ <c>POST /Contact/AddNewContact</c> คืนเป็น <c>id</c>)
/// API รับและคืนค่าในรูปแบบของ <c>TblContact.ID</c> เสมอ เพื่อให้ frontend เทียบกับ id ของการรับสายได้ตรง ๆ
/// </summary>
public static class ContactIds
{
    /// <summary><c>TblService.ContactId</c> ในรูปแบบ <c>TblContact.ID</c> (<c>N</c>, ตัวพิมพ์ใหญ่) หรือ <c>null</c></summary>
    public static string? Format(Guid? id) => id?.ToString("N").ToUpperInvariant();

    /// <summary>อ่าน <c>TblContact.ID</c> เป็น Guid เพื่อเก็บลง <c>TblService.ContactId</c></summary>
    public static bool TryParse(string? value, out Guid id) => Guid.TryParse(value, out id);
}

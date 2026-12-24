using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ContactTogetherApi.Helper;

/// <summary>
/// Gives each controller's group in Swagger UI a Thai description. The description of each endpoint is
/// set on the action itself with <c>[EndpointSummary]</c> (the line beside the path) and
/// <c>[EndpointDescription]</c> (Markdown shown when the endpoint is opened).
/// </summary>
public sealed class SwaggerTagDescriptions : IDocumentFilter
{
    /// <summary>Keyed by controller name, which is the tag Swashbuckle gives the controller's actions.</summary>
    private static readonly Dictionary<string, string> Descriptions = new(StringComparer.Ordinal)
    {
        ["Auth"] = "เข้าสู่ระบบ / ออกจากระบบ รับ JWT ไปใส่ปุ่ม Authorize ด้านบน",
        ["Account"] = "ผู้ติดต่อ (ประชาชนที่โทรเข้า, `TblAccount`) และเบอร์โทร/อีเมลของเขา (`TblAccountDetail`)",
        ["Contact"] = "บันทึกการรับสาย (`TblContact`) หนึ่งแถวต่อหนึ่งสาย",
        ["Services"] = "เรื่อง (SR, `TblService`) และงาน/การดำเนินการของเรื่อง (`TblActivity`)",
        ["Home"] = "หน้าแรก: แท็บรายการรับ แท็บงานดำเนินการ และ stream แจ้งเตือนรายการรับแบบ real-time",
        ["ListOfValues"] = "รายการสำหรับ drop-down (อ่านอย่างเดียว ส่งเฉพาะแถวที่เปิดใช้งาน)",
        ["UserManagement"] = "พนักงาน (`TblEmployee`): เพิ่ม แก้ไข ค้นหา โปรไฟล์และสิทธิ์ของผู้ที่ login",
        ["Admin"] = "ข้อมูลหลักของหน้าผู้ดูแลระบบ (กลุ่ม เพศ ช่องทาง สถานะ ระดับ ประเภท หน่วยงาน ประกาศ บทบาทและสิทธิ์) "
            + "รวมแถวที่ปิดใช้งาน และหน้า Secret สำหรับตรวจข้อมูลที่บันทึกจริง "
            + "ลบ = ปิดใช้งาน (แถวยังอยู่) ตรวจสิทธิ์รายเมนูตาม role (`docs/Permission.md`)",
        ["Report"] = "รายงาน 01–08 (JSON แบ่งหน้า) และ Export รายงาน 01–07 เป็น PDF/Excel "
            + "ต้องใช้ token และสิทธิ์หน้า `Report`",
        ["Helper"] = "ตรวจสถานะระบบ: ping, ฐานข้อมูล, เวลา server, เวอร์ชัน, claim ของ token",
        ["WeatherForecast"] = "โค้ดตัวอย่างจาก template ไม่ได้ใช้งาน รอลบ",
    };

    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        swaggerDoc.Tags ??= new HashSet<OpenApiTag>();
        var used = context.ApiDescriptions
            .Select(d => d.ActionDescriptor.RouteValues.TryGetValue("controller", out var c) ? c : null)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        // Alphabetical, the order Swagger UI already shows the groups in.
        foreach (var (name, description) in Descriptions.OrderBy(d => d.Key, StringComparer.Ordinal))
        {
            if (!used.Contains(name))
            {
                continue;
            }

            var tag = swaggerDoc.Tags.FirstOrDefault(t => t.Name == name);
            if (tag is null)
            {
                swaggerDoc.Tags.Add(new OpenApiTag { Name = name, Description = description });
            }
            else
            {
                tag.Description = description;
            }
        }
    }
}

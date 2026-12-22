using ContactTogetherApi.Data;
using ContactTogetherApi.Dtos;
using ContactTogetherApi.Helper;
using ContactTogetherApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ContactTogetherApi.Controllers;

/// <summary>การรับสาย (<c>TblContact</c>): หนึ่งแถวต่อการกดยืนยันฟอร์มรับสายหนึ่งครั้ง</summary>
[ApiController]
[Route("[controller]")]
[Authorize]
public class ContactController : ControllerBase
{
    /// <summary>ค่า <c>TblCategory.CategoryType</c> ของประเภทการรับสาย</summary>
    private const string ContactCategoryType = "CONTACT";

    /// <summary>
    /// <c>TblCategory.Id</c> ของหัวกลุ่ม "Service" ของประเภทการรับสาย (root ที่ <c>RefId</c> ชี้ตัวเอง)
    /// ประเภทสายที่อยู่ใต้หัวกลุ่มนี้ (New Service, Follow Up) บันทึก <c>TblContact.IsService</c> = <c>T</c> ที่เหลือ = <c>F</c>
    /// ใช้ id ไม่ใช่ชื่อ เพราะ admin แก้ชื่อหมวดได้ ส่วนหัวกลุ่ม Non Service คือ <c>…A100002</c>
    /// </summary>
    private const string ServiceRootId = "0168B738100C4CBAB9AA45906A100001";

    /// <summary>ระยะที่ <c>ContactStart</c> ล้ำหน้านาฬิกาของ server ได้ เผื่อนาฬิกาเครื่อง client เดินไม่ตรง</summary>
    private static readonly TimeSpan AllowedClockSkew = TimeSpan.FromMinutes(1);

    private readonly ApplicationDbContext _db;
    private readonly ILogger<ContactController> _logger;

    public ContactController(ApplicationDbContext db, ILogger<ContactController> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>
    /// บันทึกฟอร์มรับสายเป็นแถวใหม่ใน <c>TblContact</c> แล้วคืนแถวนั้นกลับไป
    /// <c>ID</c> สร้างให้อัตโนมัติ <c>CreatedBy</c> มาจาก token และ <c>ContactEnd</c> คือเวลาที่บันทึก
    /// (ถ้าเปิดเรื่องใหม่จากสายนี้ <c>AddNewService</c> จะเลื่อนเป็นเวลาบันทึกเรื่อง)
    /// <c>CategoryId</c> ต้องเป็นรายการสุดท้าย (leaf) ของ <c>GetContactType</c>
    /// <c>RegionId</c> ไม่ส่งมา = หาจากเบอร์ (<see cref="RegionLookup"/>)
    /// </summary>
    [HttpPost("AddNewContact")]
    [EndpointSummary("บันทึกการรับสาย 1 สาย (กดยืนยันในหน้ารับสาย)")]
    [EndpointDescription("""
        บันทึกฟอร์มหน้ารับสายเป็น 1 แถวใน `TblContact` เรียกตอนเจ้าหน้าที่ยืนยันสาย
        (ก่อนค้นหาหรือเปิดเรื่อง) ครั้งเดียวต่อสาย แล้วเก็บ `id` ที่ได้ไว้ส่งเป็น `contactId`
        ของ `Services/AddNewService` และ `Services/AddNewServiceOperations`

        **Body**
        - `contactDetail` (บังคับ) เบอร์ที่โทรเข้า หรือข้อมูลติดต่อของช่องทางที่เลือก
        - `channelId` (บังคับ) ช่องทางที่เปิดใช้งาน จาก `ListOfValues/GetChannel`
        - `categoryId` (บังคับ) ประเภทการรับสาย: id ของรายการสุดท้ายที่เลือกใน `ListOfValues/GetContactType`
          (ตัวเลือกใน drop-down หรือตัว radio เองถ้าไม่มี drop-down)
        - `contactStart` เวลาที่เริ่มรับสาย เวลาไทยไม่มี `Z`/offset เช่น `2026-11-12T10:15:00` ห้ามเป็นอนาคต
          ไม่ส่ง = เวลาที่บันทึก รายงาน 05/06 นับสายตามวันที่ของค่านี้
        - `regionId` ไม่ส่ง = หาภูมิภาคจากเบอร์ให้เอง

        **ผลลัพธ์** 201 แถวที่บันทึก: `id` (hex 32 ตัวพิมพ์ใหญ่), ชื่อช่องทาง/ประเภท/ภูมิภาค,
        `isService` (`T` เมื่อประเภทอยู่ใต้กลุ่ม Service) ส่วน `contactEnd` = เวลาที่บันทึก
        (ถ้าเปิดเรื่องจากสายนี้ `AddNewService` จะเลื่อนเป็นเวลาบันทึกเรื่อง)

        **Error** 400 ข้อมูลไม่ครบ/ไม่ถูกต้อง ช่องทางหรือประเภทไม่มีหรือปิดใช้งาน หรือเลือกประเภทที่ยังมีรายการย่อย

        เอกสารเต็ม: `docs/AddNewContact.md`
        """)]
    [ProducesResponseType(typeof(ContactResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddNewContact(
        [FromBody] CreateContactRequest request,
        CancellationToken cancellationToken)
    {
        // CreatedBy คือพนักงานที่ทำรายการ เอามาจาก token ไม่ใช่จาก body
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the new contact."));
        }

        // เวลาไทย ตัดเศษให้เหลือหน่วยวินาที (คอลัมน์เป็น datetime2(0))
        // ตั้ง Kind เป็น Unspecified ให้เหมือนค่าที่อ่านจาก DB: JSON จะไม่มี "+07:00" ต่อท้าย
        // และรูปแบบตรงกับ contactStart ที่ client ส่งมา
        var now = DateTime.Now;
        now = DateTime.SpecifyKind(now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond)), DateTimeKind.Unspecified);

        // ถ้าขาด field ที่บังคับ [ApiController] ตอบ 400 ไปก่อนแล้ว มาถึงตรงนี้จึงมีค่าแน่นอน
        var contactDetail = request.ContactDetail!.Trim();
        var channelId = request.ChannelId!;
        var categoryId = request.CategoryId!;

        ValidateContactStart(request.ContactStart, now);
        var channelNameTh = await FindEnabledChannelNameAsync(channelId, cancellationToken);
        var (categoryNameTh, isService) = await FindSelectableCallTypeAsync(categoryId, cancellationToken);
        var regions = await RegionLookup.LoadAsync(_db, cancellationToken);
        if (!regions.TryResolve(request.RegionId, contactDetail, out var region))
        {
            ModelState.AddModelError(
                nameof(request.RegionId),
                $"No enabled TblRegion row with Id '{request.RegionId}'.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var contactStart = request.ContactStart is { } start
            ? start.AddTicks(-(start.Ticks % TimeSpan.TicksPerSecond))
            : now;
        if (contactStart > now)
        {
            // ล้ำหน้าไม่เกินระยะที่ยอมให้ แต่ห้ามบันทึกเวลาเริ่มให้อยู่หลังเวลาจบ
            contactStart = now;
        }

        var contact = new TblContact
        {
            // ไม่กำหนด Id: Add() สร้าง UUID ให้เอง (ดู ApplicationDbContext.Keys.cs)
            CategoryId = categoryId,
            ContactDetail = contactDetail,
            ChannelId = channelId,
            CreatedBy = actingEmployeeId,
            ContactStart = contactStart,
            ContactEnd = now,
            RegionId = region?.Id,
            // ModelState ผ่านแล้ว จึงเป็นประเภทสายที่เลือกได้และมีค่าเสมอ กฎเดียวกับที่ใช้เติมข้อมูลเดิมด้วย SQL
            IsService = isService == true ? "T" : "F",
        };

        _db.TblContacts.Add(contact);
        await _db.SaveChangesAsync(cancellationToken);

        // ตั้งใจไม่ log contactDetail เพราะเป็นเบอร์โทรของผู้ติดต่อ (ข้อมูลส่วนบุคคล)
        _logger.LogInformation(
            "Contact {ContactId} created by {ActingEmployeeId}.",
            contact.Id,
            actingEmployeeId);

        return StatusCode(StatusCodes.Status201Created, new ContactResponse
        {
            Id = contact.Id!,
            ContactDetail = contactDetail,
            ChannelId = channelId,
            ChannelNameTh = channelNameTh,
            CategoryId = categoryId,
            CategoryNameTh = categoryNameTh,
            RegionId = region?.Id,
            RegionName = region?.Name,
            IsService = contact.IsService,
            ContactStart = contact.ContactStart,
            ContactEnd = contact.ContactEnd,
            CreatedBy = actingEmployeeId,
        });
    }

    /// <summary>
    /// <c>ContactStart</c> ไม่บังคับ ถ้าส่งมาต้องเป็นเวลาไทยแบบไม่มี offset (กติกาเดียวกับรายงาน)
    /// และต้องไม่เกินเวลาปัจจุบัน
    /// </summary>
    private void ValidateContactStart(DateTime? contactStart, DateTime now)
    {
        if (contactStart is not { } start)
        {
            return;
        }

        if (start.Kind != DateTimeKind.Unspecified)
        {
            ModelState.AddModelError(
                nameof(CreateContactRequest.ContactStart),
                "Use Thai local time without an offset or Z, e.g. 2026-11-12T10:15:00.");
        }
        else if (start > now + AllowedClockSkew)
        {
            ModelState.AddModelError(
                nameof(CreateContactRequest.ContactStart),
                "ContactStart cannot be in the future.");
        }
    }

    /// <summary>
    /// คืนชื่อภาษาไทยของช่องทางที่เปิดใช้งาน ถ้าไม่พบจะเพิ่ม validation error
    /// schema ไม่มี FK บน <c>TblContact.ChannelId</c> ถ้าไม่ตรวจเอง id ที่ผิดก็จะถูกบันทึกลงไป
    /// </summary>
    private async Task<string?> FindEnabledChannelNameAsync(string channelId, CancellationToken cancellationToken)
    {
        var nameTh = await _db.TblChannels.AsNoTracking()
            .Where(c => c.Id == channelId && c.IsEnable == "T")
            .Select(c => c.NameTh)
            .FirstOrDefaultAsync(cancellationToken);

        if (nameTh is null)
        {
            ModelState.AddModelError(
                nameof(CreateContactRequest.ChannelId),
                $"No enabled TblChannel row with Id '{channelId}'.");
        }

        return nameTh;
    }

    /// <summary>
    /// คืนชื่อภาษาไทยของประเภทการรับสาย และว่าอยู่ใต้หัวกลุ่ม Service หรือไม่ (<see cref="ServiceRootId"/>)
    /// ถ้าเลือกไม่ได้จะเพิ่ม validation error และคืน <c>(null, null)</c>
    /// ต้องเป็นรายการที่ <c>GetContactType</c> แสดงเป็น leaf คือเป็นหมวด <c>CONTACT</c> ที่เปิดใช้งาน
    /// ไม่ใช่หัวกลุ่ม ระดับแม่ทุกระดับเปิดใช้งาน และไม่มีลูกที่เปิดใช้งาน
    /// <c>TblCategory</c> รวมต้นไม้ CONTACT, SERVICE และ ACTIVITY ไว้ในตารางเดียว
    /// ถ้าตรวจแค่ว่ามี id อยู่ จะรับประเภทบริการเข้ามาได้ด้วย
    /// </summary>
    private async Task<(string? NameTh, bool? IsService)> FindSelectableCallTypeAsync(
        string categoryId,
        CancellationToken cancellationToken)
    {
        // มีราว 20 แถว: โหลดประเภทการรับสายที่เปิดใช้งานทั้งหมดมาครั้งเดียว แล้วไล่ต้นไม้ในหน่วยความจำ
        var callTypes = await _db.TblCategories.AsNoTracking()
            .Where(c => c.CategoryType == ContactCategoryType && c.IsEnable == "T")
            .Select(c => new CallTypeRow(c.Id, c.RefId, c.NameTh))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        if (!TryFindSelectableRoot(categoryId, callTypes, out var rootId))
        {
            ModelState.AddModelError(
                nameof(CreateContactRequest.CategoryId),
                $"'{categoryId}' is not a selectable call type. Use the id of a leaf from GET /ListOfValues/GetContactType.");
            return (null, null);
        }

        return (callTypes[categoryId].NameTh, rootId == ServiceRootId);
    }

    /// <summary>
    /// ตรวจว่า id เป็นประเภทการรับสายที่เลือกบันทึกได้ (leaf ที่ระดับแม่ทุกระดับเปิดใช้งาน)
    /// และคืน id ของหัวกลุ่ม (root) ที่ไล่ขึ้นไปถึง
    /// </summary>
    private static bool TryFindSelectableRoot(
        string id,
        IReadOnlyDictionary<string, CallTypeRow> callTypes,
        out string rootId)
    {
        rootId = string.Empty;

        // root (RefId = Id) คือหัวกลุ่ม Service / Non Service ไม่ใช่ตัวเลือก
        if (!callTypes.TryGetValue(id, out var node) || node.RefId == node.Id)
        {
            return false;
        }

        // radio ที่มี drop-down ต้องบันทึกเป็นรายการใน drop-down แทน
        if (callTypes.Values.Any(c => c.RefId == id && c.Id != id))
        {
            return false;
        }

        // ระดับแม่ทุกระดับจนถึง root ต้องเปิดใช้งาน จำกัดจำนวนรอบไว้กันกรณี RefId วนลูป
        var current = node;
        for (var steps = 0; steps < callTypes.Count; steps++)
        {
            if (!callTypes.TryGetValue(current.RefId, out var parent))
            {
                return false;
            }

            if (parent.RefId == parent.Id)
            {
                rootId = parent.Id;
                return true;
            }

            current = parent;
        }

        return false;
    }

    /// <summary>แถวของประเภทการรับสายที่ใช้ตรวจต้นไม้ในหน่วยความจำ</summary>
    private sealed record CallTypeRow(string Id, string RefId, string NameTh);
}

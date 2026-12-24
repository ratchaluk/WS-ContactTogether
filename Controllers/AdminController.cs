using System.ComponentModel.DataAnnotations;
using System.Globalization;
using ContactTogetherApi.Auth;
using ContactTogetherApi.Data;
using ContactTogetherApi.Dtos;
using ContactTogetherApi.Helper;
using ContactTogetherApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ContactTogetherApi.Controllers;

/// <summary>
/// ข้อมูลที่จัดการในหน้าผู้ดูแลระบบ: หัวข้อกลุ่ม (<c>TblUserGroup</c> ไม่เกี่ยวกับสมาชิก) เพศ (<c>TblGender</c>)
/// ช่องทาง (<c>TblChannel</c>) สถานะ (<c>TblStatus</c>) ระดับ (<c>TblLevel</c>) ประเภท (<c>TblCategory</c>)
/// หน่วยงาน (<c>TblOrganization</c>) และประกาศ (<c>TblBroadcast</c> + กลุ่มที่เห็น <c>TblBroadcastGroup</c>)
/// บทบาท (<c>TblRole</c>) สิทธิ์ต่อหน้า (<c>TblRolePage</c>) และทะเบียนหน้า (<c>TblPage</c>)
/// และ <c>Secret/*</c> ดูข้อมูลที่บันทึกจริงใน <c>TblService</c> / <c>TblContact</c> / <c>TblActivity</c> (อ่านอย่างเดียว)
/// ตัวเลือกของ drop-down อยู่ที่ <see cref="ListOfValuesController"/> แต่ละเมนูตรวจสิทธิ์ของ role ด้วย <see cref="RequirePageAttribute"/>
/// </summary>
[ApiController]
[Route("[controller]")]
[Authorize]
[ProducesResponseType(typeof(MessageResponse), StatusCodes.Status403Forbidden)]
public class AdminController : ControllerBase
{
    private const int MaxPageSize = 100;

    /// <summary>Binary Thai collation for name searches, as in <see cref="UserManagementController"/>.</summary>
    private const string BinaryCollation = "Thai_100_BIN2";

    private readonly ApplicationDbContext _db;
    private readonly IPagePermissionService _permissions;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        ApplicationDbContext db,
        IPagePermissionService permissions,
        ILogger<AdminController> logger)
    {
        _db = db;
        _permissions = permissions;
        _logger = logger;
    }

    /// <summary>
    /// คืนกลุ่ม (<c>TblUserGroup</c>) ทุกแถวรวมที่ปิดใช้งาน เป็นรายการเรียบเรียงตามชื่อ สำหรับหน้าจัดการกลุ่ม
    /// ส่ง <paramref name="isEnable"/> เป็น <c>T</c> หรือ <c>F</c> เพื่อกรอง ต่างจาก <c>ListOfValues/GetEmployeeGroup</c>
    /// ที่ส่งเฉพาะกลุ่มที่เลือกใช้ได้
    /// </summary>
    [HttpGet("GetGroup")]
    [RequirePage(PageCodes.Group)]
    [EndpointSummary("หน้าจัดการกลุ่ม: รายการกลุ่มทั้งหมด (รวมที่ปิดใช้งาน)")]
    [EndpointDescription("""
        คืนกลุ่มพนักงาน (`TblUserGroup`) ทุกแถวรวมที่ปิดใช้งาน เป็นรายการแบนเรียงตามชื่อ
        กลุ่มหลักมี `refId` เท่ากับ `id` ของตัวเอง กลุ่มย่อยชี้ไปที่กลุ่มหลัก (มีได้ 2 ชั้น)

        **Query** `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด

        drop-down ที่ต้องการเฉพาะกลุ่มที่เปิดใช้งาน ใช้ `ListOfValues/GetEmployeeGroup` · เอกสารเต็ม: `docs/Group.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<GroupResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetGroup([FromQuery] string? isEnable, CancellationToken cancellationToken)
    {
        if (!TryParseIsEnable(isEnable, out var enable))
        {
            return ValidationProblem(ModelState);
        }

        var query = _db.TblUserGroups.AsNoTracking();
        if (enable is not null)
        {
            query = query.Where(g => g.Enable == enable);
        }

        // Names repeat, so GroupId makes the order stable.
        var groups = await query
            .OrderBy(g => g.GroupName)
            .ThenBy(g => g.GroupId)
            .ToListAsync(cancellationToken);

        return Ok(groups.Select(ToGroupResponse));
    }

    /// <summary>
    /// เพิ่มกลุ่ม (<c>TblUserGroup</c>) ที่เปิดใช้งาน ไม่ส่ง <c>refId</c> = กลุ่มหลัก ส่ง = กลุ่มย่อยของกลุ่มหลักนั้น
    /// ซึ่งต้องเป็นกลุ่มหลักที่เปิดใช้งาน (มีได้ 2 ชั้น) ไม่เกี่ยวกับสมาชิกของกลุ่ม
    /// </summary>
    [HttpPost("AddGroup")]
    [RequirePage(PageCodes.Group, PageRight.Insert)]
    [EndpointSummary("เพิ่มกลุ่มพนักงาน (กลุ่มหลักหรือกลุ่มย่อย)")]
    [EndpointDescription("""
        เพิ่มกลุ่มที่เปิดใช้งาน ระบบออกเลข `id` (ตัวเลข) ให้เอง ไม่เกี่ยวกับสมาชิกของกลุ่ม
        (ใส่พนักงานเข้ากลุ่มด้วย `groupIds` ของ `UserManagement/AddEmployee` / `UpdateEmployee`)

        **Body** `name` (บังคับ), `isDefault` (`T`/`F`, ค่าเริ่มต้น `F`),
        `refId` ไม่ส่ง = กลุ่มหลัก · ส่ง = กลุ่มย่อยของกลุ่มหลักนั้น (ต้องเป็นกลุ่มหลักที่เปิดใช้งาน)

        **ผลลัพธ์** 201 กลุ่มที่สร้าง · **Error** 400 ข้อมูลไม่ถูกต้อง หรือ `refId` ไม่ใช่กลุ่มหลักที่เปิดใช้งาน
        """)]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddGroup([FromBody] CreateGroupRequest request, CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        // TblUserGroup.GroupId is not generated by the DB. The lock makes concurrent requests take numbers
        // one at a time, and keeps a main group from being disabled while a sub-group is added to it.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblUserGroup.GroupId", cancellationToken);

        int? refId = null;
        if (!string.IsNullOrWhiteSpace(request.RefId))
        {
            var isNumber = int.TryParse(
                request.RefId.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parentId);
            if (!isNumber || !await _db.TblUserGroups.AsNoTracking().AnyAsync(
                    g => g.GroupId == parentId && g.RefGroupId == g.GroupId && g.Enable == "T", cancellationToken))
            {
                ModelState.AddModelError(
                    nameof(request.RefId), $"No enabled main group with id '{request.RefId.Trim()}'.");
                return ValidationProblem(ModelState);
            }

            refId = parentId;
        }

        var id = (await _db.TblUserGroups.MaxAsync(g => (int?)g.GroupId, cancellationToken) ?? 0) + 1;
        var now = DateTime.Now;
        var group = new TblUserGroup
        {
            GroupId = id,
            RefGroupId = refId ?? id,
            GroupName = request.Name!.Trim(),
            IsDefault = request.IsDefault,
            Enable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            LastUpdated = now,
            LastUpdatedBy = actingEmployeeId,
        };

        _db.TblUserGroups.Add(group);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ToGroupResponse(group));
    }

    /// <summary>
    /// แก้ชื่อ ค่าเริ่มต้น และสถานะเปิด/ปิดของกลุ่ม ย้ายไปกลุ่มหลักอื่นไม่ได้
    /// ปิดกลุ่มหลักที่ยังมีกลุ่มย่อยเปิดใช้งานอยู่ไม่ได้ (409)
    /// </summary>
    [HttpPut("UpdateGroup")]
    [RequirePage(PageCodes.Group, PageRight.Update)]
    [EndpointSummary("แก้ไขกลุ่มพนักงาน (ชื่อ ค่าเริ่มต้น เปิด/ปิด)")]
    [EndpointDescription("""
        **Query** `id` (บังคับ, ตัวเลข)

        **Body** `name`, `isDefault`, `isEnable` (บังคับทุกตัว) ย้ายไปกลุ่มหลักอื่นไม่ได้

        **ผลลัพธ์** 200 กลุ่มหลังแก้

        **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบกลุ่ม · 409 ปิดกลุ่มหลักที่ยังมีกลุ่มย่อยเปิดใช้งานอยู่
        """)]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateGroup(
        [FromQuery, Required] int? id,
        [FromBody] UpdateGroupRequest request,
        CancellationToken cancellationToken) =>
        ChangeGroupAsync(
            id!.Value,
            group =>
            {
                group.GroupName = request.Name!.Trim();
                group.IsDefault = request.IsDefault;
                group.Enable = request.IsEnable;
            },
            cancellationToken);

    /// <summary>
    /// ลบกลุ่มโดยปิดใช้งาน (<c>Enable = F</c>) แถวยังอยู่เหมือนระบบเดิม เปิดกลับด้วย <c>UpdateGroup</c>
    /// ปิดกลุ่มหลักที่ยังมีกลุ่มย่อยเปิดใช้งานอยู่ไม่ได้ (409)
    /// </summary>
    [HttpDelete("DeleteGroup")]
    [RequirePage(PageCodes.Group, PageRight.Delete)]
    [EndpointSummary("ลบกลุ่มพนักงาน (ปิดใช้งาน)")]
    [EndpointDescription("""
        ลบแบบระบบเดิม คือปิดใช้งาน (`Enable = F`) แถวและสมาชิกยังอยู่ เปิดกลับด้วย `UpdateGroup`

        **Query** `id` (บังคับ, ตัวเลข)

        **ผลลัพธ์** 200 กลุ่มหลังปิด · **Error** 404 ไม่พบกลุ่ม · 409 กลุ่มหลักที่ยังมีกลุ่มย่อยเปิดใช้งานอยู่
        """)]
    [ProducesResponseType(typeof(GroupResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public Task<IActionResult> DeleteGroup([FromQuery, Required] int? id, CancellationToken cancellationToken) =>
        ChangeGroupAsync(id!.Value, group => group.Enable = "F", cancellationToken);

    private async Task<IActionResult> ChangeGroupAsync(
        int id,
        Action<TblUserGroup> change,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblUserGroup.GroupId", cancellationToken);

        var group = await _db.TblUserGroups.FirstOrDefaultAsync(g => g.GroupId == id, cancellationToken);
        if (group is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลกลุ่ม"));
        }

        var wasEnabled = group.Enable == "T";
        change(group);

        // Only when it is being disabled: legacy main groups that are already disabled still have enabled
        // sub-groups, and they must stay editable.
        if (wasEnabled && group.Enable == "F" && await _db.TblUserGroups.AsNoTracking().AnyAsync(
                g => g.RefGroupId == id && g.GroupId != id && g.Enable == "T", cancellationToken))
        {
            return Conflict(new MessageResponse(
                StatusCodes.Status409Conflict,
                "ปิดใช้งานไม่ได้ เพราะยังมีกลุ่มย่อยที่เปิดใช้งานอยู่"));
        }

        // Deleting a group that is already disabled changes nothing, so it keeps its LastUpdated.
        if (_db.Entry(group).State == EntityState.Modified)
        {
            group.LastUpdated = DateTime.Now;
            group.LastUpdatedBy = actingEmployeeId;
            await _db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return Ok(ToGroupResponse(group));
    }

    private static GroupResponse ToGroupResponse(TblUserGroup group) => new()
    {
        Id = group.GroupId.ToString(CultureInfo.InvariantCulture),
        RefId = (group.RefGroupId ?? group.GroupId).ToString(CultureInfo.InvariantCulture),
        Name = group.GroupName ?? string.Empty,
        IsDefault = group.IsDefault ?? "F",
        IsEnable = group.Enable ?? "F",
    };

    /// <summary>
    /// คืนเพศ (<c>TblGender</c>) ทุกแถวรวมที่ปิดใช้งาน เรียงตามชื่อ สำหรับหน้าจัดการเพศ
    /// ส่ง <paramref name="isEnable"/> เป็น <c>T</c> หรือ <c>F</c> เพื่อกรอง ต่างจาก <c>ListOfValues/GetGender</c>
    /// ที่ส่งเฉพาะเพศที่เปิดใช้งาน
    /// </summary>
    [HttpGet("GetGender")]
    [RequirePage(PageCodes.Gender)]
    [EndpointSummary("หน้าจัดการเพศ: รายการเพศทั้งหมด (รวมที่ปิดใช้งาน)")]
    [EndpointDescription("""
        คืนเพศ (`TblGender`) ทุกแถวรวมที่ปิดใช้งาน เรียงตามชื่อ

        **Query** `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด

        drop-down ใช้ `ListOfValues/GetGender` · เอกสารเต็ม: `docs/Gender.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AdminGenderResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetGender([FromQuery] string? isEnable, CancellationToken cancellationToken)
    {
        if (!TryParseIsEnable(isEnable, out var enable))
        {
            return ValidationProblem(ModelState);
        }

        var query = _db.TblGenders.AsNoTracking();
        if (enable is not null)
        {
            query = query.Where(g => g.IsEnable == enable);
        }

        var genders = await query
            .OrderBy(g => g.NameTh)
            .ThenBy(g => g.Id)
            .ToListAsync(cancellationToken);

        return Ok(genders.Select(ToGenderResponse));
    }

    /// <summary>
    /// เพิ่มเพศ (<c>TblGender</c>) ที่เปิดใช้งาน ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// ส่ง <c>isDefault = T</c> = ตัวเดิมที่เป็นค่าเริ่มต้นจะกลายเป็น <c>F</c>
    /// </summary>
    [HttpPost("AddGender")]
    [RequirePage(PageCodes.Gender, PageRight.Insert)]
    [EndpointSummary("เพิ่มเพศ")]
    [EndpointDescription("""
        เพิ่มเพศที่เปิดใช้งาน

        **Body** `nameTh` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย), `isDefault` (`T` = ตัวที่เป็นค่าเริ่มต้นเดิมจะกลายเป็น `F`)

        **ผลลัพธ์** 201 เพศที่สร้าง · **Error** 400 ข้อมูลไม่ถูกต้อง
        """)]
    [ProducesResponseType(typeof(AdminGenderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddGender([FromBody] CreateGenderRequest request, CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        var now = LegacyNow();
        var gender = new TblGender
        {
            NameTh = request.NameTh!.Trim(),
            NameEn = NameEnOrTh(request.NameEn, request.NameTh),
            IsDefault = request.IsDefault!,
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblGender", cancellationToken);

        _db.TblGenders.Add(gender);
        await _db.SaveChangesAsync(cancellationToken);
        await ClearOtherDefaultGendersAsync(gender, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ToGenderResponse(gender));
    }

    /// <summary>
    /// แก้ชื่อ ค่าเริ่มต้น และสถานะเปิด/ปิดของเพศ ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// ส่ง <c>isDefault = T</c> = ตัวเดิมที่เป็นค่าเริ่มต้นจะกลายเป็น <c>F</c>
    /// </summary>
    [HttpPut("UpdateGender")]
    [RequirePage(PageCodes.Gender, PageRight.Update)]
    [EndpointSummary("แก้ไขเพศ (ชื่อ ค่าเริ่มต้น เปิด/ปิด)")]
    [EndpointDescription("""
        **Query** `id` (บังคับ)

        **Body** `nameTh`, `isDefault`, `isEnable` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย)
        `isDefault = T` = ตัวที่เป็นค่าเริ่มต้นเดิมจะกลายเป็น `F`

        **ผลลัพธ์** 200 เพศหลังแก้ · **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบ
        """)]
    [ProducesResponseType(typeof(AdminGenderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateGender(
        [FromQuery, Required] string? id,
        [FromBody] UpdateGenderRequest request,
        CancellationToken cancellationToken) =>
        ChangeGenderAsync(
            id!,
            gender =>
            {
                gender.NameTh = request.NameTh!.Trim();
                gender.NameEn = NameEnOrTh(request.NameEn, request.NameTh);
                gender.IsDefault = request.IsDefault!;
                gender.IsEnable = request.IsEnable!;
            },
            cancellationToken);

    /// <summary>
    /// ลบเพศโดยปิดใช้งาน (<c>IsEnable = F</c>) แถวยังอยู่เหมือนระบบเดิม พนักงานและผู้ติดต่อที่ใช้เพศนี้ไม่เปลี่ยน
    /// เปิดกลับด้วย <c>UpdateGender</c>
    /// </summary>
    [HttpDelete("DeleteGender")]
    [RequirePage(PageCodes.Gender, PageRight.Delete)]
    [EndpointSummary("ลบเพศ (ปิดใช้งาน)")]
    [EndpointDescription("""
        ปิดใช้งาน (`IsEnable = F`) แถวยังอยู่ พนักงานและผู้ติดต่อที่ใช้เพศนี้ไม่เปลี่ยน เปิดกลับด้วย `UpdateGender`

        **Query** `id` (บังคับ) · **ผลลัพธ์** 200 เพศหลังปิด · **Error** 404 ไม่พบ
        """)]
    [ProducesResponseType(typeof(AdminGenderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteGender([FromQuery, Required] string? id, CancellationToken cancellationToken) =>
        ChangeGenderAsync(id!, gender => gender.IsEnable = "F", cancellationToken);

    private async Task<IActionResult> ChangeGenderAsync(
        string id,
        Action<TblGender> change,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblGender", cancellationToken);

        var gender = await _db.TblGenders.FirstOrDefaultAsync(g => g.Id == id, cancellationToken);
        if (gender is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลเพศ"));
        }

        change(gender);

        // Saving values that did not change keeps the row's Updated.
        if (_db.Entry(gender).State == EntityState.Modified)
        {
            gender.Updated = LegacyNow();
            gender.UpdatedBy = actingEmployeeId;
            await _db.SaveChangesAsync(cancellationToken);
            await ClearOtherDefaultGendersAsync(gender, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return Ok(ToGenderResponse(gender));
    }

    /// <summary>
    /// ค่าเริ่มต้นมีได้ตัวเดียว รวมตัวที่ปิดใช้งาน เพื่อไม่ให้มีสองตัวเมื่อเปิดกลับ
    /// ไม่แก้ <c>Updated</c> ของแถวอื่นตามระบบเดิม
    /// </summary>
    private async Task ClearOtherDefaultGendersAsync(TblGender gender, CancellationToken cancellationToken)
    {
        if (gender.IsDefault != "T")
        {
            return;
        }

        await _db.TblGenders
            .Where(g => g.Id != gender.Id && g.IsDefault == "T")
            .ExecuteUpdateAsync(set => set.SetProperty(g => g.IsDefault, "F"), cancellationToken);
    }

    private static AdminGenderResponse ToGenderResponse(TblGender gender) => new()
    {
        Id = gender.Id,
        NameTh = gender.NameTh,
        NameEn = gender.NameEn,
        IsDefault = gender.IsDefault,
        IsEnable = gender.IsEnable,
    };

    /// <summary>
    /// คืนช่องทาง (<c>TblChannel</c>) ทุกแถวรวมที่ปิดใช้งาน เรียงตามชื่อ สำหรับหน้าจัดการช่องทาง
    /// ส่ง <paramref name="isEnable"/> เป็น <c>T</c> หรือ <c>F</c> เพื่อกรอง ต่างจาก <c>ListOfValues/GetChannel</c>
    /// ที่ส่งเฉพาะช่องทางที่เปิดใช้งาน
    /// </summary>
    [HttpGet("GetChannel")]
    [RequirePage(PageCodes.Channel)]
    [EndpointSummary("หน้าจัดการช่องทาง: รายการช่องทางทั้งหมด (รวมที่ปิดใช้งาน)")]
    [EndpointDescription("""
        คืนช่องทาง (`TblChannel`) ทุกแถวรวมที่ปิดใช้งาน เรียงตามชื่อ พร้อม `remark`
        (regular expression ที่ระบบเดิมใช้ตรวจข้อมูลติดต่อในหน้ารับสาย API นี้ยังไม่ได้ใช้ตรวจ)

        **Query** `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด

        drop-down ใช้ `ListOfValues/GetChannel` · เอกสารเต็ม: `docs/Channel.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AdminChannelResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetChannel([FromQuery] string? isEnable, CancellationToken cancellationToken)
    {
        if (!TryParseIsEnable(isEnable, out var enable))
        {
            return ValidationProblem(ModelState);
        }

        var query = _db.TblChannels.AsNoTracking();
        if (enable is not null)
        {
            query = query.Where(c => c.IsEnable == enable);
        }

        var channels = await query
            .OrderBy(c => c.NameTh)
            .ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return Ok(channels.Select(ToChannelResponse));
    }

    /// <summary>
    /// เพิ่มช่องทาง (<c>TblChannel</c>) ที่เปิดใช้งาน ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// ส่ง <c>isDefault = T</c> = ตัวเดิมที่เป็นค่าเริ่มต้นจะกลายเป็น <c>F</c>
    /// </summary>
    [HttpPost("AddChannel")]
    [RequirePage(PageCodes.Channel, PageRight.Insert)]
    [EndpointSummary("เพิ่มช่องทาง")]
    [EndpointDescription("""
        เพิ่มช่องทางที่เปิดใช้งาน

        **Body** `nameTh` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย), `isDefault` (`T` = ตัวที่เป็นค่าเริ่มต้นเดิมจะกลายเป็น `F`),
        `remark` regular expression สำหรับหน้ารับสาย ไม่เกิน 255 ตัวอักษร (API ไม่ตรวจว่าเป็น regex ที่ถูกต้อง)

        **ผลลัพธ์** 201 ช่องทางที่สร้าง · **Error** 400 ข้อมูลไม่ถูกต้อง
        """)]
    [ProducesResponseType(typeof(AdminChannelResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddChannel([FromBody] CreateChannelRequest request, CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        var now = LegacyNow();
        var channel = new TblChannel
        {
            NameTh = request.NameTh!.Trim(),
            NameEn = NameEnOrTh(request.NameEn, request.NameTh),
            IsDefault = request.IsDefault!,
            IsEnable = "T",
            Remark = request.Remark?.Trim() ?? string.Empty,
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblChannel", cancellationToken);

        _db.TblChannels.Add(channel);
        await _db.SaveChangesAsync(cancellationToken);
        await ClearOtherDefaultChannelsAsync(channel, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ToChannelResponse(channel));
    }

    /// <summary>
    /// แก้ชื่อ ค่าเริ่มต้น สถานะเปิด/ปิด และ <c>remark</c> ของช่องทาง ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// ไม่ส่ง <c>remark</c> = คงเดิม
    /// ส่ง <c>isDefault = T</c> = ตัวเดิมที่เป็นค่าเริ่มต้นจะกลายเป็น <c>F</c>
    /// </summary>
    [HttpPut("UpdateChannel")]
    [RequirePage(PageCodes.Channel, PageRight.Update)]
    [EndpointSummary("แก้ไขช่องทาง (ชื่อ ค่าเริ่มต้น เปิด/ปิด remark)")]
    [EndpointDescription("""
        **Query** `id` (บังคับ)

        **Body** `nameTh`, `isDefault`, `isEnable` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย),
        `remark` (ไม่ส่ง/`null` = คงเดิม, `""` = ล้าง) · `isDefault = T` = ตัวที่เป็นค่าเริ่มต้นเดิมจะกลายเป็น `F`

        **ผลลัพธ์** 200 ช่องทางหลังแก้ · **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบ
        """)]
    [ProducesResponseType(typeof(AdminChannelResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateChannel(
        [FromQuery, Required] string? id,
        [FromBody] UpdateChannelRequest request,
        CancellationToken cancellationToken) =>
        ChangeChannelAsync(
            id!,
            channel =>
            {
                channel.NameTh = request.NameTh!.Trim();
                channel.NameEn = NameEnOrTh(request.NameEn, request.NameTh);
                channel.IsDefault = request.IsDefault!;
                channel.IsEnable = request.IsEnable!;

                // Null keeps it, so that a client that does not show the field cannot erase it.
                if (request.Remark is not null)
                {
                    channel.Remark = request.Remark.Trim();
                }
            },
            cancellationToken);

    /// <summary>
    /// ลบช่องทางโดยปิดใช้งาน (<c>IsEnable = F</c>) แถวยังอยู่เหมือนระบบเดิม เรื่องและสายที่ใช้ช่องทางนี้ไม่เปลี่ยน
    /// แต่บันทึกสายใหม่ (<c>AddNewContact</c>) ด้วยช่องทางนี้ไม่ได้
    /// เปิดกลับด้วย <c>UpdateChannel</c>
    /// </summary>
    [HttpDelete("DeleteChannel")]
    [RequirePage(PageCodes.Channel, PageRight.Delete)]
    [EndpointSummary("ลบช่องทาง (ปิดใช้งาน)")]
    [EndpointDescription("""
        ปิดใช้งาน (`IsEnable = F`) แถวยังอยู่ เรื่องและสายเดิมที่ใช้ช่องทางนี้ไม่เปลี่ยน
        แต่บันทึกสายใหม่ (`Contact/AddNewContact`) ด้วยช่องทางนี้ไม่ได้ เปิดกลับด้วย `UpdateChannel`

        **Query** `id` (บังคับ) · **ผลลัพธ์** 200 ช่องทางหลังปิด · **Error** 404 ไม่พบ
        """)]
    [ProducesResponseType(typeof(AdminChannelResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteChannel([FromQuery, Required] string? id, CancellationToken cancellationToken) =>
        ChangeChannelAsync(id!, channel => channel.IsEnable = "F", cancellationToken);

    private async Task<IActionResult> ChangeChannelAsync(
        string id,
        Action<TblChannel> change,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblChannel", cancellationToken);

        var channel = await _db.TblChannels.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (channel is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลช่องทาง"));
        }

        change(channel);

        // Saving values that did not change keeps the row's Updated.
        if (_db.Entry(channel).State == EntityState.Modified)
        {
            channel.Updated = LegacyNow();
            channel.UpdatedBy = actingEmployeeId;
            await _db.SaveChangesAsync(cancellationToken);
            await ClearOtherDefaultChannelsAsync(channel, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return Ok(ToChannelResponse(channel));
    }

    /// <summary>
    /// ค่าเริ่มต้นมีได้ตัวเดียว รวมตัวที่ปิดใช้งาน เพื่อไม่ให้มีสองตัวเมื่อเปิดกลับ
    /// ไม่แก้ <c>Updated</c> ของแถวอื่นตามระบบเดิม
    /// </summary>
    private async Task ClearOtherDefaultChannelsAsync(TblChannel channel, CancellationToken cancellationToken)
    {
        if (channel.IsDefault != "T")
        {
            return;
        }

        await _db.TblChannels
            .Where(c => c.Id != channel.Id && c.IsDefault == "T")
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.IsDefault, "F"), cancellationToken);
    }

    private static AdminChannelResponse ToChannelResponse(TblChannel channel) => new()
    {
        Id = channel.Id,
        NameTh = channel.NameTh,
        NameEn = channel.NameEn,
        IsDefault = channel.IsDefault,
        IsEnable = channel.IsEnable,
        Remark = channel.Remark,
    };

    /// <summary>
    /// คืนสถานะ (<c>TblStatus</c>) ทุกแถวรวมที่ปิดใช้งาน เป็นรายการเรียบเรียงตามชุดแล้วตามชื่อ สำหรับหน้าจัดการสถานะ
    /// กรองด้วย <paramref name="statusType"/> (<c>SERVICE</c>/<c>ACTIVITY</c>) และ <paramref name="isEnable"/>
    /// (<c>T</c>/<c>F</c>) ต่างจาก <c>ListOfValues/GetStatus</c> ที่ส่งเฉพาะสถานะที่เปิดใช้งานของชุดเดียว
    /// </summary>
    [HttpGet("GetStatus")]
    [RequirePage(PageCodes.Status)]
    [EndpointSummary("หน้าจัดการสถานะ: รายการสถานะทั้งหมด (รวมที่ปิดใช้งาน)")]
    [EndpointDescription("""
        คืนสถานะ (`TblStatus`) ทุกแถวรวมที่ปิดใช้งาน เป็นรายการแบน เรียงตามชุดแล้วตามชื่อ
        แต่ละชุดมี 2 ชั้นผ่าน `refId` (สถานะหลักมี `refId` เท่ากับ `id` ของตัวเอง)
        `isType` (`OPEN`/`PENDING`/`CLOSE`/`CANCEL`) เป็นตัวกำหนดว่าเรื่องที่ใช้สถานะนี้ยังเปิดอยู่หรือปิดแล้ว

        **Query** `statusType` `SERVICE` (สถานะของเรื่อง) / `ACTIVITY` (สถานะของงาน) / ไม่ส่ง = ทั้งคู่,
        `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด

        **Error** 400 ค่าตัวกรองไม่ถูกต้อง · drop-down ใช้ `ListOfValues/GetStatus` · เอกสารเต็ม: `docs/Status.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AdminStatusResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetStatus(
        [FromQuery] string? statusType,
        [FromQuery] string? isEnable,
        CancellationToken cancellationToken)
    {
        var type = string.IsNullOrWhiteSpace(statusType) ? null : statusType.Trim().ToUpperInvariant();
        if (type is not null && !StatusTypes.All.Contains(type))
        {
            ModelState.AddModelError(nameof(statusType), $"Must be one of {string.Join(", ", StatusTypes.All)}.");
        }

        if (!TryParseIsEnable(isEnable, out var enable) || !ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var query = _db.TblStatuses.AsNoTracking();
        if (type is not null)
        {
            query = query.Where(s => s.StatusType == type);
        }

        if (enable is not null)
        {
            query = query.Where(s => s.IsEnable == enable);
        }

        var statuses = await query
            .OrderBy(s => s.StatusType)
            .ThenBy(s => s.NameTh)
            .ThenBy(s => s.Id)
            .ToListAsync(cancellationToken);

        return Ok(statuses.Select(ToStatusResponse));
    }

    /// <summary>
    /// เพิ่มสถานะ (<c>TblStatus</c>) ที่เปิดใช้งาน ไม่ส่ง <c>refId</c> = สถานะหลัก ส่ง = สถานะย่อยของสถานะหลักนั้น
    /// ซึ่งต้องเปิดใช้งานและอยู่ชุดเดียวกัน (มีได้ 2 ชั้น) ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// ส่ง <c>isDefault = T</c> = ตัวเดิมที่เป็นค่าเริ่มต้นในกลุ่มเดียวกันจะกลายเป็น <c>F</c>
    /// </summary>
    [HttpPost("AddStatus")]
    [RequirePage(PageCodes.Status, PageRight.Insert)]
    [EndpointSummary("เพิ่มสถานะ (สถานะหลักหรือสถานะย่อย)")]
    [EndpointDescription("""
        เพิ่มสถานะที่เปิดใช้งาน

        **Body**
        - `statusType` (บังคับ) `SERVICE` / `ACTIVITY` · `isType` (บังคับ) `OPEN` / `PENDING` / `CLOSE` / `CANCEL`
        - `nameTh` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย)
        - `refId` ไม่ส่ง = สถานะหลัก · ส่ง = สถานะย่อยของสถานะหลักนั้น (ต้องเปิดใช้งานและอยู่ชุดเดียวกัน)
        - `isDefault` `T` = ตัวที่เป็นค่าเริ่มต้นเดิมในกลุ่มเดียวกันจะกลายเป็น `F`

        แก้ `statusType`, `isType`, `refId` ภายหลังไม่ได้ จึงต้องเลือกให้ถูกตั้งแต่ตอนเพิ่ม

        **ผลลัพธ์** 201 สถานะที่สร้าง · **Error** 400 ข้อมูลไม่ถูกต้อง หรือ `refId` ใช้ไม่ได้
        """)]
    [ProducesResponseType(typeof(AdminStatusResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddStatus([FromBody] CreateStatusRequest request, CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        // The lock also keeps a main status from being disabled while a sub-status is added to it.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblStatus", cancellationToken);

        var refId = string.IsNullOrWhiteSpace(request.RefId) ? null : request.RefId.Trim();
        if (refId is not null && !await _db.TblStatuses.AsNoTracking().AnyAsync(
                s => s.Id == refId && s.RefId == s.Id && s.StatusType == request.StatusType && s.IsEnable == "T",
                cancellationToken))
        {
            ModelState.AddModelError(
                nameof(request.RefId), $"No enabled main {request.StatusType} status with id '{refId}'.");
            return ValidationProblem(ModelState);
        }

        // Set here rather than by the key generator, because a main status points at itself.
        var id = GuidStringValueGenerator.NewId();
        var now = StatusNow();
        var status = new TblStatus
        {
            Id = id,
            RefId = refId ?? id,
            NameTh = request.NameTh!.Trim(),
            NameEn = NameEnOrTh(request.NameEn, request.NameTh),
            StatusType = request.StatusType!,
            IsType = request.IsType!,
            IsDefault = request.IsDefault!,
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        _db.TblStatuses.Add(status);
        await _db.SaveChangesAsync(cancellationToken);
        await ClearOtherDefaultStatusesAsync(status, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ToStatusResponse(status));
    }

    /// <summary>
    /// แก้ชื่อ ค่าเริ่มต้น และสถานะเปิด/ปิดของสถานะ ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย แก้ <c>refId</c>, <c>statusType</c>
    /// และ <c>isType</c> ไม่ได้ เพราะเรื่องที่ใช้อยู่จะเปลี่ยนจากปิดเป็นเปิด (หรือกลับกัน) โดย <c>DateClosed</c> ไม่เปลี่ยนตาม
    /// เงื่อนไขการปิดและเปิดกลับดู <see cref="ChangeStatusAsync"/> (409)
    /// </summary>
    [HttpPut("UpdateStatus")]
    [RequirePage(PageCodes.Status, PageRight.Update)]
    [EndpointSummary("แก้ไขสถานะ (ชื่อ ค่าเริ่มต้น เปิด/ปิด)")]
    [EndpointDescription("""
        **Query** `id` (บังคับ)

        **Body** `nameTh`, `isDefault`, `isEnable` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย)
        แก้ `refId`, `statusType`, `isType` ไม่ได้ (เรื่องที่ใช้อยู่จะเปลี่ยนจากเปิดเป็นปิดโดย `dateClosed` ไม่ตาม)

        **ผลลัพธ์** 200 สถานะหลังแก้

        **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบ · 409 ปิดสถานะหลักที่ยังมีสถานะย่อยเปิดอยู่,
        ปิดสถานะงานประเภท `CLOSE` ตัวสุดท้าย (การเปิดเรื่องต้องใช้) หรือเปิดสถานะย่อยขณะที่สถานะหลักปิดอยู่
        """)]
    [ProducesResponseType(typeof(AdminStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateStatus(
        [FromQuery, Required] string? id,
        [FromBody] UpdateStatusRequest request,
        CancellationToken cancellationToken) =>
        ChangeStatusAsync(
            id!,
            status =>
            {
                status.NameTh = request.NameTh!.Trim();
                status.NameEn = NameEnOrTh(request.NameEn, request.NameTh);
                status.IsDefault = request.IsDefault!;
                status.IsEnable = request.IsEnable!;
            },
            cancellationToken);

    /// <summary>
    /// ลบสถานะโดยปิดใช้งาน (<c>IsEnable = F</c>) แถวยังอยู่ เรื่องและงานที่ใช้สถานะนี้ไม่เปลี่ยน เปิดกลับด้วย <c>UpdateStatus</c>
    /// ปิดสถานะหลักที่ยังมีสถานะย่อยเปิดใช้งานอยู่ไม่ได้ (409)
    /// </summary>
    [HttpDelete("DeleteStatus")]
    [RequirePage(PageCodes.Status, PageRight.Delete)]
    [EndpointSummary("ลบสถานะ (ปิดใช้งาน)")]
    [EndpointDescription("""
        ปิดใช้งาน (`IsEnable = F`) แถวยังอยู่ เรื่องและงานที่ใช้สถานะนี้ไม่เปลี่ยน เปิดกลับด้วย `UpdateStatus`

        **Query** `id` (บังคับ) · **ผลลัพธ์** 200 สถานะหลังปิด

        **Error** 404 ไม่พบ · 409 ยังมีสถานะย่อยเปิดใช้งานอยู่ หรือเป็นสถานะงานประเภท `CLOSE` ตัวสุดท้าย
        """)]
    [ProducesResponseType(typeof(AdminStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public Task<IActionResult> DeleteStatus([FromQuery, Required] string? id, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id!, status => status.IsEnable = "F", cancellationToken);

    private async Task<IActionResult> ChangeStatusAsync(
        string id,
        Action<TblStatus> change,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblStatus", cancellationToken);

        var status = await _db.TblStatuses.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (status is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลสถานะ"));
        }

        var wasEnabled = status.IsEnable == "T";
        change(status);

        var conflict = (wasEnabled, status.IsEnable) switch
        {
            (true, "F") => await FindDisableConflictAsync(status, cancellationToken),
            (false, "T") => await FindEnableConflictAsync(status, cancellationToken),
            _ => null,
        };
        if (conflict is not null)
        {
            return Conflict(new MessageResponse(StatusCodes.Status409Conflict, conflict));
        }

        // Saving values that did not change keeps the row's Updated.
        if (_db.Entry(status).State == EntityState.Modified)
        {
            status.Updated = StatusNow();
            status.UpdatedBy = actingEmployeeId;
            await _db.SaveChangesAsync(cancellationToken);
            await ClearOtherDefaultStatusesAsync(status, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return Ok(ToStatusResponse(status));
    }

    private async Task<string?> FindDisableConflictAsync(TblStatus status, CancellationToken cancellationToken)
    {
        if (await _db.TblStatuses.AsNoTracking().AnyAsync(
                s => s.RefId == status.Id && s.Id != status.Id && s.IsEnable == "T", cancellationToken))
        {
            return "ปิดใช้งานไม่ได้ เพราะยังมีสถานะย่อยที่เปิดใช้งานอยู่";
        }

        // AddNewService gives the first operation of every service such a status, and fails without one.
        if (status is { StatusType: StatusTypes.Activity, IsType: StatusIsTypes.Close }
            && !await _db.TblStatuses.AsNoTracking().AnyAsync(
                s => s.Id != status.Id
                    && s.StatusType == StatusTypes.Activity
                    && s.IsType == StatusIsTypes.Close
                    && s.IsEnable == "T",
                cancellationToken))
        {
            return "ปิดใช้งานไม่ได้ เพราะต้องมีสถานะของงานประเภทปิด (CLOSE) เปิดใช้งานอย่างน้อย 1 ตัว";
        }

        return null;
    }

    // An enabled sub-status whose main status is disabled would show up as a main status in the drop-downs.
    private async Task<string?> FindEnableConflictAsync(TblStatus status, CancellationToken cancellationToken) =>
        status.RefId == status.Id || await _db.TblStatuses.AsNoTracking().AnyAsync(
            s => s.Id == status.RefId && s.IsEnable == "T", cancellationToken)
            ? null
            : "เปิดใช้งานไม่ได้ เพราะสถานะหลักปิดใช้งานอยู่";

    /// <summary>
    /// ค่าเริ่มต้นมีได้ตัวเดียวต่อกลุ่ม: สถานะหลักของชุดเดียวกัน หรือสถานะย่อยของสถานะหลักเดียวกัน
    /// ไม่แก้ <c>Updated</c> ของแถวอื่นตามระบบเดิม
    /// </summary>
    private async Task ClearOtherDefaultStatusesAsync(TblStatus status, CancellationToken cancellationToken)
    {
        if (status.IsDefault != "T")
        {
            return;
        }

        var siblings = status.RefId == status.Id
            ? _db.TblStatuses.Where(s => s.RefId == s.Id && s.StatusType == status.StatusType)
            : _db.TblStatuses.Where(s => s.RefId == status.RefId && s.RefId != s.Id);

        await siblings
            .Where(s => s.Id != status.Id && s.IsDefault == "T")
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.IsDefault, "F"), cancellationToken);
    }

    // Unlike the other tables, Created/Updated of TblStatus hold "2011-06-06 15:13:35.0000000" as text.
    private static string StatusNow() =>
        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture);

    private static AdminStatusResponse ToStatusResponse(TblStatus status) => new()
    {
        Id = status.Id,
        RefId = status.RefId,
        StatusType = status.StatusType,
        NameTh = status.NameTh,
        NameEn = status.NameEn,
        IsType = status.IsType,
        IsDefault = status.IsDefault,
        IsEnable = status.IsEnable,
    };

    /// <summary>
    /// คืนระดับ (<c>TblLevel</c>) ทุกแถวรวมที่ปิดใช้งาน เรียงตามประเภท แล้วตาม <c>multiplier</c> สำหรับหน้าจัดการระดับ
    /// กรองด้วย <paramref name="levelType"/> (<c>SEVERITY</c>/<c>PRIORITY</c>/<c>SECRET</c>) และ
    /// <paramref name="isEnable"/> (<c>T</c>/<c>F</c>) ต่างจาก <c>ListOfValues/GetLevel</c>
    /// ที่ส่งเฉพาะระดับที่เปิดใช้งานของประเภทเดียว
    /// </summary>
    [HttpGet("GetLevel")]
    [RequirePage(PageCodes.Level)]
    [EndpointSummary("หน้าจัดการระดับ: รายการระดับทั้งหมด (รวมที่ปิดใช้งาน)")]
    [EndpointDescription("""
        คืนระดับ (`TblLevel`) ทุกแถวรวมที่ปิดใช้งาน เรียงตามประเภท แล้วตาม `multiplier`

        **Query** `levelType` `SEVERITY` (ความเร่งด่วน) / `PRIORITY` (ความสำคัญ) / `SECRET` (ชั้นความลับ) / ไม่ส่ง = ทุกประเภท,
        `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด

        **Error** 400 ค่าตัวกรองไม่ถูกต้อง · drop-down ใช้ `ListOfValues/GetLevel` · เอกสารเต็ม: `docs/Level.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AdminLevelResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetLevel(
        [FromQuery] string? levelType,
        [FromQuery] string? isEnable,
        CancellationToken cancellationToken)
    {
        var type = string.IsNullOrWhiteSpace(levelType) ? null : levelType.Trim().ToUpperInvariant();
        if (type is not null && !LevelTypes.All.Contains(type))
        {
            ModelState.AddModelError(nameof(levelType), $"Must be one of {string.Join(", ", LevelTypes.All)}.");
        }

        if (!TryParseIsEnable(isEnable, out var enable) || !ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var query = _db.TblLevels.AsNoTracking();
        if (type is not null)
        {
            query = query.Where(l => l.LevelType == type);
        }

        if (enable is not null)
        {
            query = query.Where(l => l.IsEnable == enable);
        }

        var levels = await query
            .OrderBy(l => l.LevelType)
            .ThenBy(l => l.Multiplier)
            .ThenBy(l => l.NameTh)
            .ThenBy(l => l.Id)
            .ToListAsync(cancellationToken);

        return Ok(levels.Select(ToLevelResponse));
    }

    /// <summary>
    /// เพิ่มระดับ (<c>TblLevel</c>) ที่เปิดใช้งาน ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// ส่ง <c>isDefault = T</c> = ตัวเดิมที่เป็นค่าเริ่มต้นของประเภทเดียวกันจะกลายเป็น <c>F</c>
    /// </summary>
    [HttpPost("AddLevel")]
    [RequirePage(PageCodes.Level, PageRight.Insert)]
    [EndpointSummary("เพิ่มระดับ (ความเร่งด่วน / ความสำคัญ / ชั้นความลับ)")]
    [EndpointDescription("""
        เพิ่มระดับที่เปิดใช้งาน

        **Body** `levelType` (บังคับ, `SEVERITY`/`PRIORITY`/`SECRET` แก้ภายหลังไม่ได้), `nameTh` (บังคับ),
        `nameEn` (ไม่ส่ง = ใช้ชื่อไทย), `multiplier` (บังคับ, 0–999 ใช้เรียงลำดับ),
        `isDefault` (`T` = ตัวที่เป็นค่าเริ่มต้นเดิมของประเภทเดียวกันจะกลายเป็น `F`)

        **ผลลัพธ์** 201 ระดับที่สร้าง · **Error** 400 ข้อมูลไม่ถูกต้อง
        """)]
    [ProducesResponseType(typeof(AdminLevelResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddLevel([FromBody] CreateLevelRequest request, CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        var now = DateTime.Now;
        var level = new TblLevel
        {
            NameTh = request.NameTh!.Trim(),
            NameEn = NameEnOrTh(request.NameEn, request.NameTh),
            LevelType = request.LevelType!,
            Multiplier = request.Multiplier,
            IsDefault = request.IsDefault!,
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblLevel", cancellationToken);

        _db.TblLevels.Add(level);
        await _db.SaveChangesAsync(cancellationToken);
        await ClearOtherDefaultLevelsAsync(level, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ToLevelResponse(level));
    }

    /// <summary>
    /// แก้ชื่อ <c>multiplier</c> ค่าเริ่มต้น และสถานะเปิด/ปิดของระดับ ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// แก้ <c>levelType</c> ไม่ได้ เพราะเรื่องที่ใช้อยู่จะมี id ผิดประเภทและบันทึกไม่ได้
    /// ส่ง <c>isDefault = T</c> = ตัวเดิมที่เป็นค่าเริ่มต้นของประเภทเดียวกันจะกลายเป็น <c>F</c>
    /// </summary>
    [HttpPut("UpdateLevel")]
    [RequirePage(PageCodes.Level, PageRight.Update)]
    [EndpointSummary("แก้ไขระดับ (ชื่อ multiplier ค่าเริ่มต้น เปิด/ปิด)")]
    [EndpointDescription("""
        **Query** `id` (บังคับ)

        **Body** `nameTh`, `multiplier` (0–999), `isDefault`, `isEnable` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย)
        แก้ `levelType` ไม่ได้ · `isDefault = T` = ตัวที่เป็นค่าเริ่มต้นเดิมของประเภทเดียวกันจะกลายเป็น `F`

        **ผลลัพธ์** 200 ระดับหลังแก้ · **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบ
        """)]
    [ProducesResponseType(typeof(AdminLevelResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public Task<IActionResult> UpdateLevel(
        [FromQuery, Required] string? id,
        [FromBody] UpdateLevelRequest request,
        CancellationToken cancellationToken) =>
        ChangeLevelAsync(
            id!,
            level =>
            {
                level.NameTh = request.NameTh!.Trim();
                level.NameEn = NameEnOrTh(request.NameEn, request.NameTh);
                level.Multiplier = request.Multiplier;
                level.IsDefault = request.IsDefault!;
                level.IsEnable = request.IsEnable!;
            },
            cancellationToken);

    /// <summary>
    /// ลบระดับโดยปิดใช้งาน (<c>IsEnable = F</c>) แถวยังอยู่เหมือนระบบเดิม เรื่องและบทบาทที่ใช้ระดับนี้ไม่เปลี่ยน
    /// เปิดกลับด้วย <c>UpdateLevel</c>
    /// </summary>
    [HttpDelete("DeleteLevel")]
    [RequirePage(PageCodes.Level, PageRight.Delete)]
    [EndpointSummary("ลบระดับ (ปิดใช้งาน)")]
    [EndpointDescription("""
        ปิดใช้งาน (`IsEnable = F`) แถวยังอยู่ เรื่องและบทบาทที่ใช้ระดับนี้ไม่เปลี่ยน เปิดกลับด้วย `UpdateLevel`

        **Query** `id` (บังคับ) · **ผลลัพธ์** 200 ระดับหลังปิด · **Error** 404 ไม่พบ
        """)]
    [ProducesResponseType(typeof(AdminLevelResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteLevel([FromQuery, Required] string? id, CancellationToken cancellationToken) =>
        ChangeLevelAsync(id!, level => level.IsEnable = "F", cancellationToken);

    private async Task<IActionResult> ChangeLevelAsync(
        string id,
        Action<TblLevel> change,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblLevel", cancellationToken);

        var level = await _db.TblLevels.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
        if (level is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลระดับ"));
        }

        change(level);

        // Saving values that did not change keeps the row's Updated.
        if (_db.Entry(level).State == EntityState.Modified)
        {
            level.Updated = DateTime.Now;
            level.UpdatedBy = actingEmployeeId;
            await _db.SaveChangesAsync(cancellationToken);
            await ClearOtherDefaultLevelsAsync(level, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return Ok(ToLevelResponse(level));
    }

    /// <summary>
    /// ค่าเริ่มต้นมีได้ตัวเดียวต่อประเภท รวมตัวที่ปิดใช้งาน เพื่อไม่ให้มีสองตัวเมื่อเปิดกลับ
    /// ไม่แก้ <c>Updated</c> ของแถวอื่นตามระบบเดิม
    /// </summary>
    private async Task ClearOtherDefaultLevelsAsync(TblLevel level, CancellationToken cancellationToken)
    {
        if (level.IsDefault != "T")
        {
            return;
        }

        await _db.TblLevels
            .Where(l => l.LevelType == level.LevelType && l.Id != level.Id && l.IsDefault == "T")
            .ExecuteUpdateAsync(set => set.SetProperty(l => l.IsDefault, "F"), cancellationToken);
    }

    private static AdminLevelResponse ToLevelResponse(TblLevel level) => new()
    {
        Id = level.Id,
        LevelType = level.LevelType,
        NameTh = level.NameTh,
        NameEn = level.NameEn,
        Multiplier = level.Multiplier,
        IsDefault = level.IsDefault,
        IsEnable = level.IsEnable,
    };

    /// <summary>
    /// คืนประเภท (<c>TblCategory</c>) ทุกแถวรวมที่ปิดใช้งาน เป็นรายการเรียบเรียงตามชุดแล้วตามชื่อ สำหรับหน้าจัดการประเภท
    /// กรองด้วย <paramref name="categoryType"/> (<c>SERVICE</c>/<c>CONTACT</c>/<c>ACTIVITY</c>) และ
    /// <paramref name="isEnable"/> (<c>T</c>/<c>F</c>) ต่างจาก <c>ListOfValues/GetCategory</c>
    /// ที่ส่งเฉพาะประเภทที่เปิดใช้งาน
    /// </summary>
    [HttpGet("GetServiceType")]
    [RequirePage(PageCodes.Category, OrPage = PageCodes.Report)]
    [EndpointSummary("หน้าจัดการประเภท: ประเภททุกชุด (บริการ / การรับสาย / งาน) รวมที่ปิดใช้งาน")]
    [EndpointDescription("""
        คืนประเภท (`TblCategory`) ทุกแถวรวมที่ปิดใช้งาน เป็นรายการแบน เรียงตามชุดแล้วตามชื่อ ต่อเป็นต้นไม้ด้วย `refId`
        (ประเภทหลักมี `refId` เท่ากับ `id` ของตัวเอง)

        **Query** `categoryType` `SERVICE` ประเภทบริการ / `CONTACT` ประเภทการรับสาย / `ACTIVITY` ประเภทงาน / ไม่ส่ง = ทุกชุด,
        `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด

        **Error** 400 ค่าตัวกรองไม่ถูกต้อง · drop-down ใช้ `ListOfValues/GetCategory` · เอกสารเต็ม: `docs/ServiceType.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AdminServiceTypeResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetServiceType(
        [FromQuery] string? categoryType,
        [FromQuery] string? isEnable,
        CancellationToken cancellationToken)
    {
        var type = string.IsNullOrWhiteSpace(categoryType) ? null : categoryType.Trim().ToUpperInvariant();
        if (type is not null && !CategoryTypes.All.Contains(type))
        {
            ModelState.AddModelError(nameof(categoryType), $"Must be one of {string.Join(", ", CategoryTypes.All)}.");
        }

        if (!TryParseIsEnable(isEnable, out var enable) || !ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var query = _db.TblCategories.AsNoTracking();
        if (type is not null)
        {
            query = query.Where(c => c.CategoryType == type);
        }

        if (enable is not null)
        {
            query = query.Where(c => c.IsEnable == enable);
        }

        var categories = await query
            .OrderBy(c => c.CategoryType)
            .ThenBy(c => c.NameTh)
            .ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);

        return Ok(categories.Select(ToServiceTypeResponse));
    }

    /// <summary>
    /// เพิ่มประเภท (<c>TblCategory</c>) ที่เปิดใช้งาน ไม่ส่ง <c>refId</c> = ประเภทหลัก ส่ง = อยู่ใต้ประเภทนั้น
    /// ซึ่งต้องเปิดใช้งาน อยู่ชุดเดียวกัน และไม่ลึกเกินที่หน้าจอแสดงได้ (<see cref="MaxCategoryDepth"/>)
    /// ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย ส่ง <c>isDefault = T</c> = ตัวเดิมที่เป็นค่าเริ่มต้นใต้ประเภทเดียวกันจะกลายเป็น <c>F</c>
    /// </summary>
    [HttpPost("AddServiceType")]
    [RequirePage(PageCodes.Category, PageRight.Insert)]
    [EndpointSummary("เพิ่มประเภท (บริการ / การรับสาย / งาน)")]
    [EndpointDescription("""
        เพิ่มประเภทที่เปิดใช้งาน

        **Body**
        - `categoryType` (บังคับ) `SERVICE` / `CONTACT` / `ACTIVITY` แก้ภายหลังไม่ได้
        - `nameTh` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย), `remark`
        - `refId` ไม่ส่ง = ประเภทหลัก · ส่ง = อยู่ใต้ประเภทนั้น (ต้องเปิดใช้งานและอยู่ชุดเดียวกัน)
          ความลึก: `CONTACT` ไม่เกิน 3 ชั้น (กลุ่ม → radio → drop-down), `ACTIVITY` ชั้นเดียว, `SERVICE` ไม่จำกัด
        - `isDefault` `T` = ตัวที่เป็นค่าเริ่มต้นเดิมใต้ประเภทเดียวกันจะกลายเป็น `F`

        ประเภทการรับสายที่เพิ่มใหม่จะไม่มีช่องของตัวเองในรายงาน 05/06

        **ผลลัพธ์** 201 ประเภทที่สร้าง · **Error** 400 ข้อมูลไม่ถูกต้อง `refId` ใช้ไม่ได้ หรือลึกเกินกำหนด
        """)]
    [ProducesResponseType(typeof(AdminServiceTypeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddServiceType(
        [FromBody] CreateServiceTypeRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        // The lock also keeps a category from being disabled while one is added under it.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblCategory", cancellationToken);

        var refId = string.IsNullOrWhiteSpace(request.RefId) ? null : request.RefId.Trim();
        if (refId is not null)
        {
            if (!await _db.TblCategories.AsNoTracking().AnyAsync(
                    c => c.Id == refId && c.CategoryType == request.CategoryType && c.IsEnable == "T",
                    cancellationToken))
            {
                ModelState.AddModelError(
                    nameof(request.RefId), $"No enabled {request.CategoryType} category with id '{refId}'.");
                return ValidationProblem(ModelState);
            }

            var maxDepth = MaxCategoryDepth(request.CategoryType!);
            if (await GetCategoryDepthAsync(refId, request.CategoryType!, cancellationToken) >= maxDepth)
            {
                ModelState.AddModelError(
                    nameof(request.RefId), $"{request.CategoryType} categories can have at most {maxDepth} level(s).");
                return ValidationProblem(ModelState);
            }
        }

        // Set here rather than by the key generator, because a main category points at itself.
        var id = GuidStringValueGenerator.NewId();
        var now = DateTime.Now;
        var category = new TblCategory
        {
            Id = id,
            RefId = refId ?? id,
            NameTh = request.NameTh!.Trim(),
            NameEn = NameEnOrTh(request.NameEn, request.NameTh),
            CategoryType = request.CategoryType!,
            Remark = string.IsNullOrWhiteSpace(request.Remark) ? null : request.Remark.Trim(),
            IsDefault = request.IsDefault!,
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        _db.TblCategories.Add(category);
        await _db.SaveChangesAsync(cancellationToken);
        if (category.IsDefault == "T")
        {
            await ClearOtherDefaultCategoriesAsync(category, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ToServiceTypeResponse(category));
    }

    /// <summary>
    /// แก้ชื่อ <c>remark</c> ค่าเริ่มต้น และสถานะเปิด/ปิดของประเภท ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// ไม่ส่ง <c>remark</c> = คงเดิม แก้ <c>refId</c> และ <c>categoryType</c> ไม่ได้
    /// เงื่อนไขการปิดและเปิดกลับดู <see cref="ChangeCategoryAsync"/> (409)
    /// </summary>
    [HttpPut("UpdateServiceType")]
    [RequirePage(PageCodes.Category, PageRight.Update)]
    [EndpointSummary("แก้ไขประเภท (ชื่อ remark ค่าเริ่มต้น เปิด/ปิด)")]
    [EndpointDescription("""
        **Query** `id` (บังคับ)

        **Body** `nameTh`, `isDefault`, `isEnable` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย), `remark` (ไม่ส่ง/`null` = คงเดิม)
        แก้ `refId` และ `categoryType` ไม่ได้

        ระวังการเปลี่ยนชื่อ: รายงาน 05/06 และ frontend จับคู่ชื่อของบางประเภท เปลี่ยนแล้วจะผิดโดยไม่มี error
        (รายการอยู่ใน `docs/ServiceType.md`)

        **ผลลัพธ์** 200 ประเภทหลังแก้

        **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบ · 409 ปิดประเภทที่ยังมีประเภทย่อยเปิดอยู่,
        ปิดประเภท "Call - Inbound" ที่ระบบใช้กับงานแรกของทุกเรื่อง หรือเปิดประเภทย่อยขณะที่ประเภทหลักปิดอยู่
        """)]
    [ProducesResponseType(typeof(AdminServiceTypeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateServiceType(
        [FromQuery, Required] string? id,
        [FromBody] UpdateServiceTypeRequest request,
        CancellationToken cancellationToken) =>
        ChangeCategoryAsync(
            id!,
            category =>
            {
                category.NameTh = request.NameTh!.Trim();
                category.NameEn = NameEnOrTh(request.NameEn, request.NameTh);
                category.IsDefault = request.IsDefault!;
                category.IsEnable = request.IsEnable!;

                // Null keeps it, so that a client that does not show the field cannot erase it.
                if (request.Remark is not null)
                {
                    category.Remark = string.IsNullOrWhiteSpace(request.Remark) ? null : request.Remark.Trim();
                }
            },
            cancellationToken);

    /// <summary>
    /// ลบประเภทโดยปิดใช้งาน (<c>IsEnable = F</c>) แถวยังอยู่ เรื่อง สาย และงานที่ใช้ประเภทนี้ไม่เปลี่ยน
    /// เปิดกลับด้วย <c>UpdateServiceType</c> ปิดประเภทที่ยังมีประเภทย่อยเปิดใช้งานอยู่ไม่ได้ (409)
    /// </summary>
    [HttpDelete("DeleteServiceType")]
    [RequirePage(PageCodes.Category, PageRight.Delete)]
    [EndpointSummary("ลบประเภท (ปิดใช้งาน)")]
    [EndpointDescription("""
        ปิดใช้งาน (`IsEnable = F`) แถวยังอยู่ เรื่อง สาย และงานที่ใช้ประเภทนี้ไม่เปลี่ยน เปิดกลับด้วย `UpdateServiceType`

        **Query** `id` (บังคับ) · **ผลลัพธ์** 200 ประเภทหลังปิด

        **Error** 404 ไม่พบ · 409 ยังมีประเภทย่อยเปิดใช้งานอยู่ หรือเป็นประเภทที่ระบบใช้กับงานแรกของทุกเรื่อง
        """)]
    [ProducesResponseType(typeof(AdminServiceTypeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public Task<IActionResult> DeleteServiceType([FromQuery, Required] string? id, CancellationToken cancellationToken) =>
        ChangeCategoryAsync(id!, category => category.IsEnable = "F", cancellationToken);

    private async Task<IActionResult> ChangeCategoryAsync(
        string id,
        Action<TblCategory> change,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblCategory", cancellationToken);

        var category = await _db.TblCategories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (category is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลประเภท"));
        }

        var wasEnabled = category.IsEnable == "T";
        var wasDefault = category.IsDefault == "T";
        change(category);

        var conflict = (wasEnabled, category.IsEnable) switch
        {
            (true, "F") => await FindDisableConflictAsync(category, cancellationToken),
            (false, "T") => await FindEnableConflictAsync(category, cancellationToken),
            _ => null,
        };
        if (conflict is not null)
        {
            return Conflict(new MessageResponse(StatusCodes.Status409Conflict, conflict));
        }

        // Saving values that did not change keeps the row's Updated.
        if (_db.Entry(category).State == EntityState.Modified)
        {
            category.Updated = DateTime.Now;
            category.UpdatedBy = actingEmployeeId;
            await _db.SaveChangesAsync(cancellationToken);

            // Only when it becomes the default: many legacy siblings are T at once, and renaming one of them
            // must not change the others.
            if (!wasDefault && category.IsDefault == "T")
            {
                await ClearOtherDefaultCategoriesAsync(category, cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);

        return Ok(ToServiceTypeResponse(category));
    }

    private async Task<string?> FindDisableConflictAsync(TblCategory category, CancellationToken cancellationToken)
    {
        if (await _db.TblCategories.AsNoTracking().AnyAsync(
                c => c.RefId == category.Id && c.Id != category.Id && c.IsEnable == "T", cancellationToken))
        {
            return "ปิดใช้งานไม่ได้ เพราะยังมีประเภทย่อยที่เปิดใช้งานอยู่";
        }

        // Every service's first operation has this category, and UpdateServiceOperations refuses a disabled one.
        return category.Id == ServicesController.InitialOperationCategoryId
            ? "ปิดใช้งานไม่ได้ เพราะระบบใช้ประเภทนี้กับงานแรกของทุกเรื่อง"
            : null;
    }

    // An enabled category whose parent is disabled would show up as a main category in the drop-downs.
    private async Task<string?> FindEnableConflictAsync(TblCategory category, CancellationToken cancellationToken) =>
        category.RefId == category.Id || await _db.TblCategories.AsNoTracking().AnyAsync(
            c => c.Id == category.RefId && c.IsEnable == "T", cancellationToken)
            ? null
            : "เปิดใช้งานไม่ได้ เพราะประเภทหลักปิดใช้งานอยู่";

    /// <summary>
    /// ค่าเริ่มต้นของประเภทที่อยู่ใต้ประเภทเดียวกัน หรือของประเภทหลักในชุดเดียวกัน ไม่แก้ <c>Updated</c> ของแถวอื่นตามระบบเดิม
    /// </summary>
    private Task ClearOtherDefaultCategoriesAsync(TblCategory category, CancellationToken cancellationToken)
    {
        var siblings = category.RefId == category.Id
            ? _db.TblCategories.Where(c => c.RefId == c.Id && c.CategoryType == category.CategoryType)
            : _db.TblCategories.Where(c => c.RefId == category.RefId && c.RefId != c.Id);

        return siblings
            .Where(c => c.Id != category.Id && c.IsDefault == "T")
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.IsDefault, "F"), cancellationToken);
    }

    /// <summary>
    /// จำนวนชั้นที่หน้าจอแสดงได้: การรับสายมีกลุ่ม → radio → drop-down (ลึกกว่านั้นบันทึกสายไม่ได้)
    /// ประเภทงานเป็นรายการชั้นเดียว ส่วนประเภทบริการไม่จำกัด
    /// </summary>
    private static int MaxCategoryDepth(string categoryType) => categoryType switch
    {
        CategoryTypes.Contact => 3,
        CategoryTypes.Activity => 1,
        _ => int.MaxValue,
    };

    /// <summary>ชั้นของประเภท (ประเภทหลัก = 1) มีไม่ถึงร้อยแถว จึงโหลดทั้งชุดมาไล่ในหน่วยความจำ</summary>
    private async Task<int> GetCategoryDepthAsync(string id, string categoryType, CancellationToken cancellationToken)
    {
        var parents = await _db.TblCategories.AsNoTracking()
            .Where(c => c.CategoryType == categoryType)
            .ToDictionaryAsync(c => c.Id, c => c.RefId, cancellationToken);

        // Bounded by the number of rows, in case RefId forms a cycle.
        var depth = 1;
        while (depth <= parents.Count && parents.TryGetValue(id, out var parent) && parent != id)
        {
            id = parent;
            depth++;
        }

        return depth;
    }

    private static AdminServiceTypeResponse ToServiceTypeResponse(TblCategory category) => new()
    {
        Id = category.Id,
        RefId = category.RefId,
        CategoryType = category.CategoryType,
        NameTh = category.NameTh,
        NameEn = category.NameEn,
        Remark = category.Remark,
        IsDefault = category.IsDefault,
        IsEnable = category.IsEnable,
    };

    /// <summary>
    /// คืนหน่วยงาน (<c>TblOrganization</c>) รวมที่ปิดใช้งาน แบ่งหน้า สำหรับตารางในหน้าจัดการหน่วยงาน
    /// กรองด้วยชื่อ (<c>search</c>) กระทรวง (<c>refId</c>) และ <c>isEnable</c> ได้ เรียงเป็นกลุ่มตามชื่อกระทรวง
    /// (กระทรวงก่อน แล้วกรมของมันตามชื่อ) แต่ละแถวมีชื่อกระทรวง (<c>refNameTh</c>) ในตัว
    /// ต่างจาก <c>ListOfValues/GetOrganization</c> ที่ส่งเฉพาะที่เปิดใช้งาน ทั้งหมดในครั้งเดียว สำหรับ drop-down
    /// </summary>
    [HttpGet("GetOrganization")]
    [RequirePage(PageCodes.Organization)]
    [EndpointSummary("หน้าจัดการหน่วยงาน: ค้นหาหน่วยงาน (รวมที่ปิดใช้งาน) แบ่งหน้า")]
    [EndpointDescription("""
        คืนหน่วยงาน (`TblOrganization`) รวมที่ปิดใช้งาน แบ่งหน้า เรียงเป็นกลุ่มตามชื่อกระทรวง (กระทรวงก่อน แล้วกรมของมันตามชื่อ)
        แต่ละแถวมีชื่อกระทรวง (`refNameTh`) ในตัว

        **Query**
        - `search` ส่วนหนึ่งของชื่อ · `refId` เฉพาะกระทรวงนั้นและกรมในสังกัด · `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด
        - `pageNumber` เริ่มที่ 1, `pageSize` 1–100 (ค่าเริ่มต้น 20)

        **ผลลัพธ์** 200 `{ status, message, data, meta.pagination }` · **Error** 400 ค่าตัวกรองหรือค่าหน้าไม่ถูกต้อง

        drop-down (เฉพาะที่เปิดใช้งาน ทั้งหมดในครั้งเดียว) ใช้ `ListOfValues/GetOrganization` · เอกสารเต็ม: `docs/Organization.md`
        """)]
    [ProducesResponseType(typeof(PagedEnvelope<AdminOrganizationListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetOrganization(
        [FromQuery] OrganizationListRequest request,
        CancellationToken cancellationToken)
    {
        if (request.PageNumber < 1)
        {
            ModelState.AddModelError(nameof(request.PageNumber), "PageNumber must be 1 or greater.");
        }

        if (request.PageSize is < 1 or > MaxPageSize)
        {
            ModelState.AddModelError(nameof(request.PageSize), $"PageSize must be between 1 and {MaxPageSize}.");
        }

        if (!TryParseIsEnable(request.IsEnable, out var enable) || !ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var organizations = _db.TblOrganizations.AsNoTracking();
        if (enable is not null)
        {
            organizations = organizations.Where(o => o.IsEnable == enable);
        }

        if (!string.IsNullOrWhiteSpace(request.RefId))
        {
            var refId = request.RefId.Trim();
            organizations = organizations.Where(o => o.RefId == refId);
        }

        // The Thai linguistic collation makes LIKE miss partly typed names, so compare in a binary collation,
        // lower-cased on both sides because it is case-sensitive (as GetAllEmployee does).
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLowerInvariant();
            organizations = organizations.Where(o =>
                EF.Functions.Collate(o.NameTh.ToLower(), BinaryCollation).Contains(search)
                || EF.Functions.Collate(o.NameEn!.ToLower(), BinaryCollation).Contains(search));
        }

        var total = await organizations.CountAsync(cancellationToken);

        // long, because a huge PageNumber would overflow int into a negative OFFSET (a SQL error).
        var skip = (long)(request.PageNumber - 1) * request.PageSize;
        List<AdminOrganizationListItemResponse> data = [];
        if (skip < total)
        {
            // Id is the key, so the join adds no rows. Names repeat across ministries (สำนักงานรัฐมนตรี),
            // so the ids make the order total and a row cannot move between pages.
            data = await (
                from organization in organizations
                join main in _db.TblOrganizations.AsNoTracking() on organization.RefId equals main.Id into mains
                from main in mains.DefaultIfEmpty()
                orderby main.NameTh,
                    main.Id,
                    organization.RefId == organization.Id ? 0 : 1,
                    organization.NameTh,
                    organization.Id
                select new AdminOrganizationListItemResponse
                {
                    Id = organization.Id,
                    RefId = organization.RefId,
                    RefNameTh = main != null ? main.NameTh : null,
                    NameTh = organization.NameTh,
                    NameEn = organization.NameEn,
                    Remark = organization.Remark,
                    IsDefault = organization.IsDefault,
                    IsEnable = organization.IsEnable,
                })
                .Skip((int)skip)
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);
        }

        return Ok(new PagedEnvelope<AdminOrganizationListItemResponse>
        {
            Message = total == 0 ? "ไม่พบข้อมูล" : $"พบข้อมูล {total} รายการ",
            Data = data,
            Meta = new PagedMeta
            {
                Pagination = new PaginationMeta
                {
                    CurrentPage = request.PageNumber,
                    PerPage = request.PageSize,
                    Total = total,
                    TotalPages = (int)Math.Ceiling(total / (double)request.PageSize),
                },
            },
        });
    }

    /// <summary>
    /// เพิ่มหน่วยงาน (<c>TblOrganization</c>) ที่เปิดใช้งาน ไม่ส่ง <c>refId</c> = หน่วยงานหลัก (กระทรวง)
    /// ส่ง = หน่วยงานย่อย (กรม) ของหน่วยงานหลักนั้น ซึ่งต้องเปิดใช้งาน (มีได้ 2 ชั้น) ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// ส่ง <c>isDefault = T</c> = ตัวเดิมที่เป็นค่าเริ่มต้นในกลุ่มเดียวกันจะกลายเป็น <c>F</c>
    /// </summary>
    [HttpPost("AddOrganization")]
    [RequirePage(PageCodes.Organization, PageRight.Insert)]
    [EndpointSummary("เพิ่มหน่วยงาน (กระทรวง หรือกรม)")]
    [EndpointDescription("""
        เพิ่มหน่วยงานที่เปิดใช้งาน

        **Body** `nameTh` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย), `remark`,
        `refId` ไม่ส่ง = หน่วยงานหลัก (กระทรวง) · ส่ง = หน่วยงานย่อย (กรม) ของกระทรวงนั้น (ต้องเปิดใช้งาน มีได้ 2 ชั้น)
        `isDefault` `T` = ตัวที่เป็นค่าเริ่มต้นเดิมในกลุ่มเดียวกันจะกลายเป็น `F`

        **ผลลัพธ์** 201 หน่วยงานที่สร้าง · **Error** 400 ข้อมูลไม่ถูกต้อง หรือ `refId` ไม่ใช่กระทรวงที่เปิดใช้งาน
        """)]
    [ProducesResponseType(typeof(AdminOrganizationResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddOrganization(
        [FromBody] CreateOrganizationRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        // The lock also keeps a main organization from being disabled while a sub-organization is added to it.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblOrganization", cancellationToken);

        var refId = string.IsNullOrWhiteSpace(request.RefId) ? null : request.RefId.Trim();
        if (refId is not null && !await _db.TblOrganizations.AsNoTracking().AnyAsync(
                o => o.Id == refId && o.RefId == o.Id && o.IsEnable == "T", cancellationToken))
        {
            ModelState.AddModelError(nameof(request.RefId), $"No enabled main organization with id '{refId}'.");
            return ValidationProblem(ModelState);
        }

        // Set here rather than by the key generator, because a main organization points at itself.
        var id = GuidStringValueGenerator.NewId();
        var now = NowToSecond();
        var organization = new TblOrganization
        {
            Id = id,
            RefId = refId ?? id,
            NameTh = request.NameTh!.Trim(),
            NameEn = NameEnOrTh(request.NameEn, request.NameTh),
            Remark = string.IsNullOrWhiteSpace(request.Remark) ? null : request.Remark.Trim(),
            IsDefault = request.IsDefault!,
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        _db.TblOrganizations.Add(organization);
        await _db.SaveChangesAsync(cancellationToken);
        if (organization.IsDefault == "T")
        {
            await ClearOtherDefaultOrganizationsAsync(organization, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ToOrganizationResponse(organization));
    }

    /// <summary>
    /// แก้ชื่อ <c>remark</c> ค่าเริ่มต้น และสถานะเปิด/ปิดของหน่วยงาน ไม่ส่ง <c>nameEn</c> = ใช้ชื่อไทย
    /// ไม่ส่ง <c>remark</c> = คงเดิม ย้ายไปหน่วยงานหลักอื่นไม่ได้ (แก้ <c>refId</c> ไม่ได้)
    /// <c>isEnable = F</c> ของหน่วยงานหลักปิดหน่วยงานย่อยทั้งหมดด้วย เหมือน <c>DeleteOrganization</c>
    /// เปิดหน่วยงานย่อยกลับขณะที่หน่วยงานหลักยังปิดอยู่ไม่ได้ (409)
    /// </summary>
    [HttpPut("UpdateOrganization")]
    [RequirePage(PageCodes.Organization, PageRight.Update)]
    [EndpointSummary("แก้ไขหน่วยงาน (ชื่อ remark ค่าเริ่มต้น เปิด/ปิด)")]
    [EndpointDescription("""
        **Query** `id` (บังคับ)

        **Body** `nameTh`, `isDefault`, `isEnable` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย), `remark` (ไม่ส่ง/`null` = คงเดิม)
        ย้ายไปกระทรวงอื่นไม่ได้ (แก้ `refId` ไม่ได้)
        `isEnable = F` ของกระทรวง = ปิดกรมที่ยังเปิดอยู่ทั้งหมดด้วย (เหมือน `DeleteOrganization`)

        **ผลลัพธ์** 200 หน่วยงานหลังแก้

        **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบ · 409 เปิดกรมกลับขณะที่กระทรวงยังปิดอยู่
        """)]
    [ProducesResponseType(typeof(AdminOrganizationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateOrganization(
        [FromQuery, Required] string? id,
        [FromBody] UpdateOrganizationRequest request,
        CancellationToken cancellationToken) =>
        ChangeOrganizationAsync(
            id!,
            organization =>
            {
                organization.NameTh = request.NameTh!.Trim();
                organization.NameEn = NameEnOrTh(request.NameEn, request.NameTh);
                organization.IsDefault = request.IsDefault!;
                organization.IsEnable = request.IsEnable!;

                // Null keeps it, so that a client that does not show the field cannot erase it.
                if (request.Remark is not null)
                {
                    organization.Remark = string.IsNullOrWhiteSpace(request.Remark) ? null : request.Remark.Trim();
                }
            },
            cancellationToken);

    /// <summary>
    /// ลบหน่วยงานโดยปิดใช้งาน (<c>IsEnable = F</c>) ไม่ลบแถวจริง เรื่องและพนักงานที่อ้างหน่วยงานนี้ไม่เปลี่ยน
    /// ปิดหน่วยงานหลัก (กระทรวง) = ปิดหน่วยงานย่อย (กรม) ที่ยังเปิดอยู่ทั้งหมดด้วยเหมือนระบบเดิม
    /// เปิดกลับด้วย <c>UpdateOrganization</c> ซึ่งเปิดเฉพาะแถวนั้น หน่วยงานย่อยต้องเปิดกลับทีละตัว
    /// </summary>
    [HttpDelete("DeleteOrganization")]
    [RequirePage(PageCodes.Organization, PageRight.Delete)]
    [EndpointSummary("ลบหน่วยงาน (ปิดใช้งาน)")]
    [EndpointDescription("""
        ปิดใช้งาน (`IsEnable = F`) แถวยังอยู่ เรื่องและพนักงานที่อ้างหน่วยงานนี้ไม่เปลี่ยน
        แต่เปิดเรื่องใหม่ด้วยหน่วยงานนี้ไม่ได้ ปิดกระทรวง = ปิดกรมที่ยังเปิดอยู่ทั้งหมดด้วยเหมือนระบบเดิม
        เปิดกลับด้วย `UpdateOrganization` ซึ่งเปิดเฉพาะแถวนั้น กรมต้องเปิดกลับทีละตัว

        **Query** `id` (บังคับ) · **ผลลัพธ์** 200 หน่วยงานหลังปิด · **Error** 404 ไม่พบ
        """)]
    [ProducesResponseType(typeof(AdminOrganizationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteOrganization([FromQuery, Required] string? id, CancellationToken cancellationToken) =>
        ChangeOrganizationAsync(id!, organization => organization.IsEnable = "F", cancellationToken);

    private async Task<IActionResult> ChangeOrganizationAsync(
        string id,
        Action<TblOrganization> change,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblOrganization", cancellationToken);

        var organization = await _db.TblOrganizations.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (organization is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลหน่วยงาน"));
        }

        var wasEnabled = organization.IsEnable == "T";
        var wasDefault = organization.IsDefault == "T";
        change(organization);

        if (!wasEnabled && organization.IsEnable == "T"
            && await FindEnableConflictAsync(organization, cancellationToken) is { } conflict)
        {
            return Conflict(new MessageResponse(StatusCodes.Status409Conflict, conflict));
        }

        // Saving values that did not change keeps the row's Updated.
        if (_db.Entry(organization).State == EntityState.Modified)
        {
            var now = NowToSecond();
            organization.Updated = now;
            organization.UpdatedBy = actingEmployeeId;
            await _db.SaveChangesAsync(cancellationToken);

            // Disabling a main organization disables its enabled sub-organizations too, as the legacy
            // OrganizationRepo.Delete did (with their Updated). Enabling it again leaves them disabled.
            if (wasEnabled && organization.IsEnable == "F" && organization.RefId == organization.Id)
            {
                var disabled = await _db.TblOrganizations
                    .Where(o => o.RefId == organization.Id && o.Id != organization.Id && o.IsEnable == "T")
                    .ExecuteUpdateAsync(
                        set => set
                            .SetProperty(o => o.IsEnable, "F")
                            .SetProperty(o => o.Updated, now)
                            .SetProperty(o => o.UpdatedBy, actingEmployeeId),
                        cancellationToken);
                _logger.LogInformation(
                    "Organization {OrganizationId} disabled with {Count} sub-organizations by {EmployeeId}.",
                    organization.Id,
                    disabled,
                    actingEmployeeId);
            }

            // Only when it becomes the default, so that saving a row that is already T leaves the others alone.
            if (!wasDefault && organization.IsDefault == "T")
            {
                await ClearOtherDefaultOrganizationsAsync(organization, cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);

        return Ok(ToOrganizationResponse(organization));
    }

    // An enabled sub-organization whose main organization is disabled would show up as a main one in the drop-downs.
    private async Task<string?> FindEnableConflictAsync(TblOrganization organization, CancellationToken cancellationToken) =>
        organization.RefId == organization.Id || await _db.TblOrganizations.AsNoTracking().AnyAsync(
            o => o.Id == organization.RefId && o.IsEnable == "T", cancellationToken)
            ? null
            : "เปิดใช้งานไม่ได้ เพราะหน่วยงานหลักปิดใช้งานอยู่";

    /// <summary>
    /// ค่าเริ่มต้นมีได้ตัวเดียวต่อกลุ่ม: หน่วยงานหลักทั้งหมด หรือหน่วยงานย่อยของหน่วยงานหลักเดียวกัน
    /// รวมตัวที่ปิดใช้งาน ไม่แก้ <c>Updated</c> ของแถวอื่นตามระบบเดิม
    /// </summary>
    private Task ClearOtherDefaultOrganizationsAsync(TblOrganization organization, CancellationToken cancellationToken)
    {
        var siblings = organization.RefId == organization.Id
            ? _db.TblOrganizations.Where(o => o.RefId == o.Id)
            : _db.TblOrganizations.Where(o => o.RefId == organization.RefId && o.RefId != o.Id);

        return siblings
            .Where(o => o.Id != organization.Id && o.IsDefault == "T")
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.IsDefault, "F"), cancellationToken);
    }

    private static AdminOrganizationResponse ToOrganizationResponse(TblOrganization organization) => new()
    {
        Id = organization.Id,
        RefId = organization.RefId,
        NameTh = organization.NameTh,
        NameEn = organization.NameEn,
        Remark = organization.Remark,
        IsDefault = organization.IsDefault,
        IsEnable = organization.IsEnable,
    };

    /// <summary>
    /// คืนประกาศ (<c>TblBroadcast</c>) ทุกแถวรวมที่ปิดใช้งาน พร้อมกลุ่มที่เห็น สำหรับหน้าจัดการประกาศ
    /// ตัวที่เปิดใช้งานขึ้นก่อนตามลำดับ (<c>seq</c>) ตามด้วยตัวที่ปิดแล้ว แก้ล่าสุดก่อน ส่ง <paramref name="isEnable"/>
    /// เพื่อกรอง ประกาศที่ผู้ใช้ควรเห็นตอนนี้อยู่ที่ <c>ListOfValues/GetBroadcast</c>
    /// </summary>
    [HttpGet("GetBroadcast")]
    [RequirePage(PageCodes.Broadcast)]
    [EndpointSummary("หน้าจัดการประกาศ: ประกาศทั้งหมด (รวมที่ปิดใช้งาน)")]
    [EndpointDescription("""
        คืนประกาศ (`TblBroadcast`) ทุกแถวรวมที่ปิดใช้งาน พร้อมกลุ่มที่เห็น ไม่แบ่งหน้า
        ตัวที่เปิดใช้งานขึ้นก่อนตามลำดับ (`seq`) ตามด้วยตัวที่ปิดแล้ว แก้ล่าสุดก่อน

        **Query** `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด

        ประกาศที่ผู้ใช้ควรเห็นตอนนี้ (แถบด้านบน) อยู่ที่ `ListOfValues/GetBroadcast` · เอกสารเต็ม: `docs/Broadcast.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AdminBroadcastResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetBroadcast([FromQuery] string? isEnable, CancellationToken cancellationToken)
    {
        if (!TryParseIsEnable(isEnable, out var enable))
        {
            return ValidationProblem(ModelState);
        }

        var query = _db.TblBroadcasts.AsNoTracking();
        if (enable is not null)
        {
            query = query.Where(b => b.IsEnable == enable);
        }

        // A few dozen rows, so they are ordered here, where the two halves can sort differently.
        var broadcasts = await query.ToListAsync(cancellationToken);
        var ordered = broadcasts
            .Where(b => b.IsEnable == "T")
            .OrderBy(b => b.Seq ?? int.MaxValue)
            .ThenBy(b => b.Created)
            .Concat(broadcasts.Where(b => b.IsEnable != "T").OrderByDescending(b => b.Updated))
            .ToList();

        var groups = await LoadBroadcastGroupsAsync(ordered.Select(b => b.Id).ToList(), cancellationToken);

        return Ok(ordered.Select(b => ToBroadcastResponse(b, groups[b.Id])));
    }

    /// <summary>
    /// เพิ่มประกาศที่เปิดใช้งาน ไม่ส่ง <c>seq</c> = ต่อท้าย ส่ง = แทรกที่ลำดับนั้น ตัวอื่นเลื่อนลง
    /// ไม่ส่ง <c>groupIds</c> หรือส่งว่าง = ทุกคนเห็น ไม่ส่ง <c>titleEn</c>/<c>descriptionEn</c> = ใช้ภาษาไทย
    /// </summary>
    [HttpPost("AddBroadcast")]
    [RequirePage(PageCodes.Broadcast, PageRight.Insert)]
    [EndpointSummary("เพิ่มประกาศ")]
    [EndpointDescription("""
        เพิ่มประกาศที่เปิดใช้งาน

        **Body**
        - `titleTh` (บังคับ, ไม่เกิน 250) · `descriptionTh` (บังคับ) HTML ไม่เกิน 50,000 ตัวอักษร
        - `titleEn` / `descriptionEn` ไม่ส่ง = ใช้ภาษาไทย
        - `dateStart` (บังคับ) `yyyy-MM-dd` · `dateExpire` วันสุดท้ายที่แสดง ไม่ก่อน `dateStart` ไม่ส่ง = ไม่หมดอายุ
        - `seq` ไม่ส่ง = ต่อท้าย · ส่ง = แทรกที่ลำดับนั้น ตัวอื่นเลื่อนลง
        - `groupIds` (เป็นข้อความ เช่น `"21"`) จาก `ListOfValues/GetEmployeeGroup` ไม่ส่ง/`[]` = ทุกคนเห็น
        - `broadcastType`, `remark` ไม่บังคับ

        ลำดับของประกาศที่เปิดอยู่ถูกเรียงใหม่เป็น 1..n ทุกครั้งที่เพิ่ม แก้ หรือลบ หลังบันทึกให้โหลด `GetBroadcast` ใหม่ทั้งรายการ

        **ผลลัพธ์** 201 ประกาศที่สร้าง · **Error** 400 ข้อมูลไม่ถูกต้อง หรือกลุ่มไม่มี/ปิดใช้งาน
        """)]
    [ProducesResponseType(typeof(AdminBroadcastResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddBroadcast(
        [FromBody] CreateBroadcastRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        ValidateBroadcastDates(request.DateStart, request.DateExpire);
        var groupIds = ParseBroadcastGroupIds(request.GroupIds) ?? [];
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        // The lock keeps two requests from numbering the order at the same time.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblBroadcast", cancellationToken);

        await ValidateAddedBroadcastGroupsAsync(groupIds, cancellationToken);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var now = DateTime.Now;
        var broadcast = new TblBroadcast
        {
            Id = GuidStringValueGenerator.NewId(),
            TitleTh = request.TitleTh!.Trim(),
            TitleEn = NameEnOrTh(request.TitleEn, request.TitleTh),
            DescriptionTh = request.DescriptionTh!.Trim(),
            DescriptionEn = NameEnOrTh(request.DescriptionEn, request.DescriptionTh),
            DateStart = request.DateStart!.Value.ToDateTime(TimeOnly.MinValue),
            DateExpire = request.DateExpire?.ToDateTime(TimeOnly.MinValue),
            BroadcastType = EmptyToNull(request.BroadcastType),
            Remark = EmptyToNull(request.Remark),
            HaveGroup = groupIds.Count > 0 ? "T" : "F",
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };
        foreach (var groupId in groupIds)
        {
            broadcast.TblBroadcastGroups.Add(NewBroadcastGroup(groupId, actingEmployeeId, now));
        }

        await NumberBroadcastsAsync(broadcast, request.Seq, keepPlace: false, cancellationToken);
        _db.TblBroadcasts.Add(broadcast);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var groups = await LoadBroadcastGroupsAsync([broadcast.Id], cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ToBroadcastResponse(broadcast, groups[broadcast.Id]));
    }

    /// <summary>
    /// แก้ประกาศทั้งแถว ไม่ส่ง <c>seq</c> = ลำดับเดิม ไม่ส่ง <c>groupIds</c> = กลุ่มเดิม ส่ง <c>[]</c> = ทุกคนเห็น
    /// ไม่ส่ง <c>broadcastType</c>/<c>remark</c> = คงเดิม <c>isEnable = F</c> = ออกจากลำดับเหมือน <c>DeleteBroadcast</c>
    /// </summary>
    [HttpPut("UpdateBroadcast")]
    [RequirePage(PageCodes.Broadcast, PageRight.Update)]
    [EndpointSummary("แก้ไขประกาศ เปิด/ปิด หรือย้ายลำดับ")]
    [EndpointDescription("""
        **Query** `id` (บังคับ)

        **Body** เหมือน `AddBroadcast` บวก `isEnable` (บังคับ) แทนที่ทุก field ยกเว้นตัวที่ "ไม่ส่ง = คงเดิม":
        - `seq` ไม่ส่ง = ลำดับเดิม · ส่ง = ย้ายไปลำดับนั้น
        - `groupIds` ไม่ส่ง = กลุ่มเดิม · `[]` = ทุกคนเห็น · ส่งรายการ = แทนที่ทั้งชุด
        - `broadcastType`, `remark` ไม่ส่ง = คงเดิม · `""` = ล้าง
        - `dateExpire` ส่ง `null` = ไม่มีวันหมดอายุ (ถูกแทนที่ ไม่ใช่คงเดิม)

        `isEnable = F` = ออกจากลำดับเหมือน `DeleteBroadcast` · `T` ให้ประกาศที่ปิดอยู่ = เปิดกลับไปต่อท้าย (หรือที่ `seq` ที่ส่ง)

        **ผลลัพธ์** 200 ประกาศหลังแก้ · **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบ
        """)]
    [ProducesResponseType(typeof(AdminBroadcastResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateBroadcast(
        [FromQuery, Required] string? id,
        [FromBody] UpdateBroadcastRequest request,
        CancellationToken cancellationToken)
    {
        ValidateBroadcastDates(request.DateStart, request.DateExpire);
        var groupIds = ParseBroadcastGroupIds(request.GroupIds);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        return await ChangeBroadcastAsync(
            id!,
            broadcast =>
            {
                broadcast.TitleTh = request.TitleTh!.Trim();
                broadcast.TitleEn = NameEnOrTh(request.TitleEn, request.TitleTh);
                broadcast.DescriptionTh = request.DescriptionTh!.Trim();
                broadcast.DescriptionEn = NameEnOrTh(request.DescriptionEn, request.DescriptionTh);
                broadcast.DateStart = request.DateStart!.Value.ToDateTime(TimeOnly.MinValue);
                broadcast.DateExpire = request.DateExpire?.ToDateTime(TimeOnly.MinValue);
                broadcast.IsEnable = request.IsEnable!;

                // Null keeps them, so that a client that does not show the fields cannot erase them.
                if (request.BroadcastType is not null)
                {
                    broadcast.BroadcastType = EmptyToNull(request.BroadcastType);
                }

                if (request.Remark is not null)
                {
                    broadcast.Remark = EmptyToNull(request.Remark);
                }
            },
            request.Seq,
            groupIds,
            cancellationToken);
    }

    /// <summary>
    /// ลบประกาศโดยปิดใช้งาน (<c>IsEnable = F</c>) เหมือนระบบเดิม ประกาศออกจากลำดับ ตัวที่อยู่ถัดไปเลื่อนขึ้น
    /// กลุ่มที่กำหนดไว้ยังอยู่ เปิดกลับด้วย <c>UpdateBroadcast</c>
    /// </summary>
    [HttpDelete("DeleteBroadcast")]
    [RequirePage(PageCodes.Broadcast, PageRight.Delete)]
    [EndpointSummary("ลบประกาศ (ปิดใช้งาน)")]
    [EndpointDescription("""
        ปิดใช้งาน (`IsEnable = F`) เหมือนระบบเดิม แถวและกลุ่มที่กำหนดไว้ยังอยู่ ประกาศออกจากลำดับ ตัวถัดไปเลื่อนขึ้น
        ลบตัวที่ปิดอยู่แล้วก็ได้ 200 เปิดกลับด้วย `UpdateBroadcast` (`isEnable: "T"`)

        **Query** `id` (บังคับ) · **ผลลัพธ์** 200 ประกาศหลังปิด · **Error** 404 ไม่พบ
        """)]
    [ProducesResponseType(typeof(AdminBroadcastResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public Task<IActionResult> DeleteBroadcast([FromQuery, Required] string? id, CancellationToken cancellationToken) =>
        ChangeBroadcastAsync(id!, broadcast => broadcast.IsEnable = "F", null, null, cancellationToken);

    private async Task<IActionResult> ChangeBroadcastAsync(
        string id,
        Action<TblBroadcast> change,
        int? seq,
        List<int>? groupIds,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblBroadcast", cancellationToken);

        var broadcast = await _db.TblBroadcasts
            .Include(b => b.TblBroadcastGroups)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (broadcast is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลประกาศ"));
        }

        var now = DateTime.Now;
        var wasEnabled = broadcast.IsEnable == "T";
        change(broadcast);

        var groupsChanged = false;
        if (groupIds is not null)
        {
            // Groups it already has may be kept even if they have been disabled since.
            var current = broadcast.TblBroadcastGroups.Where(g => g.IsEnable == "T").Select(g => g.GroupId);
            await ValidateAddedBroadcastGroupsAsync(groupIds.Except(current).ToList(), cancellationToken);
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            groupsChanged = ReplaceBroadcastGroups(broadcast, groupIds, actingEmployeeId, now);
        }

        await NumberBroadcastsAsync(broadcast, seq, keepPlace: wasEnabled, cancellationToken);

        // Saving values that did not change keeps the row's Updated. The others' new numbers are saved either way.
        if (groupsChanged || _db.Entry(broadcast).State == EntityState.Modified)
        {
            broadcast.Updated = now;
            broadcast.UpdatedBy = actingEmployeeId;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var groups = await LoadBroadcastGroupsAsync([broadcast.Id], cancellationToken);
        return Ok(ToBroadcastResponse(broadcast, groups[broadcast.Id]));
    }

    /// <summary>
    /// Numbers the enabled broadcasts 1, 2, 3, … in their current order, with <paramref name="broadcast"/> at
    /// <paramref name="seq"/> when it is enabled. Without <paramref name="seq"/> it keeps its place when
    /// <paramref name="keepPlace"/>, otherwise it goes last. The legacy page did the same, so the numbers in the
    /// drop-down stay 1 to n. Only <c>Seq</c> changes on the other rows, not their <c>Updated</c>.
    /// </summary>
    private async Task NumberBroadcastsAsync(
        TblBroadcast broadcast,
        int? seq,
        bool keepPlace,
        CancellationToken cancellationToken)
    {
        var others = await _db.TblBroadcasts
            .Where(b => b.IsEnable == "T" && b.Id != broadcast.Id)
            .ToListAsync(cancellationToken);
        var order = others.OrderBy(b => b.Seq ?? int.MaxValue).ThenBy(b => b.Created).ToList();

        if (broadcast.IsEnable == "T")
        {
            var place = (broadcast.Seq ?? int.MaxValue, broadcast.Created);
            var index = seq is not null ? seq.Value - 1
                : keepPlace ? order.Count(b => (b.Seq ?? int.MaxValue, b.Created).CompareTo(place) < 0)
                : order.Count;
            order.Insert(Math.Clamp(index, 0, order.Count), broadcast);
        }

        for (var i = 0; i < order.Count; i++)
        {
            if (order[i].Seq != i + 1)
            {
                order[i].Seq = i + 1;
            }
        }
    }

    /// <summary>
    /// Makes the broadcast's enabled groups exactly <paramref name="groupIds"/>. Rows no longer wanted are deleted,
    /// as the legacy page did; nothing reads disabled rows. Returns whether anything changed.
    /// </summary>
    private bool ReplaceBroadcastGroups(TblBroadcast broadcast, List<int> groupIds, string actingEmployeeId, DateTime now)
    {
        var kept = new HashSet<int>();
        var changed = false;
        foreach (var row in broadcast.TblBroadcastGroups.ToList())
        {
            if (row.IsEnable == "T" && groupIds.Contains(row.GroupId) && kept.Add(row.GroupId))
            {
                continue;
            }

            _db.TblBroadcastGroups.Remove(row);
            broadcast.TblBroadcastGroups.Remove(row);
            changed = true;
        }

        foreach (var groupId in groupIds.Where(g => !kept.Contains(g)))
        {
            broadcast.TblBroadcastGroups.Add(NewBroadcastGroup(groupId, actingEmployeeId, now));
            changed = true;
        }

        broadcast.HaveGroup = groupIds.Count > 0 ? "T" : "F";
        return changed;
    }

    private static TblBroadcastGroup NewBroadcastGroup(int groupId, string actingEmployeeId, DateTime now) => new()
    {
        Id = GuidStringValueGenerator.NewId(),
        GroupId = groupId,
        IsEnable = "T",
        Created = now,
        CreatedBy = actingEmployeeId,
        Updated = now,
        UpdatedBy = actingEmployeeId,
    };

    /// <summary>The broadcasts' enabled groups with their names, by broadcast id, sorted by name.</summary>
    private async Task<ILookup<string, BroadcastGroupItemResponse>> LoadBroadcastGroupsAsync(
        List<string> broadcastIds,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from bg in _db.TblBroadcastGroups.AsNoTracking()
            join g in _db.TblUserGroups.AsNoTracking() on bg.GroupId equals g.GroupId into userGroups
            from g in userGroups.DefaultIfEmpty()
            where broadcastIds.Contains(bg.BroadcastId) && bg.IsEnable == "T"
            orderby g.GroupName, bg.GroupId
            select new { bg.BroadcastId, bg.GroupId, Name = g.GroupName, Enable = g.Enable })
            .ToListAsync(cancellationToken);

        return rows
            .DistinctBy(r => (r.BroadcastId, r.GroupId))
            .ToLookup(r => r.BroadcastId, r => new BroadcastGroupItemResponse
            {
                Id = r.GroupId.ToString(CultureInfo.InvariantCulture),
                Name = r.Name ?? string.Empty,
                IsEnable = r.Enable ?? "F",
            });
    }

    private void ValidateBroadcastDates(DateOnly? dateStart, DateOnly? dateExpire)
    {
        if (dateStart is not null && dateExpire is not null && dateExpire < dateStart)
        {
            ModelState.AddModelError(nameof(CreateBroadcastRequest.DateExpire), "dateExpire must not be before dateStart.");
        }
    }

    /// <summary>
    /// The distinct group ids, or null when the caller sent no list. An id that is not a number is reported in
    /// <see cref="ControllerBase.ModelState"/>.
    /// </summary>
    private List<int>? ParseBroadcastGroupIds(List<string?>? groupIds)
    {
        if (groupIds is null)
        {
            return null;
        }

        var result = new List<int>();
        foreach (var groupId in groupIds)
        {
            if (int.TryParse(groupId?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                result.Add(id);
            }
            else
            {
                ModelState.AddModelError(nameof(CreateBroadcastRequest.GroupIds), $"'{groupId}' is not a group id.");
            }
        }

        return result.Distinct().ToList();
    }

    /// <summary>
    /// A group can be added when <c>GET /ListOfValues/GetEmployeeGroup</c> lists it (enabled, under an enabled main
    /// group), the groups employees are put in.
    /// </summary>
    private async Task ValidateAddedBroadcastGroupsAsync(List<int> groupIds, CancellationToken cancellationToken)
    {
        if (groupIds.Count == 0)
        {
            return;
        }

        var selectable = await (
            from g in _db.TblUserGroups.AsNoTracking()
            join parent in _db.TblUserGroups.AsNoTracking() on g.RefGroupId equals parent.GroupId
            where groupIds.Contains(g.GroupId)
                && g.Enable == "T" && parent.Enable == "T" && parent.RefGroupId == parent.GroupId
            select g.GroupId)
            .ToListAsync(cancellationToken);

        foreach (var id in groupIds.Except(selectable))
        {
            ModelState.AddModelError(nameof(CreateBroadcastRequest.GroupIds), $"No enabled group with id '{id}'.");
        }
    }

    private static AdminBroadcastResponse ToBroadcastResponse(
        TblBroadcast broadcast,
        IEnumerable<BroadcastGroupItemResponse> groups) => new()
    {
        Id = broadcast.Id,
        Seq = broadcast.Seq,
        TitleTh = broadcast.TitleTh,
        TitleEn = broadcast.TitleEn,
        DescriptionTh = broadcast.DescriptionTh,
        DescriptionEn = broadcast.DescriptionEn,
        DateStart = DateOnly.FromDateTime(broadcast.DateStart),
        DateExpire = broadcast.DateExpire is { } expire ? DateOnly.FromDateTime(expire) : null,
        BroadcastType = broadcast.BroadcastType,
        Remark = broadcast.Remark,
        IsEnable = broadcast.IsEnable,
        Groups = groups.ToList(),
        Updated = broadcast.Updated,
    };

    // ----- Role, page rights and the page register -----

    /// <summary>
    /// คืนบทบาท (<c>TblRole</c>) ทุกแถวรวมที่ปิดใช้งาน เรียงตามชื่อ พร้อมจำนวนพนักงานที่ใช้อยู่ สำหรับหน้าจัดการบทบาท
    /// ต่างจาก <c>ListOfValues/GetRole</c> ที่ส่งเฉพาะบทบาทที่เปิดใช้งาน
    /// </summary>
    [HttpGet("GetRole")]
    [RequirePage(PageCodes.Role)]
    [EndpointSummary("หน้าจัดการบทบาท: รายการบทบาททั้งหมด (รวมที่ปิดใช้งาน)")]
    [EndpointDescription("""
        คืนบทบาท (`TblRole`) ทุกแถวรวมที่ปิดใช้งาน เรียงตามชื่อ `employeeCount` = พนักงานที่เปิดใช้งานและใช้บทบาทนี้อยู่
        (ปิดบทบาทได้เมื่อเป็น 0)

        **Query** `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด

        drop-down ใช้ `ListOfValues/GetRole` · สิทธิ์ของแต่ละบทบาทอยู่ที่ `GetRolePage` · เอกสารเต็ม: `docs/Permission.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AdminRoleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetRole([FromQuery] string? isEnable, CancellationToken cancellationToken)
    {
        if (!TryParseIsEnable(isEnable, out var enable))
        {
            return ValidationProblem(ModelState);
        }

        var query = _db.TblRoles.AsNoTracking();
        if (enable is not null)
        {
            query = query.Where(r => r.IsEnable == enable);
        }

        return Ok(await ProjectRoles(query.OrderBy(r => r.NameTh).ThenBy(r => r.Id)).ToListAsync(cancellationToken));
    }

    /// <summary>
    /// เพิ่มบทบาท (<c>TblRole</c>) ที่เปิดใช้งาน ยังไม่มีสิทธิ์หน้าใดจนกว่าจะบันทึกด้วย <see cref="UpdateRolePage"/>
    /// </summary>
    [HttpPost("AddRole")]
    [RequirePage(PageCodes.Role, PageRight.Insert, AlwaysEnforce = true)]
    [EndpointSummary("เพิ่มบทบาท")]
    [EndpointDescription("""
        เพิ่มบทบาทที่เปิดใช้งาน บทบาทใหม่ยังไม่มีสิทธิ์หน้าใด ต้องกำหนดต่อด้วย `UpdateRolePage`

        **Body** `nameTh`, `levelSecretId` (บังคับ) = `id` ของชั้นความลับที่เปิดใช้งาน จาก `ListOfValues/GetLevel` ชุด `SECRET`,
        `nameEn` (ไม่ส่ง = ใช้ชื่อไทย), `isDefault` (`T` = ตัวที่เป็นค่าเริ่มต้นเดิมจะกลายเป็น `F`),
        `isAdmin` (เก็บค่าอย่างเดียว ไม่ให้สิทธิ์อะไร)

        **ผลลัพธ์** 201 บทบาทที่สร้าง · **Error** 400 ข้อมูลไม่ถูกต้อง
        """)]
    [ProducesResponseType(typeof(AdminRoleResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddRole([FromBody] CreateRoleRequest request, CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        var levelSecretId = request.LevelSecretId!.Trim();
        await CheckSecretLevelAsync(nameof(request.LevelSecretId), levelSecretId, cancellationToken);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var now = LegacyNow();
        var role = new TblRole
        {
            NameTh = request.NameTh!.Trim(),
            NameEn = NameEnOrTh(request.NameEn, request.NameTh),
            LevelSecretId = levelSecretId,
            IsDefault = request.IsDefault!,
            IsAdmin = request.IsAdmin!,
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblRole", cancellationToken);

        _db.TblRoles.Add(role);
        await _db.SaveChangesAsync(cancellationToken);
        await ClearOtherDefaultRolesAsync(role, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, await LoadRoleAsync(role.Id, cancellationToken));
    }

    /// <summary>
    /// แก้ชื่อ ชั้นความลับ ค่าเริ่มต้น และสถานะเปิด/ปิดของบทบาท ปิดบทบาทของตัวเอง หรือบทบาทที่ยังมีพนักงานใช้อยู่ไม่ได้ (409)
    /// </summary>
    [HttpPut("UpdateRole")]
    [RequirePage(PageCodes.Role, PageRight.Update, AlwaysEnforce = true)]
    [EndpointSummary("แก้ไขบทบาท (ชื่อ ชั้นความลับ ค่าเริ่มต้น เปิด/ปิด)")]
    [EndpointDescription("""
        **Query** `id` (บังคับ)

        **Body** `nameTh`, `levelSecretId`, `isDefault`, `isAdmin`, `isEnable` (บังคับ), `nameEn` (ไม่ส่ง = ใช้ชื่อไทย)
        `levelSecretId` ต้องเป็นชั้นความลับที่เปิดใช้งาน หรือค่าเดิมของบทบาท

        **ระวัง** กฎเปิดเรื่องซ้ำหลังปิดเกิน 60 นาที (`Services/UpdateService`) จับบทบาทจาก `nameEn` ว่า `System Admin`,
        `Supervisor`, `Super User` เปลี่ยนชื่อเหล่านี้แล้วสิทธิ์นั้นจะหายไป

        **ผลลัพธ์** 200 บทบาทหลังแก้

        **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบ · 409 ปิดบทบาทของตัวเอง หรือบทบาทที่ยังมีพนักงานที่เปิดใช้งานใช้อยู่
        """)]
    [ProducesResponseType(typeof(AdminRoleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateRole(
        [FromQuery, Required] string? id,
        [FromBody] UpdateRoleRequest request,
        CancellationToken cancellationToken) =>
        ChangeRoleAsync(
            id!,
            role =>
            {
                role.NameTh = request.NameTh!.Trim();
                role.NameEn = NameEnOrTh(request.NameEn, request.NameTh);
                role.LevelSecretId = request.LevelSecretId!.Trim();
                role.IsDefault = request.IsDefault!;
                role.IsAdmin = request.IsAdmin!;
                role.IsEnable = request.IsEnable!;
            },
            cancellationToken);

    /// <summary>
    /// ลบบทบาทโดยปิดใช้งาน (<c>IsEnable = F</c>) แถวและสิทธิ์ต่อหน้ายังอยู่ เปิดกลับด้วย <see cref="UpdateRole"/>
    /// ปิดบทบาทของตัวเอง หรือบทบาทที่ยังมีพนักงานใช้อยู่ไม่ได้ (409)
    /// </summary>
    [HttpDelete("DeleteRole")]
    [RequirePage(PageCodes.Role, PageRight.Delete, AlwaysEnforce = true)]
    [EndpointSummary("ลบบทบาท (ปิดใช้งาน)")]
    [EndpointDescription("""
        ปิดใช้งาน (`IsEnable = F`) แถวและสิทธิ์ต่อหน้ายังอยู่ เปิดกลับด้วย `UpdateRole`

        **Query** `id` (บังคับ) · **ผลลัพธ์** 200 บทบาทหลังปิด

        **Error** 404 ไม่พบ · 409 บทบาทของตัวเอง หรือบทบาทที่ยังมีพนักงานที่เปิดใช้งานใช้อยู่
        """)]
    [ProducesResponseType(typeof(AdminRoleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public Task<IActionResult> DeleteRole([FromQuery, Required] string? id, CancellationToken cancellationToken) =>
        ChangeRoleAsync(id!, role => role.IsEnable = "F", cancellationToken);

    private async Task<IActionResult> ChangeRoleAsync(
        string id,
        Action<TblRole> change,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync("TblRole", cancellationToken);

        var role = await _db.TblRoles.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (role is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลบทบาท"));
        }

        var wasEnabled = role.IsEnable == "T";
        var currentLevelSecretId = role.LevelSecretId;
        change(role);

        // The current level passes unchecked: one legacy role has a value that is no level.
        if (role.LevelSecretId != currentLevelSecretId)
        {
            await CheckSecretLevelAsync(nameof(role.LevelSecretId), role.LevelSecretId, cancellationToken);
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }
        }

        // A disabled role gives no rights, so its employees would see an empty application.
        if (wasEnabled && role.IsEnable == "F")
        {
            if (role.Id == User.FindFirst(AuthClaimTypes.Role)?.Value)
            {
                return Conflict(new MessageResponse(
                    StatusCodes.Status409Conflict, "ปิดใช้งานบทบาทของตัวเองไม่ได้"));
            }

            var employeeCount = await _db.TblEmployees.AsNoTracking()
                .CountAsync(e => e.RoleId == role.Id && e.IsEnable == "T", cancellationToken);
            if (employeeCount > 0)
            {
                return Conflict(new MessageResponse(
                    StatusCodes.Status409Conflict,
                    $"ปิดใช้งานไม่ได้ เพราะยังมีพนักงานใช้บทบาทนี้อยู่ {employeeCount} คน"));
            }
        }

        // Saving values that did not change keeps the row's Updated.
        if (_db.Entry(role).State == EntityState.Modified)
        {
            role.Updated = LegacyNow();
            role.UpdatedBy = actingEmployeeId;
            await _db.SaveChangesAsync(cancellationToken);
            await ClearOtherDefaultRolesAsync(role, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        _permissions.Evict(role.Id);

        return Ok(await LoadRoleAsync(role.Id, cancellationToken));
    }

    /// <summary><c>TblRole.LevelSecretId</c> ต้องเป็นระดับชุด <c>SECRET</c> ที่เปิดใช้งาน ไม่ใช่ก็ใส่ error ใน <c>ModelState</c></summary>
    private async Task CheckSecretLevelAsync(string field, string levelId, CancellationToken cancellationToken)
    {
        if (!await _db.TblLevels.AsNoTracking().AnyAsync(
                l => l.Id == levelId && l.LevelType == LevelTypes.Secret && l.IsEnable == "T", cancellationToken))
        {
            ModelState.AddModelError(field, $"No enabled SECRET TblLevel row with Id '{levelId}'.");
        }
    }

    /// <summary>ค่าเริ่มต้นมีได้ตัวเดียว ด้วยกฎเดียวกับ <see cref="ClearOtherDefaultGendersAsync"/></summary>
    private async Task ClearOtherDefaultRolesAsync(TblRole role, CancellationToken cancellationToken)
    {
        if (role.IsDefault != "T")
        {
            return;
        }

        await _db.TblRoles
            .Where(r => r.Id != role.Id && r.IsDefault == "T")
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.IsDefault, "F"), cancellationToken);
    }

    private Task<AdminRoleResponse> LoadRoleAsync(string id, CancellationToken cancellationToken) =>
        ProjectRoles(_db.TblRoles.AsNoTracking().Where(r => r.Id == id)).FirstAsync(cancellationToken);

    private IQueryable<AdminRoleResponse> ProjectRoles(IQueryable<TblRole> roles) =>
        roles.Select(r => new AdminRoleResponse
        {
            Id = r.Id,
            NameTh = r.NameTh,
            NameEn = r.NameEn,
            LevelSecretId = r.LevelSecretId,
            LevelSecretName = _db.TblLevels.Where(l => l.Id == r.LevelSecretId).Select(l => l.NameTh).FirstOrDefault(),
            IsDefault = r.IsDefault,
            IsAdmin = r.IsAdmin,
            IsEnable = r.IsEnable,
            EmployeeCount = _db.TblEmployees.Count(e => e.RoleId == r.Id && e.IsEnable == "T"),
        });

    /// <summary>คืนทะเบียนหน้า (<c>TblPage</c>) ทุกแถวรวมที่ปิดใช้งาน อ่านอย่างเดียว เพราะโค้ดอ้างหน้าด้วย <see cref="PageCodes"/></summary>
    [HttpGet("GetPage")]
    [RequirePage(PageCodes.Page)]
    [EndpointSummary("ทะเบียนหน้า (แท็บและเมนูย่อย) ที่กำหนดสิทธิ์ได้")]
    [EndpointDescription("""
        คืนหน้า (`TblPage`) ทุกแถวรวมที่ปิดใช้งาน `code` คือชื่อที่ API และ frontend ใช้อ้างหน้า
        `pageAdmin = T` = แท็บผู้ดูแลระบบและเมนูย่อย อ่านอย่างเดียว การเพิ่มหน้าต้องแก้โค้ดด้วยทุกครั้ง

        **Query** `isEnable` `T` / `F` / ไม่ส่ง = ทั้งหมด · เอกสารเต็ม: `docs/Permission.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AdminPageResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPage([FromQuery] string? isEnable, CancellationToken cancellationToken)
    {
        if (!TryParseIsEnable(isEnable, out var enable))
        {
            return ValidationProblem(ModelState);
        }

        var query = _db.TblPages.AsNoTracking();
        if (enable is not null)
        {
            query = query.Where(p => p.IsEnable == enable);
        }

        return Ok(await query
            .OrderBy(p => p.PageAdmin)
            .ThenBy(p => p.PageFileName)
            .Select(p => new AdminPageResponse
            {
                Id = p.Id,
                Code = p.PageFileName,
                NameTh = p.PageNameTh,
                NameEn = p.PageNameEn,
                PageAdmin = p.PageAdmin,
                IsEnable = p.IsEnable,
            })
            .ToListAsync(cancellationToken));
    }

    /// <summary>สิทธิ์ของบทบาทหนึ่งในทุกหน้าที่เปิดใช้งาน หน้าที่ยังไม่มีแถวใน <c>TblRolePage</c> ได้ flag เป็น F ทั้งหมด</summary>
    [HttpGet("GetRolePage")]
    [RequirePage(PageCodes.RolePage)]
    [EndpointSummary("สิทธิ์ต่อหน้าของบทบาท")]
    [EndpointDescription("""
        คืนทุกหน้าที่เปิดใช้งาน พร้อมสิทธิ์ของบทบาทนั้น (`TblRolePage`)
        หน้าที่บทบาทยังไม่มีแถวได้ `hasRow: false` และ flag เป็น `F` ทั้งหมด

        **Query** `roleId` (บังคับ) = `id` จาก `GetRole`

        **ผลลัพธ์** 200 สิทธิ์ของบทบาท · **Error** 400 ไม่ได้ส่ง `roleId` · 404 ไม่พบบทบาท · เอกสารเต็ม: `docs/Permission.md`
        """)]
    [ProducesResponseType(typeof(RolePageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRolePage(
        [FromQuery, Required] string? roleId,
        CancellationToken cancellationToken)
    {
        var role = await _db.TblRoles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roleId, cancellationToken);
        return role is null
            ? NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลบทบาท"))
            : Ok(await LoadRolePagesAsync(role, cancellationToken));
    }

    /// <summary>
    /// บันทึกสิทธิ์ทั้งชุดของบทบาท หน้าที่ไม่ได้ส่งมาถูกลบแถว แถวที่ไม่เปลี่ยนคง <c>Updated</c> เดิม
    /// แถวของหน้าที่ปิดใช้งานไม่ถูกแตะ เพราะ <see cref="GetRolePage"/> ไม่ได้แสดง
    /// </summary>
    [HttpPut("UpdateRolePage")]
    [RequirePage(PageCodes.RolePage, PageRight.Update, AlwaysEnforce = true)]
    [EndpointSummary("บันทึกสิทธิ์ต่อหน้าของบทบาท (ทั้งชุด)")]
    [EndpointDescription("""
        แทนที่สิทธิ์ทั้งชุดของบทบาท **หน้าที่ไม่ได้ส่งมาจะเสียสิทธิ์** จึงต้องส่งครบทุกหน้าจาก `GetRolePage`

        **Body** `roleId`, `pages[]` แต่ละรายการมี `pageId` (หน้าที่เปิดใช้งาน ห้ามซ้ำ) และ flag 8 ตัว `T`/`F` ครบทุกตัว:
        `isOpen`, `isInsert`, `isUpdate`, `isDelete`, `isSearch`, `isDownload`, `isPrint`, `isAdmin`

        **ผลลัพธ์** 200 สิทธิ์หลังบันทึก (รูปเดียวกับ `GetRolePage`) มีผลกับผู้ใช้ที่ login อยู่ภายใน 60 วินาที

        **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบบทบาท ·
        409 ถอดสิทธิ์เปิดหรือแก้หน้า `RolePage` ออกจากบทบาทของตัวเอง (จะไม่มีใครแก้สิทธิ์คืนได้)
        """)]
    [ProducesResponseType(typeof(RolePageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateRolePage(
        [FromBody] UpdateRolePageRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return NoEmployee();
        }

        var roleId = request.RoleId!.Trim();
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync($"RolePage:{roleId}", cancellationToken);

        var role = await _db.TblRoles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roleId, cancellationToken);
        if (role is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลบทบาท"));
        }

        var enabledPages = await _db.TblPages.AsNoTracking()
            .Where(p => p.IsEnable == "T")
            .ToDictionaryAsync(p => p.Id, p => p.PageFileName, cancellationToken);

        var items = new Dictionary<string, UpdateRolePageItem>();
        foreach (var item in request.Pages!)
        {
            var pageId = item?.PageId?.Trim() ?? string.Empty;
            if (!enabledPages.ContainsKey(pageId))
            {
                ModelState.AddModelError(nameof(request.Pages), $"No enabled page with id '{pageId}'.");
            }
            else if (!items.TryAdd(pageId, item!))
            {
                ModelState.AddModelError(nameof(request.Pages), $"Page '{pageId}' is listed more than once.");
            }
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (role.Id == User.FindFirst(AuthClaimTypes.Role)?.Value
            && !items.Any(i => enabledPages[i.Key] == PageCodes.RolePage
                && i.Value.IsOpen == "T" && i.Value.IsUpdate == "T"))
        {
            return Conflict(new MessageResponse(
                StatusCodes.Status409Conflict,
                "ถอดสิทธิ์หน้ากำหนดสิทธิ์ (RolePage) ออกจากบทบาทของตัวเองไม่ได้"));
        }

        var enabledPageIds = enabledPages.Keys.ToList();
        var rows = await _db.TblRolePages
            .Where(rp => rp.RoleId == role.Id && enabledPageIds.Contains(rp.PageId))
            .OrderBy(rp => rp.Created)
            .ThenBy(rp => rp.Id)
            .ToListAsync(cancellationToken);

        var now = NowToSecond();
        foreach (var row in rows)
        {
            // Taking the item out leaves the pages that need a new row, and removes a second row of one page.
            if (!items.Remove(row.PageId, out var item))
            {
                _db.TblRolePages.Remove(row);
                continue;
            }

            SetRights(row, item);
            if (_db.Entry(row).State == EntityState.Modified)
            {
                row.Updated = now;
                row.UpdatedBy = actingEmployeeId;
            }
        }

        foreach (var (pageId, item) in items)
        {
            var row = new TblRolePage
            {
                RoleId = role.Id,
                PageId = pageId,
                Created = now,
                CreatedBy = actingEmployeeId,
                Updated = now,
                UpdatedBy = actingEmployeeId,
            };
            SetRights(row, item);
            _db.TblRolePages.Add(row);
        }

        var changes = await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        _permissions.Evict(role.Id);

        _logger.LogInformation(
            "Page rights of role {RoleId} ({RoleName}) saved by {ActingEmployeeId}: {Changes} rows changed.",
            role.Id,
            role.NameEn,
            actingEmployeeId,
            changes);

        return Ok(await LoadRolePagesAsync(role, cancellationToken));
    }

    private static void SetRights(TblRolePage row, UpdateRolePageItem item)
    {
        row.IsOpen = item.IsOpen!;
        row.IsInsert = item.IsInsert!;
        row.IsUpdate = item.IsUpdate!;
        row.IsDelete = item.IsDelete!;
        row.IsSearch = item.IsSearch!;
        row.IsDownload = item.IsDownload!;
        row.IsPrint = item.IsPrint!;
        row.IsAdmin = item.IsAdmin!;
        row.IsEnable = "T";
    }

    private async Task<RolePageResponse> LoadRolePagesAsync(TblRole role, CancellationToken cancellationToken)
    {
        var pages = await _db.TblPages.AsNoTracking()
            .Where(p => p.IsEnable == "T")
            .OrderBy(p => p.PageAdmin)
            .ThenBy(p => p.PageFileName)
            .ToListAsync(cancellationToken);
        var rows = (await _db.TblRolePages.AsNoTracking()
                .Where(rp => rp.RoleId == role.Id && rp.IsEnable == "T")
                .OrderBy(rp => rp.Created)
                .ThenBy(rp => rp.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(rp => rp.PageId);

        return new RolePageResponse
        {
            RoleId = role.Id,
            RoleNameTh = role.NameTh,
            RoleNameEn = role.NameEn,
            Pages = pages.Select(p =>
            {
                // The oldest row counts when there are two, as in PagePermissionService.
                var row = rows[p.Id].FirstOrDefault();
                return new RolePageItemResponse
                {
                    PageId = p.Id,
                    Code = p.PageFileName,
                    NameTh = p.PageNameTh,
                    NameEn = p.PageNameEn,
                    PageAdmin = p.PageAdmin,
                    HasRow = row is not null,
                    IsOpen = row?.IsOpen ?? "F",
                    IsInsert = row?.IsInsert ?? "F",
                    IsUpdate = row?.IsUpdate ?? "F",
                    IsDelete = row?.IsDelete ?? "F",
                    IsSearch = row?.IsSearch ?? "F",
                    IsDownload = row?.IsDownload ?? "F",
                    IsPrint = row?.IsPrint ?? "F",
                    IsAdmin = row?.IsAdmin ?? "F",
                };
            }).ToList(),
        };
    }

    // ----- Secret: read-only views of what was saved in TblService / TblContact / TblActivity -----

    /// <summary>
    /// คืน <c>TblService</c> ตามที่บันทึกจริง (รวมที่ปิดใช้งาน) แบ่งหน้า ใหม่สุดก่อน สำหรับตรวจข้อมูลแทนการเปิด SSMS
    /// ทุกคอลัมน์ค่าดิบ และมีชื่อของ id แต่ละตัวคู่กัน ชื่อเป็น null ทั้งที่ id มีค่า = id นั้นไม่มีในตาราง lookup
    /// </summary>
    [HttpGet("Secret/Services")]
    [RequirePage(PageCodes.Secret)]
    [EndpointSummary("ตรวจข้อมูล: เรื่อง (TblService) ตามที่บันทึกจริง แบ่งหน้า")]
    [EndpointDescription("""
        สำหรับตรวจข้อมูลแทนการเปิด SSMS (อ่านอย่างเดียว) คืนเรื่องรวมที่ปิดใช้งาน ใหม่สุดก่อน
        ทุกคอลัมน์เป็นค่าดิบ และมีชื่อของ id แต่ละตัวคู่กัน ชื่อเป็น null ทั้งที่ id มีค่า = id นั้นไม่มีในตาราง lookup

        **Query** `code` ส่วนหนึ่งของเลขเรื่อง · `createdBy` id ผู้สร้าง · `from` / `to` ช่วงวันที่สร้าง (เวลาไทย รวมปลาย)
        · `isEnable` `T` / `F` · `pageNumber`, `pageSize` (1–100, ค่าเริ่มต้น 20)

        **ผลลัพธ์** 200 `{ status, message, data, meta.pagination }` · **Error** 400 ค่าตัวกรองไม่ถูกต้อง หรือ `from` หลัง `to`

        เอกสารเต็ม: `docs/Secret.md`
        """)]
    [ProducesResponseType(typeof(PagedEnvelope<SecretServiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSecretServices(
        [FromQuery] SecretServiceListRequest request,
        CancellationToken cancellationToken)
    {
        ValidatePaging(request.PageNumber, request.PageSize);
        ValidateRange(request.From, request.To);
        if (!TryParseIsEnable(request.IsEnable, out var enable) || !ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var services = _db.TblServices.AsNoTracking();
        if (enable is not null)
        {
            services = services.Where(s => s.IsEnable == enable);
        }

        if (EmptyToNull(request.Code) is { } code)
        {
            services = services.Where(s => s.Code!.Contains(code));
        }

        if (EmptyToNull(request.CreatedBy) is { } createdBy)
        {
            createdBy = createdBy.ToUpperInvariant();
            services = services.Where(s => s.CreatedBy == createdBy);
        }

        if (request.From is { } from)
        {
            services = services.Where(s => s.Created >= from);
        }

        if (request.To is { } to)
        {
            services = services.Where(s => s.Created <= to);
        }

        var total = await services.CountAsync(cancellationToken);
        var skip = (long)(request.PageNumber - 1) * request.PageSize;
        List<SecretServiceResponse> data = [];
        if (skip < total)
        {
            // Id is the key, so the order is total and a row cannot move between pages.
            data = await ProjectSecretServices(services.OrderByDescending(s => s.Created).ThenBy(s => s.Id))
                .Skip((int)skip)
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);
        }

        return Ok(SecretPage(data, total, request.PageNumber, request.PageSize));
    }

    /// <summary>
    /// คืน <c>TblContact</c> (สายที่รับ หนึ่งแถวต่อสาย) ตามที่บันทึกจริง แบ่งหน้า <c>ContactStart</c> ใหม่สุดก่อน
    /// พร้อมชื่อประเภท ช่องทาง ภูมิภาค และผู้รับสาย
    /// </summary>
    [HttpGet("Secret/Contacts")]
    [RequirePage(PageCodes.Secret)]
    [EndpointSummary("ตรวจข้อมูล: การรับสาย (TblContact) ตามที่บันทึกจริง แบ่งหน้า")]
    [EndpointDescription("""
        สำหรับตรวจข้อมูลแทนการเปิด SSMS (อ่านอย่างเดียว) คืนสายที่รับ (หนึ่งแถวต่อสาย) ใหม่สุดก่อนตาม `contactStart`
        ทุกคอลัมน์เป็นค่าดิบ พร้อมชื่อประเภท ช่องทาง ภูมิภาค และผู้รับสาย

        **Query** `id` · `createdBy` id ผู้รับสาย · `from` / `to` ช่วงเวลาเริ่มสาย (เวลาไทย รวมปลาย)
        · `isService` `T` / `F` · `pageNumber`, `pageSize` (1–100, ค่าเริ่มต้น 20)

        **ผลลัพธ์** 200 `{ status, message, data, meta.pagination }` · **Error** 400 ค่าตัวกรองไม่ถูกต้อง หรือ `from` หลัง `to`

        เอกสารเต็ม: `docs/Secret.md`
        """)]
    [ProducesResponseType(typeof(PagedEnvelope<SecretContactResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSecretContacts(
        [FromQuery] SecretContactListRequest request,
        CancellationToken cancellationToken)
    {
        ValidatePaging(request.PageNumber, request.PageSize);
        ValidateRange(request.From, request.To);
        var isService = EmptyToNull(request.IsService)?.ToUpperInvariant();
        if (isService is not (null or "T" or "F"))
        {
            ModelState.AddModelError(nameof(request.IsService), "isService must be 'T' or 'F'.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var contacts = _db.TblContacts.AsNoTracking();
        if (EmptyToNull(request.Id) is { } id)
        {
            contacts = contacts.Where(c => c.Id == id);
        }

        if (EmptyToNull(request.CreatedBy) is { } createdBy)
        {
            createdBy = createdBy.ToUpperInvariant();
            contacts = contacts.Where(c => c.CreatedBy == createdBy);
        }

        if (isService is not null)
        {
            contacts = contacts.Where(c => c.IsService == isService);
        }

        if (request.From is { } from)
        {
            contacts = contacts.Where(c => c.ContactStart >= from);
        }

        if (request.To is { } to)
        {
            contacts = contacts.Where(c => c.ContactStart <= to);
        }

        var total = await contacts.CountAsync(cancellationToken);
        var skip = (long)(request.PageNumber - 1) * request.PageSize;
        List<SecretContactResponse> data = [];
        if (skip < total)
        {
            data = await ProjectSecretContacts(contacts.OrderByDescending(c => c.ContactStart).ThenBy(c => c.Id))
                .Skip((int)skip)
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);
        }

        return Ok(SecretPage(data, total, request.PageNumber, request.PageSize));
    }

    /// <summary>
    /// คืนเรื่องเดียวตาม <c>id</c> หรือเลขเรื่อง <c>code</c> (ส่งอย่างใดอย่างหนึ่ง) รวมที่ปิดใช้งาน พร้อม
    /// <c>TblActivity</c> ทุก Line (รวมที่ลบแล้ว) และ <c>TblContact</c> ทุกแถวที่เรื่องหรือ activity ชี้ไป
    /// </summary>
    [HttpGet("Secret/Service")]
    [RequirePage(PageCodes.Secret)]
    [EndpointSummary("ตรวจข้อมูล: เรื่องเดียวแบบเต็ม พร้อมงานทุก Line และสายที่เกี่ยวข้อง")]
    [EndpointDescription("""
        สำหรับตรวจข้อมูลแทนการเปิด SSMS (อ่านอย่างเดียว) คืนเรื่องเดียวรวมที่ปิดใช้งาน พร้อมงาน (`TblActivity`)
        ทุก Line รวมที่ลบแล้ว และการรับสาย (`TblContact`) ทุกแถวที่เรื่องหรืองานชี้ไป ทุกคอลัมน์เป็นค่าดิบ

        **Query** ส่งอย่างใดอย่างหนึ่ง: `id` (`TblService.Id`) หรือ `code` (เลขเรื่อง)

        **ผลลัพธ์** 200 รายละเอียดเรื่อง · **Error** 400 ไม่ได้ส่ง หรือส่งทั้งสองตัว · 404 ไม่พบเรื่อง

        เอกสารเต็ม: `docs/Secret.md`
        """)]
    [ProducesResponseType(typeof(SecretServiceDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSecretService(
        [FromQuery] string? id,
        [FromQuery] string? code,
        CancellationToken cancellationToken)
    {
        // Ids are stored in upper case and the DB collation is case-sensitive.
        var serviceId = EmptyToNull(id)?.ToUpperInvariant();
        var serviceCode = EmptyToNull(code);
        if ((serviceId is null) == (serviceCode is null))
        {
            ModelState.AddModelError(nameof(id), "Send either id or code.");
            return ValidationProblem(ModelState);
        }

        var services = _db.TblServices.AsNoTracking();
        services = serviceId is not null
            ? services.Where(s => s.Id == serviceId)
            : services.Where(s => s.Code == serviceCode);

        // Code is not unique in the schema: should it repeat, the latest service is shown.
        var service = await ProjectSecretServices(services.OrderByDescending(s => s.Created).ThenBy(s => s.Id))
            .FirstOrDefaultAsync(cancellationToken);
        if (service is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลเรื่อง"));
        }

        var activities = await (
            from a in _db.TblActivities.AsNoTracking()
            where a.ServiceId == service.Id
            orderby a.Line, a.Created
            select new SecretActivityResponse
            {
                Id = a.Id,
                ServiceId = a.ServiceId,
                Line = a.Line,
                Code = a.Code,
                ContactId = a.ContactId,
                ContactDetail = _db.TblContacts
                    .Where(c => c.Id == a.ContactId).Select(c => c.ContactDetail).FirstOrDefault(),
                CategoryId = a.CategoryId,
                CategoryName = _db.TblCategories
                    .Where(c => c.Id == a.CategoryId).Select(c => c.NameTh).FirstOrDefault(),
                StatusId = a.StatusId,
                StatusName = _db.TblStatuses
                    .Where(s => s.Id == a.StatusId).Select(s => s.NameTh).FirstOrDefault(),
                StatusIsType = _db.TblStatuses
                    .Where(s => s.Id == a.StatusId).Select(s => s.IsType).FirstOrDefault(),
                DateOpened = a.DateOpened,
                DateClosed = a.DateClosed,
                Summary = a.Summary,
                Detail = a.Detail,
                FileName = a.FileName,
                HasAttachment = a.Attachment != null,
                OwnerId = a.OwnerId,
                OwnerName = _db.TblEmployees.Where(e => e.Id == a.OwnerId)
                    .Select(e => (e.SalutationTh ?? "") + (e.FirstnameTh ?? "") + " " + (e.LastnameTh ?? ""))
                    .FirstOrDefault(),
                GroupId = a.GroupId,
                GroupName = _db.TblUserGroups.Where(g => g.GroupId.ToString() == a.GroupId)
                    .Select(g => g.GroupName).FirstOrDefault(),
                IsReceived = a.IsReceived,
                IsEnable = a.IsEnable,
                CreatedBy = a.CreatedBy,
                CreatedByName = _db.TblEmployees.Where(e => e.Id == a.CreatedBy)
                    .Select(e => (e.SalutationTh ?? "") + (e.FirstnameTh ?? "") + " " + (e.LastnameTh ?? ""))
                    .FirstOrDefault(),
                Created = a.Created,
                UpdatedBy = a.UpdatedBy,
                UpdatedByName = _db.TblEmployees.Where(e => e.Id == a.UpdatedBy)
                    .Select(e => (e.SalutationTh ?? "") + (e.FirstnameTh ?? "") + " " + (e.LastnameTh ?? ""))
                    .FirstOrDefault(),
                Updated = a.Updated,
            }).ToListAsync(cancellationToken);

        // The call is on TblActivity.ContactId and on TblService.ContactId (a uniqueidentifier written by
        // AddNewService/UpdateService); TblContact.ID is text, so try both spellings of the Guid.
        var contactIds = activities
            .Select(a => a.ContactId)
            .OfType<string>()
            .Where(c => c.Length > 0)
            .ToHashSet(StringComparer.Ordinal);
        if (service.ContactId is { } serviceContactId)
        {
            contactIds.Add(serviceContactId.ToString("N").ToUpperInvariant());
            contactIds.Add(serviceContactId.ToString("D").ToUpperInvariant());
        }

        List<SecretContactResponse> contacts = [];
        if (contactIds.Count > 0)
        {
            contacts = await ProjectSecretContacts(_db.TblContacts.AsNoTracking()
                    .Where(c => contactIds.Contains(c.Id!))
                    .OrderByDescending(c => c.ContactStart)
                    .ThenBy(c => c.Id))
                .ToListAsync(cancellationToken);
        }

        return Ok(new SecretServiceDetailResponse
        {
            Service = service,
            Contacts = contacts,
            Activities = activities,
        });
    }

    /// <summary>
    /// Every TblService column and the name behind each id, in one query. None of these columns has an FK, hence
    /// the subqueries; TblAccount.Id has legacy duplicates, so FirstOrDefault() picks one of them.
    /// </summary>
    private IQueryable<SecretServiceResponse> ProjectSecretServices(IQueryable<TblService> services) =>
        from s in services
        select new SecretServiceResponse
        {
            Id = s.Id,
            Code = s.Code,
            CategoryId = s.CategoryId,
            CategoryName = _db.TblCategories.Where(c => c.Id == s.CategoryId).Select(c => c.NameTh).FirstOrDefault(),
            ServiceTitleId = s.ServiceTitleId,
            ServiceTitleText = _db.TblServiceTitles
                .Where(t => t.Id.ToString() == s.ServiceTitleId).Select(t => t.ServiceTitleText).FirstOrDefault(),
            StatusId = s.StatusId,
            StatusName = _db.TblStatuses.Where(t => t.Id == s.StatusId).Select(t => t.NameTh).FirstOrDefault(),
            StatusIsType = _db.TblStatuses.Where(t => t.Id == s.StatusId).Select(t => t.IsType).FirstOrDefault(),
            OwnerId = s.OwnerId,
            OwnerName = _db.TblEmployees.Where(e => e.Id == s.OwnerId)
                .Select(e => (e.SalutationTh ?? "") + (e.FirstnameTh ?? "") + " " + (e.LastnameTh ?? ""))
                .FirstOrDefault(),
            ChannelIncomingId = s.ChannelIncomingId,
            ChannelIncomingName = _db.TblChannels
                .Where(c => c.Id == s.ChannelIncomingId).Select(c => c.NameTh).FirstOrDefault(),
            ChannelOutgoingId = s.ChannelOutgoingId,
            ChannelOutgoingName = _db.TblChannels
                .Where(c => c.Id == s.ChannelOutgoingId).Select(c => c.NameTh).FirstOrDefault(),
            CallBack = s.CallBack,
            AccountId = s.AccountId,
            AccountName = _db.TblAccounts.Where(a => a.Id == s.AccountId)
                .Select(a => (a.SalutationTh ?? "") + (a.FirstnameTh ?? "") + " " + (a.LastnameTh ?? ""))
                .FirstOrDefault(),
            Summary = s.Summary,
            Detail = s.Detail,
            ServiceArea = s.ServiceArea,
            OrganizationId = s.OrganizationId,
            OrganizationName = _db.TblOrganizations
                .Where(o => o.Id == s.OrganizationId).Select(o => o.NameTh).FirstOrDefault(),
            ServiceReference = s.ServiceReference,
            ServiceReferenceName = _db.TblReferences
                .Where(r => r.Id == s.ServiceReference).Select(r => r.NameTh).FirstOrDefault(),
            ServiceReferenceLink = s.ServiceReferenceLink,
            AreaId = s.AreaId,
            AreaName = _db.TblAreas.Where(a => a.Id == s.AreaId).Select(a => a.NameTh).FirstOrDefault(),
            Remark = s.Remark,
            LevelSeverityId = s.LevelSeverityId,
            LevelSeverityName = _db.TblLevels
                .Where(l => l.Id == s.LevelSeverityId).Select(l => l.NameTh).FirstOrDefault(),
            LevelPriorityId = s.LevelPriorityId,
            LevelPriorityName = _db.TblLevels
                .Where(l => l.Id == s.LevelPriorityId).Select(l => l.NameTh).FirstOrDefault(),
            LevelSecretId = s.LevelSecretId,
            LevelSecretName = _db.TblLevels
                .Where(l => l.Id == s.LevelSecretId).Select(l => l.NameTh).FirstOrDefault(),
            ContactId = s.ContactId,
            IsEnable = s.IsEnable,
            DateOpened = s.DateOpened,
            DateClosed = s.DateClosed,
            OnScene = s.OnScene,
            CreatedBy = s.CreatedBy,
            CreatedByName = _db.TblEmployees.Where(e => e.Id == s.CreatedBy)
                .Select(e => (e.SalutationTh ?? "") + (e.FirstnameTh ?? "") + " " + (e.LastnameTh ?? ""))
                .FirstOrDefault(),
            Created = s.Created,
            UpdatedBy = s.UpdatedBy,
            UpdatedByName = _db.TblEmployees.Where(e => e.Id == s.UpdatedBy)
                .Select(e => (e.SalutationTh ?? "") + (e.FirstnameTh ?? "") + " " + (e.LastnameTh ?? ""))
                .FirstOrDefault(),
            Updated = s.Updated,
        };

    /// <summary>Every TblContact column and the name behind each id, in one query.</summary>
    private IQueryable<SecretContactResponse> ProjectSecretContacts(IQueryable<TblContact> contacts) =>
        from c in contacts
        select new SecretContactResponse
        {
            Id = c.Id,
            ContactDetail = c.ContactDetail,
            CategoryId = c.CategoryId,
            CategoryName = _db.TblCategories.Where(t => t.Id == c.CategoryId).Select(t => t.NameTh).FirstOrDefault(),
            ChannelId = c.ChannelId,
            ChannelName = _db.TblChannels.Where(t => t.Id == c.ChannelId).Select(t => t.NameTh).FirstOrDefault(),
            RegionId = c.RegionId,
            RegionName = _db.TblRegions.Where(r => r.Id == c.RegionId).Select(r => r.RegionName).FirstOrDefault(),
            MenuIvr = c.MenuIvr,
            IsService = c.IsService,
            ContactStart = c.ContactStart,
            ContactEnd = c.ContactEnd,
            CreatedBy = c.CreatedBy,
            CreatedByName = _db.TblEmployees.Where(e => e.Id == c.CreatedBy)
                .Select(e => (e.SalutationTh ?? "") + (e.FirstnameTh ?? "") + " " + (e.LastnameTh ?? ""))
                .FirstOrDefault(),
        };

    private void ValidatePaging(int pageNumber, int pageSize)
    {
        if (pageNumber < 1)
        {
            ModelState.AddModelError("PageNumber", "PageNumber must be 1 or greater.");
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            ModelState.AddModelError("PageSize", $"PageSize must be between 1 and {MaxPageSize}.");
        }
    }

    private void ValidateRange(DateTime? from, DateTime? to)
    {
        if (from > to)
        {
            ModelState.AddModelError("From", "From must not be after To.");
        }
    }

    private static PagedEnvelope<T> SecretPage<T>(List<T> data, int total, int pageNumber, int pageSize) => new()
    {
        Message = total == 0 ? "ไม่พบข้อมูล" : $"พบข้อมูล {total} รายการ",
        Data = data,
        Meta = new PagedMeta
        {
            Pagination = new PaginationMeta
            {
                CurrentPage = pageNumber,
                PerPage = pageSize,
                Total = total,
                TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            },
        },
    };

    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // Created/Updated of TblGender and TblChannel are text that the legacy application parses month first.
    // TblOrganization's became datetime2(0) on 2026-12-10: see NowToSecond.
    private static string LegacyNow() =>
        DateTime.Now.ToString(UserManagementController.LegacyDateFormat, CultureInfo.InvariantCulture);

    /// <summary>
    /// Thai local time cut to whole seconds, for <c>datetime2(0)</c> columns (<c>TblOrganization.Created</c>/<c>Updated</c>),
    /// which would otherwise round half a second up.
    /// </summary>
    private static DateTime NowToSecond()
    {
        var now = DateTime.Now;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
    }

    private static string NameEnOrTh(string? nameEn, string nameTh) =>
        (string.IsNullOrWhiteSpace(nameEn) ? nameTh : nameEn).Trim();

    /// <summary>ให้คำขอที่เขียนตารางเดียวกันทำทีละคำขอ จนกว่า transaction จะจบ</summary>
    private Task LockAsync(string resource, CancellationToken cancellationToken) =>
        _db.Database.ExecuteSqlInterpolatedAsync(
            $"EXEC sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction'",
            cancellationToken);

    /// <summary>Reads the <c>isEnable</c> filter of the list actions: null when not sent, otherwise T or F.</summary>
    private bool TryParseIsEnable(string? isEnable, out string? enable)
    {
        enable = string.IsNullOrWhiteSpace(isEnable) ? null : isEnable.Trim().ToUpperInvariant();
        if (enable is null or "T" or "F")
        {
            return true;
        }

        ModelState.AddModelError(nameof(isEnable), "isEnable must be 'T' or 'F'.");
        return false;
    }

    private UnauthorizedObjectResult NoEmployee() => Unauthorized(new MessageResponse(
        StatusCodes.Status401Unauthorized,
        "Token has no sub claim; cannot attribute the change."));
}

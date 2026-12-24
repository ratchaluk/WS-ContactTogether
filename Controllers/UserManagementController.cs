using System.Diagnostics.CodeAnalysis;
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

[ApiController]
[Route("[controller]")]
[Authorize]
public class UserManagementController : ControllerBase
{
    /// <summary>
    /// <c>TblEmployee</c>'s date columns are <c>nvarchar</c>, and existing rows use this format, so
    /// new rows have to match it or the legacy application cannot parse them.
    /// </summary>
    internal const string LegacyDateFormat = "MM/dd/yyyy HH:mm";

    /// <summary>Largest <see cref="EmployeeListRequest.PageSize"/>.</summary>
    private const int MaxPageSize = 100;

    /// <summary>
    /// Compares character by character. The columns' own <c>Thai_100_CS_AI</c> treats a Thai consonant and some
    /// of the marks around it as one unit, so <c>LIKE '%เ%'</c> does not match เจษฎา and a search box filtering
    /// as the user types would miss names.
    /// </summary>
    private const string BinaryCollation = "Thai_100_BIN2";

    private const string RoleTooHighMessage = "ตั้งบทบาทนี้ไม่ได้ เพราะชั้นความลับสูงกว่าบทบาทของคุณ";

    private readonly ApplicationDbContext _db;
    private readonly IPasswordVerifier _passwordVerifier;
    private readonly IPagePermissionService _permissions;
    private readonly ISessionService _sessions;
    private readonly ILogger<UserManagementController> _logger;

    public UserManagementController(
        ApplicationDbContext db,
        IPasswordVerifier passwordVerifier,
        IPagePermissionService permissions,
        ISessionService sessions,
        ILogger<UserManagementController> logger)
    {
        _db = db;
        _passwordVerifier = passwordVerifier;
        _permissions = permissions;
        _sessions = sessions;
        _logger = logger;
    }

    /// <summary>
    /// The caller's role and the pages it can open, for the frontend to build its menus from. The role comes from
    /// the token, so it is the one the employee had at login.
    /// </summary>
    [HttpGet("GetMyPermission")]
    [EndpointSummary("สิทธิ์ของผู้ที่ login: บทบาท และหน้าที่เปิดได้")]
    [EndpointDescription("""
        คืนบทบาทของผู้เรียก (จาก token) และทุกหน้าที่บทบาทนั้นเปิดได้ ทั้งแท็บและเมนูย่อย เรียกหลัง login และตอนเปิดแอป
        เพื่อสร้างเมนู

        **ผลลัพธ์** 200 `pages[]` จับคู่เมนูด้วย `code` (เช่น `Calls`, `Report`, `Gender`, `CancelCase`) ไม่ใช่ชื่อ
        flag แต่ละตัวเป็น `T`/`F` · `pages` ว่าง = บทบาทยังไม่มีสิทธิ์หน้าใด ให้แสดงหน้าแจ้งว่าไม่มีสิทธิ์ใช้งาน

        ส่งสิทธิ์จริงเสมอ แม้ `Permissions:Enforce` ยังปิดอยู่ · เอกสารเต็ม: `docs/Permission.md`
        """)]
    [ProducesResponseType(typeof(MyPermissionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMyPermission(CancellationToken cancellationToken) =>
        Ok(await _permissions.GetAsync(User.FindFirst(AuthClaimTypes.Role)?.Value, cancellationToken));

    /// <summary>Creates a <c>TblEmployee</c> row and returns it without the password.</summary>
    [HttpPost("AddEmployee")]
    [RequirePage(PageCodes.Employee, PageRight.Insert)]
    [EndpointSummary("เพิ่มพนักงานใหม่ (ผู้ใช้ระบบ)")]
    [EndpointDescription("""
        สร้างพนักงานใน `TblEmployee` และใส่เข้ากลุ่มตาม `groupIds`

        **Body (บังคับ)** `userName` (ห้ามซ้ำ), `password`, `genderId` (`ListOfValues/GetGender`), `firstnameTh`,
        `roleId` (`ListOfValues/GetRole?assignable=true`) ชั้นความลับของบทบาทต้องไม่สูงกว่าบทบาทของผู้เรียก

        **Body (ไม่บังคับ)** คำนำหน้า/ชื่อ/นามสกุลไทยและอังกฤษ, `birthdate`, `contactDetail`, `position`,
        `dateHire`, `dateExpire` (เลยเวลานี้แล้ว login ไม่ได้), `organizationId`, `defaultLanguage` (ค่าเริ่มต้น `T`),
        `defaultRowPerPage` 1–1000 (ค่าเริ่มต้น 100), `isEnable` (ค่าเริ่มต้น `T`),
        `groupIds` กลุ่มที่เปิดใช้งาน จาก `ListOfValues/GetEmployeeGroup`

        รหัสผ่านถูกเข้ารหัสแบบเดียวกับระบบเดิม (ระบบเดิมยัง login ด้วยรหัสนี้ได้) `createdBy` มาจาก token

        **ผลลัพธ์** 201 พนักงานที่สร้าง ไม่มีรหัสผ่าน

        **Error** 400 ข้อมูลไม่ถูกต้อง หรือ id ของเพศ/บทบาท/หน่วยงาน/กลุ่มไม่มีอยู่จริง ·
        403 บทบาทที่ตั้งให้มีชั้นความลับสูงกว่าของผู้เรียก · 409 `userName` ซ้ำ
        """)]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddEmployee(
        [FromBody] CreateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        // CreatedBy/UpdatedBy are the acting employee, taken from the token rather than the body.
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the new employee."));
        }

        // The DB collation is Thai_100_CS_AI, so this comparison is case-sensitive in SQL. There is
        // no unique index on UserName, so this is an application-level check only.
        var userNameTaken = await _db.TblEmployees
            .AsNoTracking()
            .AnyAsync(e => e.UserName == request.UserName, cancellationToken);

        if (userNameTaken)
        {
            return Conflict(new MessageResponse(
                StatusCodes.Status409Conflict,
                $"User name '{request.UserName}' is already in use."));
        }

        await ValidateLookupsAsync(
            request.GenderId, request.RoleId, request.OrganizationId, current: null, cancellationToken);
        var groupIds = ParseGroupIds(request.GroupIds) ?? [];
        await ValidateAddedGroupsAsync(groupIds, cancellationToken);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (!await CanAssignRoleAsync(request.RoleId, cancellationToken))
        {
            return Forbidden(RoleTooHighMessage);
        }

        var now = FormatDate(DateTime.Now);
        var employee = new TblEmployee
        {
            // Id is left null: Add() assigns a UUID (see ApplicationDbContext.Keys.cs).
            UserName = request.UserName,
            UserPassword = _passwordVerifier.Hash(request.Password),
            GenderId = request.GenderId,
            SalutationTh = request.SalutationTh,
            FirstnameTh = request.FirstnameTh,
            LastnameTh = request.LastnameTh,
            SalutationEn = request.SalutationEn,
            FirstnameEn = request.FirstnameEn ?? string.Empty,
            LastnameEn = request.LastnameEn,
            Birthdate = FormatDate(request.Birthdate),
            ContactDetail = request.ContactDetail,
            Position = request.Position,
            DateHire = FormatDate(request.DateHire) ?? now,
            DateExpire = FormatDate(request.DateExpire),
            RoleId = request.RoleId,
            OrganizationId = request.OrganizationId,
            DefaultLanguage = request.DefaultLanguage,
            DefaultRowPerPage = request.DefaultRowPerPage.ToString(CultureInfo.InvariantCulture),
            IsEnable = request.IsEnable,
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        _db.TblEmployees.Add(employee);
        await _db.SaveChangesAsync(cancellationToken);
        await ChangeGroupsAsync(employee.Id!, groupIds, [], actingEmployeeId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Employee {EmployeeId} ({UserName}) created by {ActingEmployeeId}.",
            employee.Id,
            employee.UserName,
            actingEmployeeId);

        return StatusCode(
            StatusCodes.Status201Created,
            await ToResponseAsync(employee, StatusCodes.Status201Created, cancellationToken));
    }

    /// <summary>
    /// Returns every column of the calling employee's <c>TblEmployee</c> row except the password.
    /// The employee is identified by the token's <c>sub</c> claim.
    /// </summary>
    [HttpGet("GetEmployeeProfile")]
    [EndpointSummary("ดูโปรไฟล์ของพนักงานที่ login อยู่")]
    [EndpointDescription("""
        คืนข้อมูลพนักงานของผู้เรียก (จาก token) ทุกคอลัมน์ ยกเว้นรหัสผ่าน

        **ผลลัพธ์** 200 ข้อมูลพนักงาน · **Error** 401 ไม่มี token · 404 ไม่พบพนักงานของ token นี้

        เอกสารเต็ม: `docs/GetEmployeeProfile.md`
        """)]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetEmployeeProfile(CancellationToken cancellationToken)
    {
        var id = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(id))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot identify the employee."));
        }

        var employee = await _db.TblEmployees
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (employee is null)
        {
            return NotFound(new MessageResponse(
                StatusCodes.Status404NotFound,
                $"No employee with Id '{id}'."));
        }

        return Ok(await ToResponseAsync(employee, StatusCodes.Status200OK, cancellationToken));
    }

    /// <summary>
    /// Lists employees for the admin table, newest first, one page at a time. Both enabled and disabled
    /// employees unless <c>IsEnable</c> says otherwise. See <see cref="EmployeeListRequest"/> for the filters.
    /// </summary>
    [HttpGet("GetAllEmployee")]
    [RequirePage(PageCodes.Employee)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status403Forbidden)]
    [EndpointSummary("รายการพนักงานสำหรับตารางหน้าจัดการผู้ใช้ (ค้นหา + แบ่งหน้า)")]
    [EndpointDescription("""
        คืนพนักงานทั้งที่เปิดและปิดใช้งาน เพิ่มล่าสุดก่อน แบ่งหน้า ไม่ส่งตัวกรอง = ทุกคน ส่งหลายตัว = ต้องตรงทุกตัว
        ตัวกรองข้อความค้นแบบบางส่วน ไม่สนตัวพิมพ์เล็กใหญ่

        **Query**
        - `search` ส่วนหนึ่งของชื่อผู้ใช้ หรือชื่อเต็มภาษาไทย (ไม่สนช่องว่างในชื่อ)
        - `userName`, `firstname`, `lastname` (ชื่อ/นามสกุลไทยหรืออังกฤษ)
        - `isEnable` `T` / `F` / ไม่ส่ง = ทั้งคู่ · `groupId` สมาชิกของกลุ่มนี้โดยตรง (ไม่รวมกลุ่มย่อย)
        - `pageNumber` เริ่มที่ 1, `pageSize` 1–100 (ค่าเริ่มต้น 20)

        **ผลลัพธ์** 200 `{ status, message, data, meta.pagination }` แต่ละแถวมีชื่อผู้ใช้ ชื่อ ตำแหน่ง บทบาท สถานะ และกลุ่ม

        **Error** 400 ค่าตัวกรองหรือค่าหน้าไม่ถูกต้อง

        เอกสารเต็ม: `docs/GetAllEmployee.md`
        """)]
    [ProducesResponseType(typeof(PagedEnvelope<EmployeeListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAllEmployee(
        [FromQuery] EmployeeListRequest request,
        CancellationToken cancellationToken)
    {
        // Accept any case: the DB compares case-sensitively and stores T/F in upper case.
        var isEnable = string.IsNullOrWhiteSpace(request.IsEnable) ? null : request.IsEnable.Trim().ToUpperInvariant();
        if (isEnable is not (null or "T" or "F"))
        {
            ModelState.AddModelError(nameof(request.IsEnable), "IsEnable must be 'T' or 'F'.");
        }

        if (request.PageNumber < 1)
        {
            ModelState.AddModelError(nameof(request.PageNumber), "PageNumber must be 1 or greater.");
        }

        if (request.PageSize is < 1 or > MaxPageSize)
        {
            ModelState.AddModelError(nameof(request.PageSize), $"PageSize must be between 1 and {MaxPageSize}.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var employees = _db.TblEmployees.AsNoTracking();

        if (isEnable is not null)
        {
            employees = employees.Where(e => e.IsEnable == isEnable);
        }

        // Lower-cased on both sides, because BinaryCollation is case-sensitive.
        if (!string.IsNullOrWhiteSpace(request.UserName))
        {
            var userName = request.UserName.Trim().ToLowerInvariant();
            employees = employees.Where(e =>
                EF.Functions.Collate(e.UserName!.ToLower(), BinaryCollation).Contains(userName));
        }

        if (!string.IsNullOrWhiteSpace(request.Firstname))
        {
            var firstname = request.Firstname.Trim().ToLowerInvariant();
            employees = employees.Where(e =>
                EF.Functions.Collate(e.FirstnameTh!.ToLower(), BinaryCollation).Contains(firstname)
                || EF.Functions.Collate(e.FirstnameEn!.ToLower(), BinaryCollation).Contains(firstname));
        }

        if (!string.IsNullOrWhiteSpace(request.Lastname))
        {
            var lastname = request.Lastname.Trim().ToLowerInvariant();
            employees = employees.Where(e =>
                EF.Functions.Collate(e.LastnameTh!.ToLower(), BinaryCollation).Contains(lastname)
                || EF.Functions.Collate(e.LastnameEn!.ToLower(), BinaryCollation).Contains(lastname));
        }

        if (request.GroupId is { } filterGroupId)
        {
            var groupKey = filterGroupId.ToString(CultureInfo.InvariantCulture);
            employees = employees.Where(e =>
                _db.TblEmployeeGroups.Any(eg => eg.EmployeeId == e.Id && eg.GroupId == groupKey));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // The screen joins the salutation to the first name ("นายสมชาย ใจดี"), so names are compared
            // without spaces.
            var search = request.Search.Trim().ToLowerInvariant();
            var name = string.Concat(search.Where(c => !char.IsWhiteSpace(c)));

            employees = employees.Where(e =>
                EF.Functions.Collate(e.UserName!.ToLower(), BinaryCollation).Contains(search)
                || EF.Functions.Collate(
                        (e.SalutationTh + e.FirstnameTh + e.LastnameTh).Replace(" ", "").ToLower(),
                        BinaryCollation)
                    .Contains(name));
        }

        // Counted before the role join, which adds at most one row per employee (TblRole.Id is the key).
        var total = await employees.CountAsync(cancellationToken);

        // long, because a huge PageNumber would overflow int into a negative OFFSET (a SQL error).
        var skip = (long)(request.PageNumber - 1) * request.PageSize;
        List<EmployeeListItemResponse> data = [];
        if (skip < total)
        {
            data = await (
                from employee in employees
                join role in _db.TblRoles.AsNoTracking() on employee.RoleId equals role.Id into roles
                from role in roles.DefaultIfEmpty()
                // Created is legacy text; a row without one sorts last (NULL in a descending order). Many
                // rows share a Created, so Id makes the order total and a row cannot move between pages.
                orderby ApplicationDbContext.ParseLegacyDate(employee.Created) descending,
                    employee.FirstnameTh,
                    employee.LastnameTh,
                    employee.Id
                select new EmployeeListItemResponse
                {
                    Id = employee.Id,
                    UserName = employee.UserName,
                    SalutationTh = employee.SalutationTh,
                    FirstnameTh = employee.FirstnameTh,
                    LastnameTh = employee.LastnameTh,
                    Position = employee.Position,
                    RoleId = employee.RoleId,
                    RoleNameTh = role != null ? role.NameTh : null,
                    IsEnable = employee.IsEnable,
                })
                .Skip((int)skip)
                .Take(request.PageSize)
                .ToListAsync(cancellationToken);

            // One query for the whole page.
            var groups = await LoadGroupsAsync(data.Select(e => e.Id!).ToList(), cancellationToken);
            foreach (var row in data)
            {
                row.Groups = groups[row.Id!].ToList();
            }
        }

        return Ok(new PagedEnvelope<EmployeeListItemResponse>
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
    /// Returns one employee's <c>TblEmployee</c> row without the password, disabled employees included,
    /// so an admin can load it into the edit form.
    /// </summary>
    [HttpGet("GetEmployeeById")]
    [EndpointSummary("ดูพนักงานหนึ่งคนจาก id (สำหรับฟอร์มแก้ไข)")]
    [EndpointDescription("""
        คืนข้อมูลพนักงานหนึ่งคน ไม่มีรหัสผ่าน รวมพนักงานที่ปิดใช้งาน ใช้โหลดฟอร์มก่อนแก้ด้วย `UpdateEmployee`

        **Query** `id` (บังคับ) = `TblEmployee.Id`

        **สิทธิ์** ข้อมูลของตัวเองเรียกได้เสมอ ของคนอื่นต้องมีสิทธิ์หน้า `Employee`
        ไม่มีสิทธิ์ได้ 403 เมื่อเปิด `Permissions:Enforce`

        **ผลลัพธ์** 200 ข้อมูลพนักงาน · **Error** 400 ไม่ได้ส่ง `id` · 403 ไม่มีสิทธิ์ดูคนอื่น · 404 ไม่พบพนักงาน

        เอกสารเต็ม: `docs/GetEmployeeById.md`
        """)]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetEmployeeById([FromQuery] string? id, CancellationToken cancellationToken)
    {
        // Matched as given: ids are not case-folded anywhere else (login issues TblEmployee.Id as stored),
        // and the DB collation is case-sensitive.
        var employeeId = id?.Trim();
        if (string.IsNullOrEmpty(employeeId))
        {
            ModelState.AddModelError(nameof(id), "An id is required.");
            return ValidationProblem(ModelState);
        }

        var employee = await _db.TblEmployees
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken);

        // Before the 404, so that ids cannot be probed without the right.
        if (!IsSelf(employee)
            && !await _permissions.IsAllowedAsync(HttpContext, PageRight.Open, alwaysEnforce: false, PageCodes.Employee))
        {
            return Forbidden(PagePermissionService.ForbiddenMessage);
        }

        if (employee is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลพนักงาน"));
        }

        return Ok(await ToResponseAsync(employee, StatusCodes.Status200OK, cancellationToken));
    }

    /// <summary>
    /// Replaces the editable columns of one employee and returns the row without the password. The user
    /// name, password, picture and <c>Created</c>/<c>CreatedBy</c> are kept, and so are the groups unless
    /// <c>groupIds</c> is sent; <c>Updated</c>/<c>UpdatedBy</c> come from the clock and the token.
    /// Employees without the Employee page can edit only their own profile columns, and nobody can change their
    /// own role. These two rules and the secrecy level of the role hold even while rights are not enforced.
    /// </summary>
    [HttpPut("UpdateEmployee")]
    [EndpointSummary("แก้ไขข้อมูลพนักงาน (ไม่รวมชื่อผู้ใช้/รหัสผ่าน)")]
    [EndpointDescription("""
        แทนที่ข้อมูลที่แก้ได้ของพนักงานทั้งชุด แก้ชื่อผู้ใช้ รหัสผ่าน และรูปไม่ได้

        **Query** `id` (บังคับ) = `TblEmployee.Id`

        **Body** field เดียวกับ `AddEmployee` ยกเว้น `userName`/`password` field ที่ไม่ส่งจะถูกบันทึกเป็นค่าว่างหรือค่าเริ่มต้น
        จึงต้องส่งข้อมูลทั้งคน (เช่น ค่าจาก `GetEmployeeById` แล้วแก้)
        `groupIds` ไม่ส่ง (`null`) = กลุ่มเดิม · ส่ง `[]` = ออกจากทุกกลุ่ม · ส่งรายการ = แทนที่ทั้งหมด
        ปิดใช้งานบัญชีของตัวเองไม่ได้

        **สิทธิ์**
        - แก้คนอื่น: ต้องมีสิทธิ์หน้า `Employee` (`isUpdate`) ไม่มีสิทธิ์ได้ 403 เมื่อเปิด `Permissions:Enforce`
        - แก้ตัวเองโดยไม่มีสิทธิ์หน้านั้น: บันทึกเฉพาะเพศ คำนำหน้า ชื่อ วันเกิด ข้อมูลติดต่อ ตำแหน่ง ภาษา และจำนวนแถวต่อหน้า
          ส่วน `roleId`, `organizationId`, `dateHire`, `dateExpire`, `isEnable`, `groupIds` ที่ส่งมาไม่มีผล (คงค่าเดิม ไม่ error)
        - เปลี่ยน role ของตัวเองไม่ได้ และตั้ง role ที่ชั้นความลับสูงกว่าของตัวเองให้คนอื่นไม่ได้ (403 เสมอ)
        - เปลี่ยน role ของใคร คนนั้นถูกออกจากระบบทุกเครื่อง ต้อง login ใหม่

        **ผลลัพธ์** 200 ข้อมูลพนักงานหลังแก้ `updated`/`updatedBy` มาจากเวลาปัจจุบันและ token

        **Error** 400 ข้อมูลไม่ถูกต้อง id ไม่มีอยู่จริง หรือปิดบัญชีตัวเอง ·
        403 ไม่มีสิทธิ์ เปลี่ยน role ตัวเอง หรือตั้ง role ที่ชั้นความลับสูงกว่าตัวเอง (ไม่มีอะไรถูกบันทึก) · 404 ไม่พบพนักงาน

        เอกสารเต็ม: `docs/UpdateEmployee.md`
        """)]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateEmployee(
        [FromQuery] string? id,
        [FromBody] UpdateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the change."));
        }

        var employeeId = id?.Trim();
        if (string.IsNullOrEmpty(employeeId))
        {
            ModelState.AddModelError(nameof(id), "An id is required.");
            return ValidationProblem(ModelState);
        }

        // Tracked: TblEmployee.Id is unique in the data and declared as the key (ApplicationDbContext.Keys.cs).
        var employee = await _db.TblEmployees
            .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken);

        var isSelf = IsSelf(employee);
        if (!isSelf
            && !await _permissions.IsAllowedAsync(HttpContext, PageRight.Update, alwaysEnforce: false, PageCodes.Employee))
        {
            return Forbidden(PagePermissionService.ForbiddenMessage);
        }

        if (employee is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลพนักงาน"));
        }

        // The profile dialog sends every field, so for someone who may not manage employees the fields that are
        // not part of a profile keep their stored values instead of failing the request.
        var profileOnly = isSelf
            && !await _permissions.HasRightAsync(User, PageCodes.Employee, PageRight.Update, cancellationToken);
        var roleId = profileOnly ? employee.RoleId : request.RoleId;
        var organizationId = profileOnly ? employee.OrganizationId : request.OrganizationId;
        var roleChanged = roleId != employee.RoleId;

        // Disabling yourself would lock you out at the next login.
        if (isSelf && !profileOnly && request.IsEnable == "F")
        {
            ModelState.AddModelError(nameof(request.IsEnable), "You cannot disable your own account.");
        }

        // Current values pass unchecked, so a legacy id that is not in its lookup table does not stop an
        // unchanged form from saving.
        await ValidateLookupsAsync(
            request.GenderId, roleId, organizationId, employee, cancellationToken);

        // Null means the groups are not edited, so nothing below touches them. The lock makes concurrent
        // edits of one employee's groups take turns: TblEmployeeGroup has no unique key to stop a pair from
        // being inserted twice.
        var groupIds = profileOnly ? null : ParseGroupIds(request.GroupIds);
        await using var transaction = groupIds is null && !roleChanged
            ? null
            : await _db.Database.BeginTransactionAsync(cancellationToken);
        List<string> addedGroupIds = [];
        List<string> removedGroupIds = [];
        if (groupIds is not null)
        {
            var lockName = $"TblEmployeeGroup:{employee.Id}";
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"EXEC sp_getapplock @Resource = {lockName}, @LockMode = 'Exclusive', @LockOwner = 'Transaction'",
                cancellationToken);

            var currentGroupIds = await _db.TblEmployeeGroups.AsNoTracking()
                .Where(eg => eg.EmployeeId == employee.Id)
                .Select(eg => eg.GroupId!)
                .Distinct()
                .ToListAsync(cancellationToken);
            addedGroupIds = groupIds.Except(currentGroupIds).ToList();
            removedGroupIds = currentGroupIds.Except(groupIds).ToList();

            // Only the added ones are checked: a group the employee is already in may have been disabled
            // since, and an unchanged form must still save.
            await ValidateAddedGroupsAsync(addedGroupIds, cancellationToken);
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (roleChanged && isSelf)
        {
            return Forbidden("เปลี่ยนบทบาทของตัวเองไม่ได้");
        }

        if (roleChanged && !await CanAssignRoleAsync(request.RoleId, cancellationToken))
        {
            return Forbidden(RoleTooHighMessage);
        }

        employee.GenderId = request.GenderId;
        employee.SalutationTh = request.SalutationTh;
        employee.FirstnameTh = request.FirstnameTh;
        employee.LastnameTh = request.LastnameTh;
        employee.SalutationEn = request.SalutationEn;
        employee.FirstnameEn = request.FirstnameEn ?? string.Empty;
        employee.LastnameEn = request.LastnameEn;
        employee.Birthdate = FormatDate(request.Birthdate);
        employee.ContactDetail = request.ContactDetail;
        employee.Position = request.Position;
        employee.DefaultLanguage = request.DefaultLanguage;
        employee.DefaultRowPerPage = request.DefaultRowPerPage.ToString(CultureInfo.InvariantCulture);
        if (!profileOnly)
        {
            employee.DateHire = FormatDate(request.DateHire) ?? employee.DateHire;
            employee.DateExpire = FormatDate(request.DateExpire);
            employee.RoleId = roleId;
            employee.OrganizationId = organizationId;
            employee.IsEnable = request.IsEnable;
        }

        employee.Updated = FormatDate(DateTime.Now);
        employee.UpdatedBy = actingEmployeeId;

        await _db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await ChangeGroupsAsync(
                employee.Id!, addedGroupIds, removedGroupIds, actingEmployeeId, cancellationToken);
            if (roleChanged)
            {
                // The role is a claim of the token, so the old rights would last until the next login.
                await _sessions.EndAllAsync(employee.Id!, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }

        _logger.LogInformation(
            "Employee {EmployeeId} updated by {ActingEmployeeId}; role changed: {RoleChanged}.",
            employee.Id,
            actingEmployeeId,
            roleChanged);

        return Ok(await ToResponseAsync(employee, StatusCodes.Status200OK, cancellationToken));
    }

    /// <summary>
    /// Whether the row is the caller's own. Compared with the id read from the database, not the one sent: SQL
    /// Server also matches ids that differ in trailing spaces or character width.
    /// </summary>
    private bool IsSelf(TblEmployee? employee) =>
        employee?.Id is { } id && id == User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

    /// <summary>Whether the caller's role may give this role to someone (<see cref="AssignableRoles"/>).</summary>
    private Task<bool> CanAssignRoleAsync(string roleId, CancellationToken cancellationToken) =>
        AssignableRoles.For(_db, User.FindFirst(AuthClaimTypes.Role)?.Value)
            .AnyAsync(r => r.Id == roleId, cancellationToken);

    private ObjectResult Forbidden(string message) => StatusCode(
        StatusCodes.Status403Forbidden,
        new MessageResponse(StatusCodes.Status403Forbidden, message));

    /// <summary>
    /// The distinct group ids in the form they are stored in (<c>" 05 "</c> becomes <c>"5"</c>), or null when
    /// the caller sent no list. An id that is not a number is reported in <see cref="ControllerBase.ModelState"/>.
    /// </summary>
    private List<string>? ParseGroupIds(List<string?>? groupIds)
    {
        if (groupIds is null)
        {
            return null;
        }

        var result = new List<string>();
        foreach (var groupId in groupIds)
        {
            if (int.TryParse(groupId?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                result.Add(id.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                ModelState.AddModelError(nameof(CreateEmployeeRequest.GroupIds), $"'{groupId}' is not a group id.");
            }
        }

        return result.Distinct().ToList();
    }

    /// <summary>
    /// A group can be given to an employee when it is one <c>GET /ListOfValues/GetEmployeeGroup</c> lists:
    /// enabled, under an enabled main group.
    /// </summary>
    private async Task ValidateAddedGroupsAsync(List<string> groupIds, CancellationToken cancellationToken)
    {
        if (groupIds.Count == 0)
        {
            return;
        }

        var ids = groupIds.Select(id => int.Parse(id, CultureInfo.InvariantCulture)).ToList();
        var selectable = await (
            from g in _db.TblUserGroups.AsNoTracking()
            join parent in _db.TblUserGroups.AsNoTracking() on g.RefGroupId equals parent.GroupId
            where ids.Contains(g.GroupId)
                && g.Enable == "T" && parent.Enable == "T" && parent.RefGroupId == parent.GroupId
            select g.GroupId)
            .ToListAsync(cancellationToken);

        foreach (var id in ids.Except(selectable))
        {
            ModelState.AddModelError(nameof(CreateEmployeeRequest.GroupIds), $"No enabled group with id '{id}'.");
        }
    }

    /// <summary>
    /// Writes the changed <c>TblEmployeeGroup</c> rows. SQL, because the table has no key and EF cannot track
    /// it. The table has no audit columns either, so the log is the only record of the change.
    /// </summary>
    private async Task ChangeGroupsAsync(
        string employeeId,
        List<string> added,
        List<string> removed,
        string actingEmployeeId,
        CancellationToken cancellationToken)
    {
        foreach (var groupId in removed)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM TblEmployeeGroup WHERE EmployeeId = {employeeId} AND GroupId = {groupId}",
                cancellationToken);
        }

        foreach (var groupId in added)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO TblEmployeeGroup (EmployeeId, GroupId)
                SELECT {employeeId}, {groupId}
                WHERE NOT EXISTS (
                    SELECT 1 FROM TblEmployeeGroup WHERE EmployeeId = {employeeId} AND GroupId = {groupId})
                """, cancellationToken);
        }

        if (added.Count > 0 || removed.Count > 0)
        {
            _logger.LogInformation(
                "Groups of employee {EmployeeId} changed by {ActingEmployeeId}: added [{Added}], removed [{Removed}].",
                employeeId,
                actingEmployeeId,
                string.Join(", ", added),
                string.Join(", ", removed));
        }
    }

    /// <summary>The groups of each of the given employees, by name.</summary>
    private async Task<ILookup<string, EmployeeGroupItemResponse>> LoadGroupsAsync(
        List<string> employeeIds,
        CancellationToken cancellationToken)
    {
        // TblEmployeeGroup.GroupId is text and has no key, so a pair could appear twice; Distinct drops repeats.
        var rows = await (
            from eg in _db.TblEmployeeGroups.AsNoTracking()
            join g in _db.TblUserGroups.AsNoTracking() on eg.GroupId equals g.GroupId.ToString()
            where employeeIds.Contains(eg.EmployeeId!)
            select new { eg.EmployeeId, g.GroupId, g.RefGroupId, g.GroupName, g.Enable })
            .Distinct()
            .OrderBy(r => r.GroupName)
            .ThenBy(r => r.GroupId)
            .ToListAsync(cancellationToken);

        return rows.ToLookup(
            r => r.EmployeeId!,
            r => new EmployeeGroupItemResponse
            {
                Id = r.GroupId.ToString(CultureInfo.InvariantCulture),
                RefId = (r.RefGroupId ?? r.GroupId).ToString(CultureInfo.InvariantCulture),
                Name = r.GroupName ?? string.Empty,
                IsEnable = r.Enable ?? "F",
            });
    }

    /// <summary>
    /// The schema has no FK constraints on these columns, so a bad id would otherwise be stored
    /// happily. Check them against the lookup tables and report them as validation errors.
    /// </summary>
    /// <param name="current">
    /// The employee being updated, or null for a new one. A value equal to its current one is accepted
    /// unchecked.
    /// </param>
    private async Task ValidateLookupsAsync(
        string genderId,
        string? roleId,
        string? organizationId,
        TblEmployee? current,
        CancellationToken cancellationToken)
    {
        if (genderId != current?.GenderId
            && !await _db.TblGenders.AsNoTracking().AnyAsync(g => g.Id == genderId, cancellationToken))
        {
            ModelState.AddModelError(
                nameof(CreateEmployeeRequest.GenderId),
                $"No TblGender row with Id '{genderId}'.");
        }

        if (roleId != current?.RoleId
            && !await _db.TblRoles.AsNoTracking().AnyAsync(r => r.Id == roleId, cancellationToken))
        {
            ModelState.AddModelError(
                nameof(CreateEmployeeRequest.RoleId),
                $"No TblRole row with Id '{roleId}'.");
        }

        if (!string.IsNullOrEmpty(organizationId)
            && organizationId != current?.OrganizationId
            && !await _db.TblOrganizations.AsNoTracking()
                .AnyAsync(o => o.Id == organizationId, cancellationToken))
        {
            ModelState.AddModelError(
                nameof(CreateEmployeeRequest.OrganizationId),
                $"No TblOrganization row with Id '{organizationId}'.");
        }
    }

    [return: NotNullIfNotNull(nameof(value))]
    private static string? FormatDate(DateTime? value) =>
        value?.ToString(LegacyDateFormat, CultureInfo.InvariantCulture);

    private async Task<EmployeeResponse> ToResponseAsync(
        TblEmployee employee,
        int statusCode,
        CancellationToken cancellationToken)
    {
        var groups = await LoadGroupsAsync([employee.Id!], cancellationToken);
        var response = ToResponse(employee, statusCode);
        response.Groups = groups[employee.Id!].ToList();
        return response;
    }

    private static EmployeeResponse ToResponse(TblEmployee employee, int statusCode) => new()
    {
        StatusCode = statusCode,
        Id = employee.Id,
        UserName = employee.UserName,
        GenderId = employee.GenderId,
        SalutationTh = employee.SalutationTh,
        FirstnameTh = employee.FirstnameTh,
        LastnameTh = employee.LastnameTh,
        SalutationEn = employee.SalutationEn,
        FirstnameEn = employee.FirstnameEn,
        LastnameEn = employee.LastnameEn,
        Birthdate = employee.Birthdate,
        ContactDetail = employee.ContactDetail,
        Position = employee.Position,
        DateHire = employee.DateHire,
        DateExpire = employee.DateExpire,
        RoleId = employee.RoleId,
        OrganizationId = employee.OrganizationId,
        DefaultLanguage = employee.DefaultLanguage,
        DefaultRowPerPage = employee.DefaultRowPerPage,
        PictureProfile = employee.PictureProfile,
        IsEnable = employee.IsEnable,
        Created = employee.Created,
        CreatedBy = employee.CreatedBy,
        Updated = employee.Updated,
        UpdatedBy = employee.UpdatedBy,
    };
}
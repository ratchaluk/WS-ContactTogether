using System.Globalization;
using ContactTogetherApi.Auth;
using ContactTogetherApi.Data;
using ContactTogetherApi.Dtos;
using ContactTogetherApi.Helper;
using ContactTogetherApi.Models;
using ContactTogetherApi.Realtime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ContactTogetherApi.Controllers;

[ApiController]
[Route("[controller]")]
[Authorize]
public class ServicesController : ControllerBase
{
    /// <summary>
    /// ค่า <c>TblAccountDetail.DetailType</c> ที่เป็นเบอร์โทร ไม่รวม <c>MAIL</c> โดยตั้งใจ
    /// เพราะเก็บอีเมล
    /// </summary>
    private static readonly string[] PhoneDetailTypes = ["MOBILE", "HOME", "OFFICE", "FAX"];

    /// <summary>ค่าสูงสุดของ <see cref="ServiceSearchRequest.PageSize"/> ให้แต่ละหน้าไม่หนักเกินไป</summary>
    private const int MaxPageSize = 200;

    /// <summary>ค่าของ <see cref="ServiceSearchRequest.SortOrder"/>: ล่าสุดก่อน (ค่าเริ่มต้น) และเก่าสุดก่อน</summary>
    private const string SortDescending = "desc";
    private const string SortAscending = "asc";

    /// <summary><c>Code</c> คือ <c>yyMMdd</c> 6 หลัก ตามด้วยเลขรัน 5 หลัก</summary>
    private const int ServiceCodeLength = 11;

    private const int MaxDailyRunningNumber = 99999;

    /// <summary>
    /// เพดานจำนวนชั้นของ path ประเภทบริการ/หน่วยงาน ข้อมูลจริงลึกไม่เกิน 4 ชั้น ที่ตั้งเพดานไว้ก็เพื่อกันข้อมูลที่ชี้วนกันเอง
    /// </summary>
    private const int MaxPathDepth = 10;

    /// <summary>
    /// <see cref="UpdateService"/>: เรื่องที่ปิดไปไม่เกินเท่านี้ ใครก็เปิดซ้ำได้ เกินกว่านี้ต้องมีบทบาทใน
    /// <see cref="LateReopenRoleNames"/>
    /// </summary>
    private static readonly TimeSpan ReopenFreeWindow = TimeSpan.FromMinutes(60);

    /// <summary>
    /// บทบาท (<c>TblRole.NameEn</c>, ตรงตัวอักษร) ที่เปิดเรื่องซ้ำได้หลังพ้น <see cref="ReopenFreeWindow"/>
    /// เทียบด้วยชื่อเพราะ Id ต่างกันในแต่ละชุด DB เปลี่ยนชื่อบทบาทแล้วสิทธิ์นี้จะหายไป
    /// </summary>
    private static readonly string[] LateReopenRoleNames = ["System Admin", "Supervisor", "Super User"];

    /// <summary>
    /// <c>TblStatus.Id</c> ของ "ทำซ้ำ" ใต้สถานะหลัก "ยกเลิก" ที่ <see cref="CancelServices"/> ตั้งให้ ค่าเดียวกับระบบเดิม
    /// </summary>
    internal const string DuplicateStatusId = "ED219C0783D7F81CC6B4E2466A678480";

    /// <summary>จำนวนเลขเรื่องสูงสุดต่อครั้งของ <see cref="CancelServices"/></summary>
    private const int MaxCancelCodes = 100;

    private const string CancelSkippedFinished = "เรื่องนี้ปิดหรือยกเลิกไปแล้ว";

    private readonly ApplicationDbContext _db;
    private readonly ILogger<ServicesController> _logger;
    private readonly IInboxNotifier _inboxNotifier;

    public ServicesController(ApplicationDbContext db, ILogger<ServicesController> logger, IInboxNotifier inboxNotifier)
    {
        _db = db;
        _logger = logger;
        _inboxNotifier = inboxNotifier;
    }

    /// <summary>
    /// บอกพนักงานที่ระบุว่ารายการรับอาจเปลี่ยน (ไปที่ <c>GET /Home/InboxStream</c> ที่เปิดอยู่) เรียกหลังบันทึกสำเร็จเท่านั้น
    /// </summary>
    private void NotifyInbox(string reason, string serviceId, params string?[] employeeIds) =>
        _inboxNotifier.Notify(employeeIds, new InboxSignal(reason, serviceId));

    /// <summary>
    /// คืนเรื่อง (<c>TblService</c>) ที่เปิดใช้งานและยังไม่ปิด ซึ่งพนักงานที่เรียกเป็นเจ้าของ
    /// ระบุตัวพนักงานจาก claim <c>sub</c> ใน token
    /// </summary>
    [HttpGet("GetInProcessServices")]
    [EndpointSummary("เรื่องที่ฉันเป็นเจ้าของและยังไม่ปิด (แบบเดิม ไม่แบ่งหน้า)")]
    [EndpointDescription("""
        คืนเรื่องที่เปิดใช้งานและยังไม่ปิด (`DateClosed` ว่าง) ซึ่งผู้เรียกเป็นเจ้าของ ผู้เรียกมาจาก token
        คืนทั้งหมดในครั้งเดียว ไม่แบ่งหน้า

        หน้าแรกใช้ `Home/GetProcessingServices` แทน (แบ่งหน้าและใช้กติกา "ยังไม่ปิด" ตามประเภทสถานะ)

        **ผลลัพธ์** 200 รายการเรื่อง ไม่มี = `[]` · **Error** 401 ไม่มี token
        """)]
    [ProducesResponseType(typeof(IEnumerable<ServiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetInProcessServices(CancellationToken cancellationToken)
    {
        var employeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(employeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot identify the employee."));
        }

        var services = await ToResponses(_db.TblServices.AsNoTracking()
                .Where(service => service.OwnerId == employeeId
                    && service.DateClosed == null
                    && service.IsEnable == "T"))
            .ToListAsync(cancellationToken);

        return Ok(services);
    }

    /// <summary>
    /// คืนเรื่อง (<c>TblService</c>) ที่เปิดใช้งาน และมีงาน (<c>TblActivity</c>) ที่ยังไม่ปิดและเปิดใช้งาน
    /// มอบหมายให้พนักงานที่เรียก ไม่ว่าใครจะเป็นเจ้าของเรื่อง ระบุตัวพนักงานจาก claim <c>sub</c> ใน token
    /// </summary>
    [HttpGet("GetPendingServices")]
    [EndpointSummary("เรื่องที่มีงานค้างมอบให้ฉัน (แบบเดิม ไม่แบ่งหน้า)")]
    [EndpointDescription("""
        คืนเรื่องที่เปิดใช้งาน ซึ่งมีงาน (`TblActivity`) ที่เปิดใช้งาน ยังไม่ปิด (`DateClosed` ว่าง) และมอบให้ผู้เรียก
        ไม่ว่าใครเป็นเจ้าของเรื่อง ผู้เรียกมาจาก token คืนทั้งหมดในครั้งเดียว ไม่แบ่งหน้า

        แท็บรายการรับของหน้าแรกใช้ `Home/GetInboxServices` แทน (กติกาต่างกัน: งานที่โอนเสร็จแล้วแต่ยังไม่รับ)

        **ผลลัพธ์** 200 รายการเรื่อง ไม่มี = `[]` · **Error** 401 ไม่มี token
        """)]
    [ProducesResponseType(typeof(IEnumerable<ServiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPendingServices(CancellationToken cancellationToken)
    {
        var employeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(employeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot identify the employee."));
        }

        // A service can carry several such activities; filtering with Any() returns it once.
        var services = await ToResponses(_db.TblServices.AsNoTracking()
                .Where(service => service.IsEnable == "T"
                    && _db.TblActivities.Any(activity => activity.ServiceId == service.Id
                        && activity.OwnerId == employeeId
                        && activity.DateClosed == null
                        && activity.IsEnable == "T")))
            .ToListAsync(cancellationToken);

        return Ok(services);
    }

    /// <summary>
    /// ค้นหาเรื่อง (<c>TblService</c>) ที่เปิดใช้งาน ต้องมีเงื่อนไขอย่างน้อย 1 ตัว และต้องตรงทุกเงื่อนไขที่ส่งมา
    /// (ดู <see cref="ServiceSearchRequest"/>) เรียงตามวันที่สร้าง ล่าสุดก่อนเป็นค่าเริ่มต้น หรือเก่าสุดก่อนเมื่อส่ง
    /// <c>SortOrder=asc</c> คืนครั้งละหนึ่งหน้า ห่อด้วย <see cref="PagedEnvelope{T}"/> พร้อมจำนวนที่ค้นเจอทั้งหมด
    /// </summary>
    [HttpGet("SearchService")]
    [EndpointSummary("ค้นหาเรื่อง (SR) ตามเงื่อนไข แบ่งหน้า")]
    [EndpointDescription("""
        ค้นหาเรื่องที่เปิดใช้งาน ต้องส่งเงื่อนไขอย่างน้อย 1 ตัว และต้องตรงทุกเงื่อนไขที่ส่ง

        **Query (เงื่อนไข)**
        - `accountPhoneNo` เบอร์ของผู้ติดต่อ (ได้เรื่องของทุกคนที่ใช้เบอร์นี้) · `accountId` ผู้ติดต่อคนเดียว
        - `serviceCode` ส่วนหนึ่งของเลขเรื่อง · `serviceSummary` ส่วนหนึ่งของสรุปเรื่อง
        - `servicesStatus` สถานะ · `serviceType` ประเภทบริการ · `serviceTitleId` หัวข้อเรื่อง
        - `serviceReference` ที่มาข้อมูล · `levelPriorityId` ความสำคัญ · `serviceOwner` เจ้าของเรื่อง (`ListOfValues/GetEmployee`)
        - `organizationGroup` กระทรวง (รวมกรมในสังกัด) · `organization` หน่วยงานเดียว
        - `serviceCreatedFrom` / `serviceCreatedTo` ช่วงวันที่สร้าง เวลาไทย รวมปลายทั้งสองด้าน
          (`serviceCreatedTo` ที่ไม่มีเวลา = ทั้งวัน)

        **Query (ลำดับและหน้า)** `sortOrder` `desc` ใหม่สุดก่อน (ค่าเริ่มต้น) / `asc`,
        `pageNumber` เริ่มที่ 1, `pageSize` 1–200 (ค่าเริ่มต้น 20)

        **ผลลัพธ์** 200 `{ status, message, data, meta.pagination }` พร้อมจำนวนที่พบทั้งหมด ไม่พบ = `data: []`

        **Error** 400 ไม่มีเงื่อนไข หรือค่าหน้า/วันที่ไม่ถูกต้อง

        เอกสารเต็ม: `docs/SearchService.md`
        """)]
    [ProducesResponseType(typeof(PagedEnvelope<ServiceSearchResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SearchService(
        [FromQuery] ServiceSearchRequest request,
        CancellationToken cancellationToken)
    {
        var phoneNo = Normalize(request.AccountPhoneNo);
        // TblService stores account ids in upper case and the DB collation is case-sensitive.
        var accountId = Normalize(request.AccountId)?.ToUpperInvariant();
        var statusId = Normalize(request.ServicesStatus);
        var code = Normalize(request.ServiceCode);
        var summary = Normalize(request.ServiceSummary);
        var categoryId = Normalize(request.ServiceType);
        // TblService stores it in upper case and the DB collation is case-sensitive.
        var serviceTitleId = Normalize(request.ServiceTitleId)?.ToUpperInvariant();
        var referenceId = Normalize(request.ServiceReference)?.ToUpperInvariant();
        var priorityId = Normalize(request.LevelPriorityId)?.ToUpperInvariant();
        var ownerId = Normalize(request.ServiceOwner);
        var organizationGroupId = Normalize(request.OrganizationGroup);
        var organizationId = Normalize(request.Organization);
        var createdFrom = request.ServiceCreatedFrom;
        // A bare date means the whole of that day. Created is datetime2(0), so stop at the last whole
        // second: a fractional value would be rounded up to the next midnight.
        var createdTo = request.ServiceCreatedTo is { TimeOfDay.Ticks: 0 } to
            ? to.AddDays(1).AddSeconds(-1)
            : request.ServiceCreatedTo;

        if (new[] { phoneNo, accountId, statusId, code, summary, categoryId, serviceTitleId, referenceId, priorityId, ownerId, organizationGroupId, organizationId }
                .All(value => value is null)
            && createdFrom is null
            && createdTo is null)
        {
            ModelState.AddModelError(string.Empty, "At least one search parameter is required.");
            return ValidationProblem(ModelState);
        }

        if (createdFrom > createdTo)
        {
            ModelState.AddModelError(
                nameof(request.ServiceCreatedFrom),
                $"{nameof(request.ServiceCreatedFrom)} must not be after {nameof(request.ServiceCreatedTo)}.");
            return ValidationProblem(ModelState);
        }

        var sortOrder = Normalize(request.SortOrder)?.ToLowerInvariant() ?? SortDescending;
        if (sortOrder is not (SortDescending or SortAscending))
        {
            ModelState.AddModelError(
                nameof(request.SortOrder),
                $"{nameof(request.SortOrder)} must be '{SortDescending}' or '{SortAscending}'.");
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

        var services = _db.TblServices.AsNoTracking().Where(s => s.IsEnable == "T");

        if (phoneNo is not null)
        {
            services = services.Where(s => _db.TblAccountDetails.Any(d => d.AccountId == s.AccountId
                && d.Detail == phoneNo
                && PhoneDetailTypes.Contains(d.DetailType)));
        }

        if (accountId is not null)
        {
            services = services.Where(s => s.AccountId == accountId);
        }

        if (statusId is not null)
        {
            services = services.Where(s => s.StatusId == statusId);
        }

        // Contains() becomes LIKE '%...%'. The DB collation is Thai_100_CS_AI, so it is case-sensitive.
        if (code is not null)
        {
            services = services.Where(s => s.Code!.Contains(code));
        }

        if (summary is not null)
        {
            services = services.Where(s => s.Summary!.Contains(summary));
        }

        if (categoryId is not null)
        {
            services = services.Where(s => s.CategoryId == categoryId);
        }

        if (serviceTitleId is not null)
        {
            services = services.Where(s => s.ServiceTitleId == serviceTitleId);
        }

        if (referenceId is not null)
        {
            services = services.Where(s => s.ServiceReference == referenceId);
        }

        if (priorityId is not null)
        {
            services = services.Where(s => s.LevelPriorityId == priorityId);
        }

        if (ownerId is not null)
        {
            services = services.Where(s => s.OwnerId == ownerId);
        }

        if (organizationGroupId is not null)
        {
            services = services.Where(s => s.OrganizationId == organizationGroupId
                || _db.TblOrganizations.Any(o => o.Id == s.OrganizationId && o.RefId == organizationGroupId));
        }

        if (organizationId is not null)
        {
            services = services.Where(s => s.OrganizationId == organizationId);
        }

        if (createdFrom is not null)
        {
            services = services.Where(s => s.Created >= createdFrom);
        }

        if (createdTo is not null)
        {
            services = services.Where(s => s.Created <= createdTo);
        }

        // Counted before the joins below: they add one row per service at most, so the total matches.
        var total = await services.CountAsync(cancellationToken);

        // long, because a huge PageNumber would overflow int into a negative OFFSET (a SQL error).
        var skip = (long)(request.PageNumber - 1) * request.PageSize;
        if (skip >= total)
        {
            return Ok(Paged([], total, request));
        }

        // None of these columns has an FK constraint, hence the manual joins. TblAccount.Id has legacy
        // duplicates, so the account is picked with a TOP 1 subquery rather than joined, which would
        // repeat the service once per duplicate.
        var projected =
            from service in services
            join owner in _db.TblEmployees.AsNoTracking() on service.OwnerId equals owner.Id into owners
            from owner in owners.DefaultIfEmpty()
            join category in _db.TblCategories.AsNoTracking() on service.CategoryId equals category.Id into categories
            from category in categories.DefaultIfEmpty()
            join status in _db.TblStatuses.AsNoTracking() on service.StatusId equals status.Id into statuses
            from status in statuses.DefaultIfEmpty()
            let account = _db.TblAccounts
                .Where(a => a.Id == service.AccountId)
                .Select(a => new { a.SalutationTh, a.FirstnameTh, a.LastnameTh })
                .FirstOrDefault()
            select new
            {
                service.Id,
                service.Code,
                service.AccountId,
                service.ContactId,
                OwnerSalutation = owner != null ? owner.SalutationTh : null,
                OwnerFirstname = owner != null ? owner.FirstnameTh : null,
                OwnerLastname = owner != null ? owner.LastnameTh : null,
                AccountSalutation = account != null ? account.SalutationTh : null,
                AccountFirstname = account != null ? account.FirstnameTh : null,
                AccountLastname = account != null ? account.LastnameTh : null,
                Category = category != null ? category.NameTh : null,
                service.ServiceTitleId,
                service.Summary,
                Status = status != null ? status.NameTh : null,
                service.Created,
            };

        // Created, then Code, then Id makes the order total, so a row cannot move between pages.
        var ordered = sortOrder == SortAscending
            ? projected.OrderBy(r => r.Created).ThenBy(r => r.Code).ThenBy(r => r.Id)
            : projected.OrderByDescending(r => r.Created).ThenByDescending(r => r.Code).ThenBy(r => r.Id);

        var rows = await ordered
            .Skip((int)skip)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var results = rows.Select(r => new ServiceSearchResponse
        {
            ServiceId = r.Id,
            ServiceCode = r.Code,
            ServiceOwner = BuildFullName(r.OwnerSalutation, r.OwnerFirstname, r.OwnerLastname),
            AccountId = r.AccountId,
            AccountFullname = BuildFullName(r.AccountSalutation, r.AccountFirstname, r.AccountLastname),
            ContactId = ContactIds.Format(r.ContactId),
            ServiceType = r.Category,
            ServiceTitleId = r.ServiceTitleId,
            ServiceSummary = r.Summary,
            ServicesStatus = r.Status,
            ServiceCreated = r.Created,
        }).ToList();

        return Ok(Paged(results, total, request));
    }

    /// <summary>
    /// คืนเรื่อง (<c>TblService</c>) ที่เปิดใช้งานหนึ่งเรื่องตาม <c>Id</c> สำหรับหน้ารายละเอียดเรื่อง พร้อมชื่อของ
    /// lookup ทุกตัว และ path ของประเภทบริการและหน่วยงาน (ดู <see cref="ServiceDetailResponse"/>)
    /// </summary>
    [HttpGet("GetServiceById")]
    [EndpointSummary("ดูรายละเอียดเรื่องหนึ่งเรื่องจาก id")]
    [EndpointDescription("""
        คืนเรื่องที่เปิดใช้งานหนึ่งเรื่อง สำหรับหน้ารายละเอียดเรื่อง พร้อมชื่อของทุก id (สถานะ ประเภท ช่องทาง เจ้าของ
        ผู้ติดต่อ หน่วยงาน ระดับ ฯลฯ) และ path ของประเภทบริการและหน่วยงาน

        **Query** `id` (บังคับ) = `TblService.Id` (hex 32 ตัว) ไม่ใช่เลขเรื่อง (`code`)

        **ผลลัพธ์** 200 รายละเอียดเรื่อง (`contactId` ในรูปแบบ id ของ `TblContact`, เรื่องเก่า = null)
        งานของเรื่องดูด้วย `GetServiceOperations` · เมื่อเปิดหน้านี้ให้เรียก `ReceiveService` ด้วย

        **Error** 400 ไม่ได้ส่ง `id` · 404 ไม่พบเรื่อง หรือเรื่องถูกปิดใช้งาน

        เอกสารเต็ม: `docs/GetServiceById.md`
        """)]
    [ProducesResponseType(typeof(ServiceDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetServiceById(
        [FromQuery] string? id,
        CancellationToken cancellationToken)
    {
        // Ids are stored in upper case and the DB collation is case-sensitive.
        var serviceId = Normalize(id)?.ToUpperInvariant();
        if (serviceId is null)
        {
            ModelState.AddModelError(nameof(id), "An id is required.");
            return ValidationProblem(ModelState);
        }

        // None of these columns has an FK constraint, hence the subqueries. The lookup ids are unique,
        // except TblAccount.Id, which has legacy duplicates: FirstOrDefault() picks one of them.
        var row = await (
            from service in _db.TblServices.AsNoTracking()
            where service.Id == serviceId && service.IsEnable == "T"
            let status = _db.TblStatuses
                .Where(s => s.Id == service.StatusId)
                .Select(s => new { s.NameTh, s.NameEn, s.IsType })
                .FirstOrDefault()
            let owner = _db.TblEmployees
                .Where(e => e.Id == service.OwnerId)
                .Select(e => new { e.SalutationTh, e.FirstnameTh, e.LastnameTh })
                .FirstOrDefault()
            let createdBy = _db.TblEmployees
                .Where(e => e.Id == service.CreatedBy)
                .Select(e => new { e.SalutationTh, e.FirstnameTh, e.LastnameTh })
                .FirstOrDefault()
            let updatedBy = _db.TblEmployees
                .Where(e => e.Id == service.UpdatedBy)
                .Select(e => new { e.SalutationTh, e.FirstnameTh, e.LastnameTh })
                .FirstOrDefault()
            select new
            {
                Service = service,
                StatusNameTh = status != null ? status.NameTh : null,
                StatusNameEn = status != null ? status.NameEn : null,
                StatusIsType = status != null ? status.IsType : null,
                Owner = owner,
                CreatedBy = createdBy,
                UpdatedBy = updatedBy,
                ChannelIncomingName = _db.TblChannels
                    .Where(c => c.Id == service.ChannelIncomingId).Select(c => c.NameTh).FirstOrDefault(),
                ChannelOutgoingName = _db.TblChannels
                    .Where(c => c.Id == service.ChannelOutgoingId).Select(c => c.NameTh).FirstOrDefault(),
                ServiceReferenceName = _db.TblReferences
                    .Where(r => r.Id == service.ServiceReference).Select(r => r.NameTh).FirstOrDefault(),
                LevelSeverityName = _db.TblLevels
                    .Where(l => l.Id == service.LevelSeverityId).Select(l => l.NameTh).FirstOrDefault(),
                LevelPriorityName = _db.TblLevels
                    .Where(l => l.Id == service.LevelPriorityId).Select(l => l.NameTh).FirstOrDefault(),
                LevelSecretName = _db.TblLevels
                    .Where(l => l.Id == service.LevelSecretId).Select(l => l.NameTh).FirstOrDefault(),
            }).FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลเรื่อง"));
        }

        var found = row.Service;

        // TblServiceTitles.Id is a uniqueidentifier, so parse it rather than compare text.
        string? serviceTitleText = null;
        if (Guid.TryParse(found.ServiceTitleId, out var titleId))
        {
            serviceTitleText = await _db.TblServiceTitles.AsNoTracking()
                .Where(t => t.Id == titleId)
                .Select(t => t.ServiceTitleText)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var categoryPath = await BuildPathAsync(
            _db.TblCategories.Select(c => new PathNode(c.Id, c.RefId, c.NameTh)),
            found.CategoryId,
            cancellationToken);
        var organizationPath = await BuildPathAsync(
            _db.TblOrganizations.Select(o => new PathNode(o.Id, o.RefId, o.NameTh)),
            found.OrganizationId,
            cancellationToken);

        var account = await _db.LoadAccountAsync(found.AccountId, cancellationToken);

        // TblContact.ID holds the Guid as 32 upper-case hex digits (see ContactIds).
        var contactId = ContactIds.Format(found.ContactId);
        string? contactDetail = null;
        if (contactId is not null)
        {
            contactDetail = await _db.TblContacts.AsNoTracking()
                .Where(c => c.Id == contactId)
                .Select(c => c.ContactDetail)
                .FirstOrDefaultAsync(cancellationToken);
        }

        // ClosedBy/ReOpenedBy have no FK constraint, hence the name subqueries.
        var reOpenRows = await (
            from r in _db.TblReOpenServices.AsNoTracking()
            where r.ServiceId == found.Id
            orderby r.Line
            select new
            {
                r.Line,
                r.ReOpenComment,
                r.Closed,
                r.ClosedBy,
                ClosedByEmployee = _db.TblEmployees
                    .Where(e => e.Id == r.ClosedBy)
                    .Select(e => new { e.SalutationTh, e.FirstnameTh, e.LastnameTh })
                    .FirstOrDefault(),
                r.ReOpened,
                r.ReOpenedBy,
                ReOpenedByEmployee = _db.TblEmployees
                    .Where(e => e.Id == r.ReOpenedBy)
                    .Select(e => new { e.SalutationTh, e.FirstnameTh, e.LastnameTh })
                    .FirstOrDefault(),
            }).ToListAsync(cancellationToken);

        var reOpenHistory = reOpenRows.Select(r => new ServiceReOpenResponse
        {
            Line = r.Line,
            ReOpenComment = r.ReOpenComment,
            Closed = r.Closed,
            ClosedBy = r.ClosedBy,
            ClosedByName = r.ClosedByEmployee is { } c
                ? BuildFullName(c.SalutationTh, c.FirstnameTh, c.LastnameTh)
                : null,
            ReOpened = r.ReOpened,
            ReOpenedBy = r.ReOpenedBy,
            ReOpenedByName = r.ReOpenedByEmployee is { } o
                ? BuildFullName(o.SalutationTh, o.FirstnameTh, o.LastnameTh)
                : null,
        }).ToList();

        return Ok(new ServiceDetailResponse
        {
            Id = found.Id,
            Code = found.Code,
            CategoryId = found.CategoryId,
            StatusId = found.StatusId,
            StatusNameTh = row.StatusNameTh,
            StatusNameEn = row.StatusNameEn,
            ServiceTitleId = found.ServiceTitleId,
            OwnerId = found.OwnerId,
            ContactId = contactId,
            DateOpened = found.DateOpened,
            DateClosed = found.DateClosed,
            ChannelIncomingId = found.ChannelIncomingId,
            CallBack = found.CallBack,
            ChannelOutgoingId = found.ChannelOutgoingId,
            AccountId = found.AccountId,
            Summary = found.Summary,
            Detail = found.Detail,
            ServiceArea = found.ServiceArea,
            OrganizationId = found.OrganizationId,
            OnScene = found.OnScene,
            ServiceReference = found.ServiceReference,
            ServiceReferenceLink = found.ServiceReferenceLink,
            AreaId = found.AreaId,
            Remark = found.Remark,
            LevelSeverityId = found.LevelSeverityId,
            LevelPriorityId = found.LevelPriorityId,
            LevelSecretId = found.LevelSecretId,
            IsEnable = found.IsEnable,
            Created = found.Created,
            CreatedBy = found.CreatedBy,
            Updated = found.Updated,
            UpdatedBy = found.UpdatedBy,
            StatusIsType = row.StatusIsType,
            ServiceTitleText = serviceTitleText,
            ContactDetail = contactDetail,
            OwnerName = row.Owner is { } o ? BuildFullName(o.SalutationTh, o.FirstnameTh, o.LastnameTh) : null,
            CreatedByName = row.CreatedBy is { } c ? BuildFullName(c.SalutationTh, c.FirstnameTh, c.LastnameTh) : null,
            UpdatedByName = row.UpdatedBy is { } u ? BuildFullName(u.SalutationTh, u.FirstnameTh, u.LastnameTh) : null,
            AccountFullName = account?.FullName,
            Account = account,
            ChannelIncomingName = row.ChannelIncomingName,
            ChannelOutgoingName = row.ChannelOutgoingName,
            ServiceReferenceName = row.ServiceReferenceName,
            LevelSeverityName = row.LevelSeverityName,
            LevelPriorityName = row.LevelPriorityName,
            LevelSecretName = row.LevelSecretName,
            CategoryPath = categoryPath,
            OrganizationPath = organizationPath,
            ReOpenHistory = reOpenHistory,
        });
    }

    /// <summary>One row of a self-referencing lookup table (<c>TblCategory</c>, <c>TblOrganization</c>).</summary>
    private sealed record PathNode(string Id, string RefId, string NameTh);

    /// <summary>
    /// Walks <c>RefId</c> up from <paramref name="id"/> and returns the chain top level first. A top-level
    /// row points <c>RefId</c> at itself. The tables are small (under a hundred rows), so they are loaded
    /// whole rather than queried once per level. The walk also stops at a missing id or after
    /// <see cref="MaxPathDepth"/> levels, in case bad data forms a cycle.
    /// </summary>
    private static async Task<List<LookupItemResponse>> BuildPathAsync(
        IQueryable<PathNode> nodes,
        string? id,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(id))
        {
            return [];
        }

        var byId = (await nodes.AsNoTracking().ToListAsync(cancellationToken))
            .GroupBy(n => n.Id)
            .ToDictionary(g => g.Key, g => g.First());

        var path = new List<LookupItemResponse>();
        var currentId = id;
        while (path.Count < MaxPathDepth && byId.TryGetValue(currentId, out var node))
        {
            path.Add(new LookupItemResponse { Id = node.Id, NameTh = node.NameTh });
            if (node.RefId == node.Id)
            {
                break;
            }

            currentId = node.RefId;
        }

        path.Reverse();
        return path;
    }

    /// <summary>ห่อผลลัพธ์หนึ่งหน้าของ <see cref="SearchService"/> แบบเดียวกับ <c>GetReportXX</c></summary>
    private static PagedEnvelope<ServiceSearchResponse> Paged(
        IEnumerable<ServiceSearchResponse> data,
        int total,
        ServiceSearchRequest request) => new()
    {
        Status = "success",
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
    };

    /// <summary>
    /// เปิดเรื่องใหม่ (เพิ่มแถวใน <c>TblService</c>) แล้วคืนแถวนั้นกลับไป <c>Code</c> สร้างให้อัตโนมัติเป็น
    /// <c>yyMMdd</c> แบบปี พ.ศ. ตามด้วยเลขรัน 5 หลักที่เริ่มนับใหม่ทุกวัน
    /// (เช่น <c>69082500001</c> คือเรื่องแรกของวันที่ 25 ส.ค. 2569) ถ้า request ส่ง <c>Code</c> (ตัวเลข 11 หลัก)
    /// มา จะใช้ค่านั้นแทน และซ้ำกับเรื่องอื่นได้ <c>IsEnable</c> เป็น <c>T</c> เสมอ
    /// ส่วน <c>CreatedBy</c>/<c>UpdatedBy</c> มาจาก token
    /// <c>DateOpened</c> = <c>ContactStart</c> ของสายที่เปิดเรื่องตามระบบเดิม ทุกเรื่องจากสายเดียวกันจึงได้ค่าเท่ากัน
    /// และไม่ใช้ <c>dateOpened</c> ของ request (ใช้เฉพาะเมื่อสายไม่มี <c>ContactStart</c> ถ้าไม่มีทั้งคู่ = เวลาบันทึก)
    /// สร้างงานแรก (<c>TblActivity</c> Line 1) ให้ด้วยใน transaction เดียวกัน ตามระบบเดิม: ประเภท "Call - Inbound",
    /// หัวข้อ "Call Inbound", รายละเอียด "เริ่มให้บริการ", สถานะปิด, เริ่ม = <c>DateOpened</c> ของเรื่อง, จบ = เวลาบันทึก
    /// และ <c>ContactId</c> = <c>ContactId</c> ของ request (บังคับ ต้องมีอยู่ใน <c>TblContact</c> และเป็น UUID
    /// เก็บลง <c>TblService.ContactId</c> ด้วย)
    /// แล้วเลื่อน <c>ContactEnd</c> ของการรับสายนั้นเป็นเวลาบันทึกเรื่องเหมือนระบบเดิม
    /// (<c>AddNewContact</c> ใส่เวลายืนยันไว้ก่อน ค่านี้เลื่อนไปข้างหน้าเท่านั้น)
    /// </summary>
    [HttpPost("AddNewService")]
    [EndpointSummary("เปิดเรื่องใหม่ (SR) จากสายที่รับ")]
    [EndpointDescription("""
        เพิ่มเรื่องใน `TblService` พร้อมงานแรก (`TblActivity` Line 1 "Call Inbound" สถานะปิด) ใน transaction เดียวกัน

        **Body (บังคับ)**
        - `serviceTitleId` หัวข้อเรื่อง จาก `ListOfValues/GetServiceTitle`
        - `contactId` = `id` ที่ได้จาก `Contact/AddNewContact` ของสายนี้ (ส่งตามที่ได้มา ตัวพิมพ์ใหญ่)

        **Body (ไม่บังคับใน API แต่หน้าจอควรบังคับ)** `categoryId`, `statusId`, `accountId`, `channelIncomingId`, `summary`
        ทุก id ที่ส่งต้องมีอยู่จริง (ไม่งั้น 400 ที่ field นั้น) เอาค่ามาจาก `ListOfValues`:
        `statusId` (`GetStatus`), `categoryId` (`GetCategory` ชุด `SERVICE`), `channelIncomingId`/`channelOutgoingId` (`GetChannel`),
        `organizationId` (`GetOrganization` ต้องเปิดใช้งาน), `serviceReference` (`GetReference`), `areaId` (`GetArea`),
        `levelSeverityId`/`levelPriorityId`/`levelSecretId` (`GetLevel` ตามประเภท), `accountId` (จาก `Account`)
        `ownerId` ไม่ส่ง = ผู้เรียก · `callBack`: `Y` ต้องการให้โทรกลับ, `N` ไม่ต้อง, `D` สายหลุด
        `code` ไม่ส่ง = ระบบสร้าง (`yyMMdd` ปี พ.ศ. + เลขรัน 5 หลักต่อวัน เช่น `69082500001`) ส่งเอง = ตัวเลข 11 หลัก

        **วันเปิดเรื่อง** = `contactStart` ของสาย (ทุกเรื่องจากสายเดียวกันได้เวลาเดียวกัน) ไม่ได้ใช้ `dateOpened` ของ body
        ยกเว้นสายไม่มี `contactStart` · `contactEnd` ของสายเลื่อนเป็นเวลาที่บันทึกเรื่อง
        วันที่ทุกตัวเป็นเวลาไทย `yyyy-MM-ddTHH:mm:ss` ห้ามมี `Z`/offset

        **ผลลัพธ์** 201 เรื่องที่สร้าง (`id`, `code`, …) `createdBy`/`updatedBy` มาจาก token

        **Error** 400 ข้อมูลไม่ครบหรือ id ไม่มีอยู่จริง (ดู `errors`) · 401 ไม่มี token · 409 เลขเรื่องของวันนี้เต็ม

        เอกสารเต็ม: `docs/AddNewService.md`
        """)]
    [ProducesResponseType(typeof(ServiceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddNewService(
        [FromBody] CreateServiceRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the new service."));
        }

        await ValidateLookupsAsync(request, request.ServiceTitleId, currentOrganizationId: null, cancellationToken);

        // Stored on TblService.ContactId and on the first operation (Line 1). [Required] has already
        // rejected a missing or blank value.
        var contactId = request.ContactId!.Trim();
        var serviceContactId = await CheckServiceContactAsync(nameof(request.ContactId), contactId, cancellationToken);

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var now = Now();

        // As in the legacy application (Service/Default.aspx.cs), a service opens when its call started, so
        // every service opened from one call gets the same DateOpened. The request's dateOpened is used only
        // for a call without ContactStart. AddNewContact keeps ContactStart at or before now.
        var contactStart = await _db.TblContacts
            .AsNoTracking()
            .Where(c => c.Id == contactId)
            .Select(c => c.ContactStart)
            .FirstOrDefaultAsync(cancellationToken);
        var dateOpened = contactStart ?? request.DateOpened ?? now;
        var dateClosed = ResolveDateClosed(
            await LoadStatusIsTypeAsync(request.StatusId, StatusTypes.Service, cancellationToken),
            statusSent: true,
            current: null,
            now);

        var service = new TblService
        {
            Id = GuidStringValueGenerator.NewId(),
            CategoryId = request.CategoryId,
            StatusId = request.StatusId,
            // Upper case, as the existing rows and GetServiceTitle have it (the collation is case-sensitive).
            ServiceTitleId = request.ServiceTitleId!.Trim().ToUpperInvariant(),
            // A blank owner (e.g. an unselected drop-down sends "") means the calling employee too.
            OwnerId = string.IsNullOrWhiteSpace(request.OwnerId) ? actingEmployeeId : request.OwnerId.Trim(),
            ContactId = serviceContactId,
            ChannelIncomingId = request.ChannelIncomingId,
            CallBack = request.CallBack,
            ChannelOutgoingId = request.ChannelOutgoingId,
            AccountId = request.AccountId,
            Summary = request.Summary,
            Detail = request.Detail,
            ServiceArea = request.ServiceArea,
            OrganizationId = request.OrganizationId,
            ServiceReference = request.ServiceReference,
            ServiceReferenceLink = request.ServiceReferenceLink,
            AreaId = request.AreaId,
            Remark = request.Remark,
            LevelSeverityId = request.LevelSeverityId,
            LevelPriorityId = request.LevelPriorityId,
            LevelSecretId = request.LevelSecretId,
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
            DateOpened = dateOpened,
            DateClosed = dateClosed,
            OnScene = request.OnScene,
        };

        // Inserted with SQL, written when TblService had no primary key and EF could not Add() it. It
        // has one (Id) since 2026-11-26, so this could become Add()/SaveChanges. The app lock makes
        // concurrent requests take numbers one at a time, so no two get the same code.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        // A Code sent by the caller is used as is (already checked to be 11 digits). It may repeat
        // another service's Code, since the new row always gets its own Id, so it needs no lock.
        var code = Normalize(request.Code);
        if (code is null)
        {
            await _db.Database.ExecuteSqlRawAsync(
                "EXEC sp_getapplock @Resource = 'TblService.Code', @LockMode = 'Exclusive', @LockOwner = 'Transaction'",
                cancellationToken);

            code = await NextDailyCodeAsync(_db.TblServices.Select(s => s.Code!), now, cancellationToken);
            if (code is null)
            {
                return Conflict(new MessageResponse(
                    StatusCodes.Status409Conflict,
                    "The daily limit of service codes has been reached."));
            }
        }

        service.Code = code;

        // ContactId: raw SQL skips the value converter (ApplicationDbContext.Keys.cs) and the column is text,
        // so send it in TblContact.ID form rather than as a uniqueidentifier parameter (UPDATE below too).
        await _db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO TblService (
                Id, Code, Category_ID, Status_ID, Owner_ID, Channel_Incoming_ID, Call_Back,
                Channel_Outgoing_ID, Account_ID, Summary, Detail, Service_Area, Organization_ID,
                Service_Reference, Service_Reference_Link, Area_ID, Remark, Level_Severity_ID,
                Level_Priority_ID, Level_Secret_ID, Is_Enable, Created_By, Updated_By, Created,
                Updated, Date_Opened, Date_Closed, On_Scene, ServiceTitleId, ContactId)
            VALUES (
                {service.Id}, {service.Code}, {service.CategoryId}, {service.StatusId}, {service.OwnerId},
                {service.ChannelIncomingId}, {service.CallBack}, {service.ChannelOutgoingId},
                {service.AccountId}, {service.Summary}, {service.Detail}, {service.ServiceArea},
                {service.OrganizationId}, {service.ServiceReference}, {service.ServiceReferenceLink},
                {service.AreaId}, {service.Remark}, {service.LevelSeverityId}, {service.LevelPriorityId},
                {service.LevelSecretId}, {service.IsEnable}, {service.CreatedBy}, {service.UpdatedBy},
                {service.Created}, {service.Updated}, {service.DateOpened}, {service.DateClosed},
                {service.OnScene}, {service.ServiceTitleId}, {ContactIds.Format(service.ContactId)})
            """, cancellationToken);

        // Like the legacy application, a new service starts with one finished operation (Line 1):
        // "Call Inbound" / "เริ่มให้บริการ", from the service's opening time to now, closed.
        await _db.Database.ExecuteSqlRawAsync(
            "EXEC sp_getapplock @Resource = 'TblActivity.Code', @LockMode = 'Exclusive', @LockOwner = 'Transaction'",
            cancellationToken);
        var operationCode = await NextDailyCodeAsync(_db.TblActivities.Select(a => a.Code), now, cancellationToken);
        if (operationCode is null)
        {
            return Conflict(new MessageResponse(
                StatusCodes.Status409Conflict,
                "The daily limit of operation codes has been reached."));
        }

        var closedStatusId = await _db.TblStatuses
            .Where(s => s.StatusType == StatusTypes.Activity && s.IsType == StatusIsTypes.Close && s.IsEnable == "T")
            .OrderBy(s => s.RefId == s.Id ? 0 : 1)
            .Select(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("No enabled ACTIVITY status with IsType CLOSE.");

        _db.TblActivities.Add(new TblActivity
        {
            ServiceId = service.Id,
            Line = 1,
            Code = operationCode,
            // The legacy application reads the caller's number from the first operation, and so do the reports.
            ContactId = contactId,
            CategoryId = InitialOperationCategoryId,
            StatusId = closedStatusId,
            DateOpened = dateOpened,
            DateClosed = now,
            Summary = InitialOperationSummary,
            Detail = InitialOperationDetail,
            OwnerId = actingEmployeeId,
            // Assigned to oneself, so already received (legacy rule).
            IsReceived = "T",
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        });
        await _db.SaveChangesAsync(cancellationToken);

        // As in the legacy application, the call that opened this service ends when the service is saved.
        // AddNewContact set ContactEnd to the time the call was confirmed. Only moves forward, so a second
        // service opened from the same call keeps the later time.
        await _db.TblContacts
            .Where(c => c.Id == contactId && (c.ContactEnd == null || c.ContactEnd < now))
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.ContactEnd, (DateTime?)now), cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Service {ServiceCode} ({ServiceId}) created by {ActingEmployeeId}, with operation {OperationCode}.",
            service.Code,
            service.Id,
            actingEmployeeId,
            operationCode);

        var created = await ToResponses(_db.TblServices.AsNoTracking().Where(s => s.Id == service.Id))
            .FirstAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>
    /// แก้ไขเรื่อง (<c>TblService</c>) ตาม <c>id</c> เฉพาะช่องที่ส่งมา (ดู <see cref="UpdateServiceRequest"/>)
    /// <c>Updated</c>/<c>UpdatedBy</c> มาจากเวลาปัจจุบันและ token
    /// <c>DateClosed</c> ตั้งให้เองเมื่อเปลี่ยนเป็นสถานะปิด/ยกเลิก (ดู <see cref="ResolveDateClosed"/>)
    /// ถ้าส่ง <c>StatusId</c> ที่ <c>IsType</c> เป็น <c>OPEN</c> ให้เรื่องที่ปิดไปแล้ว (<c>DateClosed</c> มีค่า)
    /// ถือเป็นการเปิดเรื่องซ้ำ: เพิ่มแถวใน <c>TblReOpenService</c> (<c>Line</c> ต่อจากแถวล่าสุดของเรื่องนั้น
    /// เริ่มที่ 1) และล้าง <c>DateClosed</c> ทั้งหมดอยู่ใน transaction เดียว
    /// เรื่องที่ปิดไปเกิน 60 นาที (<see cref="ReopenFreeWindow"/>) เปิดซ้ำได้เฉพาะบทบาทใน
    /// <see cref="LateReopenRoleNames"/> (ดูจาก claim <c>role</c> ของ token) คนอื่นได้ 403 และไม่มีอะไรถูกบันทึก
    /// </summary>
    [HttpPut("UpdateService")]
    [EndpointSummary("แก้ไขเรื่อง ปิดเรื่อง หรือเปิดเรื่องซ้ำ")]
    [EndpointDescription("""
        แก้เรื่องเฉพาะ field ที่ส่งมา

        **Query** `id` (บังคับ) = `TblService.Id` (ไม่ใช่เลขเรื่อง)

        **Body** field เดียวกับ `AddNewService`
        - ไม่ส่ง (`null`) = คงค่าเดิม · ส่ง `""` = ล้างค่า (ยกเว้น `serviceTitleId` ซึ่งล้างไม่ได้) · วันที่ล้างไม่ได้
        - `dateOpened` แก้วันเปิดเรื่องได้ · `contactId` ไม่ส่ง = คงเดิม, `""` = ล้าง
        - `organizationId` ต้องเปิดใช้งาน หรือเป็นหน่วยงานเดิมของเรื่อง

        **ปิดเรื่อง** ส่ง `statusId` ที่เป็นประเภทปิด/ยกเลิก ระบบใส่ `dateClosed` ให้เอง (รับจาก client ไม่ได้)

        **เปิดเรื่องซ้ำ** ส่ง `statusId` ประเภท `OPEN` ให้เรื่องที่ปิดแล้ว (พร้อม `reOpenComment` เหตุผล ไม่เกิน 100 ตัวอักษร)
        ระบบบันทึกประวัติลง `TblReOpenService` และล้าง `dateClosed`
        เรื่องที่ปิดไปเกิน 60 นาที เปิดซ้ำได้เฉพาะบทบาท System Admin, Supervisor หรือ Super User

        **ผลลัพธ์** 200 เรื่องหลังแก้ `updated`/`updatedBy` มาจากเวลาปัจจุบันและ token

        **Error** 400 ข้อมูลไม่ถูกต้องหรือ id ไม่มีอยู่จริง · 403 เปิดเรื่องที่ปิดเกิน 60 นาทีโดยไม่มีสิทธิ์ (ไม่มีอะไรถูกบันทึก)
        · 404 ไม่พบเรื่อง หรือเรื่องถูกปิดใช้งาน

        เอกสารเต็ม: `docs/UpdateService.md`
        """)]
    [ProducesResponseType(typeof(ServiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateService(
        [FromQuery] string? id,
        [FromBody] UpdateServiceRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the update."));
        }

        // Ids are stored in upper case and the DB collation is case-sensitive.
        var serviceId = Normalize(id)?.ToUpperInvariant();
        if (serviceId is null)
        {
            ModelState.AddModelError(nameof(id), "An id is required.");
            return ValidationProblem(ModelState);
        }

        // Read before the locked read below, which needs valid input first. A missing service is reported there.
        var currentOrganizationId = await _db.TblServices.AsNoTracking()
            .Where(s => s.Id == serviceId)
            .Select(s => s.OrganizationId)
            .FirstOrDefaultAsync(cancellationToken);
        await ValidateLookupsAsync(request, request.ServiceTitleId, currentOrganizationId, cancellationToken);

        // null keeps the current call, "" clears it, anything else must be an existing TblContact.Id.
        var requestContactId = Normalize(request.ContactId);
        Guid? newContactId = null;
        if (requestContactId is not null)
        {
            newContactId = await CheckServiceContactAsync(nameof(request.ContactId), requestContactId, cancellationToken);
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var now = Now();

        // UPDLOCK holds the row until commit, so two updates of the same service run one after the
        // other: neither overwrites the other's read, and two reopenings cannot take the same Line.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var current = await _db.TblServices
            .FromSql($"SELECT * FROM TblService WITH (UPDLOCK, HOLDLOCK) WHERE Id = {serviceId} AND Is_Enable = 'T'")
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
        if (current is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลเรื่อง"));
        }

        var updated = new TblService
        {
            Id = current.Id,
            Code = current.Code,
            CategoryId = Merge(request.CategoryId, current.CategoryId),
            StatusId = Merge(request.StatusId, current.StatusId),
            // NOT NULL, so a blank value keeps the current one instead of clearing it.
            ServiceTitleId = string.IsNullOrWhiteSpace(request.ServiceTitleId)
                ? current.ServiceTitleId
                : request.ServiceTitleId.Trim().ToUpperInvariant(),
            OwnerId = Merge(request.OwnerId, current.OwnerId),
            ContactId = request.ContactId is null ? current.ContactId : newContactId,
            ChannelIncomingId = Merge(request.ChannelIncomingId, current.ChannelIncomingId),
            CallBack = Merge(request.CallBack, current.CallBack),
            ChannelOutgoingId = Merge(request.ChannelOutgoingId, current.ChannelOutgoingId),
            AccountId = Merge(request.AccountId, current.AccountId),
            Summary = Merge(request.Summary, current.Summary),
            Detail = Merge(request.Detail, current.Detail),
            ServiceArea = Merge(request.ServiceArea, current.ServiceArea),
            OrganizationId = Merge(request.OrganizationId, current.OrganizationId),
            ServiceReference = Merge(request.ServiceReference, current.ServiceReference),
            ServiceReferenceLink = Merge(request.ServiceReferenceLink, current.ServiceReferenceLink),
            AreaId = Merge(request.AreaId, current.AreaId),
            Remark = Merge(request.Remark, current.Remark),
            LevelSeverityId = Merge(request.LevelSeverityId, current.LevelSeverityId),
            LevelPriorityId = Merge(request.LevelPriorityId, current.LevelPriorityId),
            LevelSecretId = Merge(request.LevelSecretId, current.LevelSecretId),
            DateOpened = request.DateOpened ?? current.DateOpened,
            OnScene = request.OnScene ?? current.OnScene,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        updated.DateClosed = ResolveDateClosed(
            await LoadStatusIsTypeAsync(updated.StatusId, StatusTypes.Service, cancellationToken),
            statusSent: !string.IsNullOrWhiteSpace(request.StatusId),
            current.DateClosed,
            now);

        // An OPEN status sent for a closed service is a reopening: log it (ResolveDateClosed has
        // already cleared DateClosed).
        var reopening = current.DateClosed is not null && updated.DateClosed is null;
        if (reopening)
        {
            // Closed more than 60 minutes ago: only the privileged roles may reopen. Returning here
            // disposes the transaction without a commit, so nothing is written.
            if (now - current.DateClosed!.Value > ReopenFreeWindow && !await CanReopenLateAsync(cancellationToken))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new MessageResponse(
                    StatusCodes.Status403Forbidden,
                    "เรื่องนี้ปิดไปเกิน 60 นาทีแล้ว เฉพาะ System Admin, Supervisor หรือ Super User เท่านั้นที่เปิดเรื่องซ้ำได้"));
            }

            var lastLine = await _db.TblReOpenServices
                .Where(r => r.ServiceId == serviceId)
                .MaxAsync(r => (int?)r.Line, cancellationToken);

            _db.TblReOpenServices.Add(new TblReOpenService
            {
                ServiceId = serviceId,
                Line = (lastLine ?? 0) + 1,
                ReOpenComment = request.ReOpenComment?.Trim() ?? string.Empty,
                Closed = current.DateClosed!.Value,
                // TblService does not record who closed it; the last update before this one is the
                // closest there is.
                ClosedBy = current.UpdatedBy,
                ReOpened = now,
                ReOpenedBy = actingEmployeeId,
            });
            await _db.SaveChangesAsync(cancellationToken);
        }

        // Written with SQL from when TblService had no primary key and EF could not update it. It has
        // one (Id) since 2026-11-26, so this could become a tracked update.
        await _db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE TblService SET
                Category_ID = {updated.CategoryId}, Status_ID = {updated.StatusId},
                ServiceTitleId = {updated.ServiceTitleId}, Owner_ID = {updated.OwnerId},
                ContactId = {ContactIds.Format(updated.ContactId)},
                Channel_Incoming_ID = {updated.ChannelIncomingId}, Call_Back = {updated.CallBack},
                Channel_Outgoing_ID = {updated.ChannelOutgoingId}, Account_ID = {updated.AccountId},
                Summary = {updated.Summary}, Detail = {updated.Detail}, Service_Area = {updated.ServiceArea},
                Organization_ID = {updated.OrganizationId}, Service_Reference = {updated.ServiceReference},
                Service_Reference_Link = {updated.ServiceReferenceLink}, Area_ID = {updated.AreaId},
                Remark = {updated.Remark}, Level_Severity_ID = {updated.LevelSeverityId},
                Level_Priority_ID = {updated.LevelPriorityId}, Level_Secret_ID = {updated.LevelSecretId},
                Date_Opened = {updated.DateOpened}, Date_Closed = {updated.DateClosed},
                On_Scene = {updated.OnScene}, Updated = {updated.Updated}, Updated_By = {updated.UpdatedBy}
            WHERE Id = {serviceId}
            """, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Service {ServiceCode} ({ServiceId}) updated by {ActingEmployeeId}; reopened: {Reopened}.",
            current.Code,
            serviceId,
            actingEmployeeId,
            reopening);

        // Closing or reopening moves the service's operations still waiting for receipt out of or
        // back into their owners' inboxes (the inbox lists open services only).
        if ((current.DateClosed is null) != (updated.DateClosed is null))
        {
            var waitingOwners = await _db.TblActivities
                .Where(a => a.ServiceId == serviceId && a.IsEnable == "T" && a.IsReceived == "F" && a.OwnerId != null)
                .Select(a => a.OwnerId)
                .Distinct()
                .ToArrayAsync(cancellationToken);
            NotifyInbox(InboxSignalReasons.Updated, serviceId, waitingOwners);
        }

        var result = await ToResponses(_db.TblServices.AsNoTracking().Where(s => s.Id == serviceId))
            .FirstAsync(cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// ยกเลิกเรื่องหลายเรื่องจากเลขเรื่อง: ตั้งสถานะเป็น "ทำซ้ำ" (<see cref="DuplicateStatusId"/>) ตามระบบเดิม
    /// (<c>ServiceRepo.cancelListCase</c>) และตั้ง <c>DateClosed</c> ให้ด้วย ต่างจากระบบเดิมที่ยกเลิกเรื่องที่ปิดแล้วได้
    /// และยกเลิกทุกเรื่องที่เลขซ้ำกัน ที่นี่ข้ามทั้งสองกรณี ไม่เพิ่มงาน (<c>TblActivity</c>) เหมือนระบบเดิม
    /// </summary>
    [HttpPost("CancelServices")]
    [RequirePage(PageCodes.CancelCase, AlwaysEnforce = true)]
    [EndpointSummary("ยกเลิกเคสหลายเรื่องจากเลขเรื่อง")]
    [EndpointDescription("""
        ตั้งสถานะเรื่องเป็น "ทำซ้ำ" (อยู่ในกลุ่มยกเลิก) พร้อมวันปิดเรื่อง เรื่องจะหายจากหน้าแรกและรายการรับ
        เปิดกลับได้ด้วย `UpdateService` (กฎเปิดเรื่องซ้ำเดิม)

        **Body** `codes` (บังคับ) เลขเรื่อง 1–100 เลข เลขว่างและเลขที่ซ้ำกันในรายการถูกตัดออก

        **ผลลัพธ์** 200 ทุกเลขที่ส่งมาอยู่ในรายการใดรายการหนึ่ง
        - `cancelledCodes` ยกเลิกแล้ว
        - `notFoundCodes` ไม่พบเรื่อง หรือเรื่องถูกลบ
        - `skippedCodes` ไม่ได้ยกเลิก พร้อม `reason` ที่แสดงผู้ใช้ได้: เรื่องปิดหรือยกเลิกไปแล้ว
          หรือมีเรื่องที่ยังเปิดอยู่มากกว่า 1 เรื่องใช้เลขเดียวกัน (ให้ยกเลิกจากหน้าเรื่อง)

        **Error** 400 ไม่มีเลข หรือเกิน 100 เลข · 409 สถานะ "ทำซ้ำ" ในฐานข้อมูลยังไม่ใช่ประเภทยกเลิก
        (ยังไม่ได้รัน `docs/sql/patch-role-permission.sql`) ไม่มีอะไรถูกบันทึก

        เอกสารเต็ม: `docs/Permission.md`
        """)]
    [ProducesResponseType(typeof(CancelServicesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelServices(
        [FromBody] CancelServicesRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the update."));
        }

        var codes = request.Codes!.Select(Normalize).OfType<string>().Distinct().ToList();
        if (codes.Count is 0 or > MaxCancelCodes)
        {
            ModelState.AddModelError(nameof(request.Codes), $"Send 1 to {MaxCancelCodes} service codes.");
            return ValidationProblem(ModelState);
        }

        // With any other type the services would get a DateClosed and still count as open.
        var duplicateIsType = await LoadStatusIsTypeAsync(DuplicateStatusId, StatusTypes.Service, cancellationToken);
        if (duplicateIsType != StatusIsTypes.Cancel)
        {
            _logger.LogError(
                "CancelServices: status {StatusId} is {IsType}, not CANCEL. Run docs/sql/patch-role-permission.sql.",
                DuplicateStatusId,
                duplicateIsType ?? "missing");
            return Conflict(new MessageResponse(
                StatusCodes.Status409Conflict,
                "ยังยกเลิกเคสไม่ได้ เพราะสถานะ \"ทำซ้ำ\" ยังไม่ได้ตั้งเป็นประเภทยกเลิก กรุณาแจ้งผู้ดูแลระบบ"));
        }

        var services = (await _db.TblServices.AsNoTracking()
                .Where(s => codes.Contains(s.Code!) && s.IsEnable == "T")
                .Select(s => new
                {
                    s.Id,
                    s.Code,
                    IsType = _db.TblStatuses.Where(t => t.Id == s.StatusId).Select(t => t.IsType).FirstOrDefault(),
                })
                .ToListAsync(cancellationToken))
            .ToLookup(s => s.Code);

        var response = new CancelServicesResponse();
        var toCancel = new List<(string Code, string Id)>();
        foreach (var code in codes)
        {
            // Code is not unique: some codes belong to two or three different services.
            var open = services[code].Where(s => !StatusIsTypes.IsFinished(s.IsType)).ToList();
            if (!services[code].Any())
            {
                response.NotFoundCodes.Add(code);
            }
            else if (open.Count == 1)
            {
                toCancel.Add((code, open[0].Id));
            }
            else
            {
                Skip(code, open.Count == 0
                    ? CancelSkippedFinished
                    : $"มีเรื่องที่ยังเปิดอยู่ {open.Count} เรื่องใช้เลขนี้ กรุณายกเลิกจากหน้าเรื่อง");
            }
        }

        var now = Now();
        var cancelledIds = new List<string>();
        ILookup<string, string?> waitingOwners;
        await using (var transaction = await _db.Database.BeginTransactionAsync(cancellationToken))
        {
            // In id order, so two requests with the same services cannot wait for each other's rows.
            foreach (var (code, id) in toCancel.OrderBy(s => s.Id, StringComparer.Ordinal))
            {
                // The status is checked again in the UPDATE: someone may have closed the service since the read.
                var updated = await _db.TblServices
                    .Where(s => s.Id == id && s.IsEnable == "T"
                        && !_db.TblStatuses.Any(t => t.Id == s.StatusId
                            && (t.IsType == StatusIsTypes.Close || t.IsType == StatusIsTypes.Cancel)))
                    .ExecuteUpdateAsync(
                        set => set
                            .SetProperty(s => s.StatusId, DuplicateStatusId)
                            .SetProperty(s => s.DateClosed, s => s.DateClosed ?? now)
                            .SetProperty(s => s.Updated, now)
                            .SetProperty(s => s.UpdatedBy, actingEmployeeId),
                        cancellationToken);
                if (updated == 0)
                {
                    Skip(code, CancelSkippedFinished);
                    continue;
                }

                cancelledIds.Add(id);
                response.CancelledCodes.Add(code);
            }

            // The inbox lists open services only, so their operations still waiting for receipt leave it.
            waitingOwners = (await _db.TblActivities.AsNoTracking()
                    .Where(a => cancelledIds.Contains(a.ServiceId!)
                        && a.IsEnable == "T" && a.IsReceived == "F" && a.OwnerId != null)
                    .Select(a => new { a.ServiceId, a.OwnerId })
                    .Distinct()
                    .ToListAsync(cancellationToken))
                .ToLookup(a => a.ServiceId!, a => a.OwnerId);

            await transaction.CommitAsync(cancellationToken);
        }

        foreach (var service in waitingOwners)
        {
            NotifyInbox(InboxSignalReasons.Updated, service.Key, service.ToArray());
        }

        _logger.LogInformation(
            "{Count} services cancelled by {ActingEmployeeId}: {Codes}.",
            response.CancelledCodes.Count,
            actingEmployeeId,
            string.Join(", ", response.CancelledCodes));

        response.Message = response.CancelledCodes.Count == 0
            ? "ไม่มีเรื่องที่ยกเลิกได้"
            : $"ปรับปรุงข้อมูลเรียบร้อยแล้ว จำนวน {response.CancelledCodes.Count} เคส";
        return Ok(response);

        void Skip(string code, string reason) =>
            response.SkippedCodes.Add(new SkippedServiceResponse { Code = code, Reason = reason });
    }

    /// <summary>
    /// บทบาทของผู้เรียก (claim <c>role</c> = <c>TblEmployee.RoleId</c> ตอน login) เป็นบทบาทที่เปิดใช้งานและอยู่ใน
    /// <see cref="LateReopenRoleNames"/> หรือไม่ ไม่มี claim = ไม่ได้ เปลี่ยนบทบาทหลัง login มีผลเมื่อ login ใหม่
    /// </summary>
    private async Task<bool> CanReopenLateAsync(CancellationToken cancellationToken)
    {
        var roleId = User.FindFirst(AuthClaimTypes.Role)?.Value;
        if (string.IsNullOrWhiteSpace(roleId))
        {
            return false;
        }

        return await _db.TblRoles
            .AsNoTracking()
            .AnyAsync(r => r.Id == roleId && r.IsEnable == "T" && LateReopenRoleNames.Contains(r.NameEn), cancellationToken);
    }

    /// <summary>
    /// รายการงาน (การดำเนินการ, <c>TblActivity</c>) ที่เปิดใช้งานของเรื่อง <c>serviceId</c> เรียงตาม <c>Line</c>
    /// พร้อมชื่อสถานะ ประเภท ผู้รับผิดชอบ เบอร์ที่รับสาย และผู้บันทึก/ผู้แก้ไข ไม่รวมไฟล์แนบ
    /// </summary>
    [HttpGet("GetServiceOperations")]
    [EndpointSummary("รายการงาน (การดำเนินการ) ของเรื่อง")]
    [EndpointDescription("""
        คืนงาน (`TblActivity`) ที่เปิดใช้งานของเรื่อง เรียงตามลำดับ (`line`) งานที่ลบแล้วไม่แสดง ไม่รวมไฟล์แนบ

        **Query** `serviceId` (บังคับ) = `TblService.Id`

        **ผลลัพธ์** 200 รายการงาน แต่ละแถวมีชื่อสถานะและประเภทสถานะ (`statusIsType`), ชื่อประเภท, ผู้รับผิดชอบ (`ownerName`),
        เบอร์ของสาย (`contactDetail`), ผู้บันทึก/ผู้แก้ไข และ `isReceivedText` (`รับงานแล้ว` / `รอการตอบรับ` /
        ว่างเมื่อผู้รับเป็นคนบันทึกเอง)

        **Error** 400 ไม่ได้ส่ง `serviceId` · 404 ไม่พบเรื่อง หรือเรื่องถูกปิดใช้งาน

        เอกสารเต็ม: `docs/GetServiceOperations.md`
        """)]
    [ProducesResponseType(typeof(List<ServiceOperationListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetServiceOperations(
        [FromQuery] string? serviceId,
        CancellationToken cancellationToken)
    {
        // Ids are stored in upper case and the DB collation is case-sensitive.
        var id = Normalize(serviceId)?.ToUpperInvariant();
        if (id is null)
        {
            ModelState.AddModelError(nameof(serviceId), "A serviceId is required.");
            return ValidationProblem(ModelState);
        }

        if (!await _db.TblServices.AnyAsync(s => s.Id == id && s.IsEnable == "T", cancellationToken))
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลเรื่อง"));
        }

        // No FK constraints on these ids, hence the subqueries. Attachment is left out of the projection.
        var rows = await (
            from a in _db.TblActivities.AsNoTracking()
            where a.ServiceId == id && a.IsEnable == "T"
            orderby a.Line
            select new
            {
                a.Id, a.ServiceId, a.Line, a.Code, a.ContactId, a.CategoryId, a.StatusId,
                a.DateOpened, a.DateClosed, a.Summary, a.Detail, a.OwnerId, a.GroupId,
                a.IsReceived, a.IsEnable, a.Created, a.CreatedBy, a.Updated, a.UpdatedBy,
                Status = _db.TblStatuses
                    .Where(s => s.Id == a.StatusId)
                    .Select(s => new { s.NameTh, s.IsType })
                    .FirstOrDefault(),
                CategoryNameTh = _db.TblCategories
                    .Where(c => c.Id == a.CategoryId)
                    .Select(c => c.NameTh)
                    .FirstOrDefault(),
                ContactDetail = _db.TblContacts
                    .Where(c => c.Id == a.ContactId)
                    .Select(c => c.ContactDetail)
                    .FirstOrDefault(),
                Owner = _db.TblEmployees
                    .Where(e => e.Id == a.OwnerId)
                    .Select(e => new { e.SalutationTh, e.FirstnameTh, e.LastnameTh })
                    .FirstOrDefault(),
                Creator = _db.TblEmployees
                    .Where(e => e.Id == a.CreatedBy)
                    .Select(e => new { e.SalutationTh, e.FirstnameTh, e.LastnameTh })
                    .FirstOrDefault(),
                Updater = _db.TblEmployees
                    .Where(e => e.Id == a.UpdatedBy)
                    .Select(e => new { e.SalutationTh, e.FirstnameTh, e.LastnameTh })
                    .FirstOrDefault(),
            }).ToListAsync(cancellationToken);

        var result = rows.Select(r => new ServiceOperationListItemResponse
        {
            Id = r.Id,
            ServiceId = r.ServiceId,
            Line = r.Line,
            Code = r.Code,
            ContactId = r.ContactId,
            CategoryId = r.CategoryId,
            StatusId = r.StatusId,
            DateOpened = r.DateOpened,
            DateClosed = r.DateClosed,
            Summary = r.Summary,
            Detail = r.Detail,
            OwnerId = r.OwnerId,
            GroupId = r.GroupId,
            IsReceived = r.IsReceived,
            IsEnable = r.IsEnable,
            Created = r.Created,
            CreatedBy = r.CreatedBy,
            Updated = r.Updated,
            UpdatedBy = r.UpdatedBy,
            StatusNameTh = r.Status?.NameTh,
            StatusIsType = r.Status?.IsType,
            CategoryNameTh = r.CategoryNameTh,
            ContactDetail = r.ContactDetail,
            OwnerName = r.Owner is { } o ? BuildFullName(o.SalutationTh, o.FirstnameTh, o.LastnameTh) : null,
            CreatedByName = r.Creator is { } c ? BuildFullName(c.SalutationTh, c.FirstnameTh, c.LastnameTh) : null,
            UpdatedByName = r.Updater is { } u ? BuildFullName(u.SalutationTh, u.FirstnameTh, u.LastnameTh) : null,
            // Legacy display: blank when the owner created the operation themselves.
            IsReceivedText = r.OwnerId == r.CreatedBy ? string.Empty
                : r.IsReceived == "T" ? ReceivedText : WaitingForReceiptText,
        }).ToList();

        return Ok(result);
    }

    private const string ReceivedText = "รับงานแล้ว";

    private const string WaitingForReceiptText = "รอการตอบรับ";

    /// <summary>
    /// รับงาน: เปลี่ยนงาน (<c>TblActivity</c>) ที่เปิดใช้งานของเรื่อง <c>id</c> ซึ่งมอบให้พนักงานที่เรียก
    /// และยังรอการตอบรับ (<c>IsReceived = F</c>) เป็นรับงานแล้ว (<c>T</c>) ตามระบบเดิมที่ทำตอนผู้รับเปิดดูเรื่อง
    /// ให้ frontend เรียกเมื่อเปิดหน้ารายละเอียดเรื่อง เรียกซ้ำได้ (ครั้งต่อไปได้ 0) ไม่เปลี่ยน <c>Updated</c>/<c>UpdatedBy</c>
    /// </summary>
    [HttpPost("ReceiveService")]
    [EndpointSummary("รับงาน: เอาเรื่องออกจากรายการรับของฉัน")]
    [EndpointDescription("""
        เปลี่ยนงานของเรื่องนี้ที่มอบให้ผู้เรียกและยังรอการตอบรับ (`IsReceived = F`) เป็นรับงานแล้ว (`T`)
        ตามระบบเดิมที่รับงานตอนผู้รับเปิดดูเรื่อง ให้ frontend เรียกทุกครั้งที่เปิดหน้ารายละเอียดเรื่อง
        เรียกซ้ำได้ ไม่มีงานรอรับก็ไม่ error ไม่เปลี่ยน `updated`/`updatedBy`

        **Query** `id` (บังคับ) = `TblService.Id`

        **ผลลัพธ์** 200 `{ serviceId, receivedCount }` (`receivedCount` = จำนวนงานที่รับในครั้งนี้ 0 = ไม่มีงานรอรับ)
        ถ้ามากกว่า 0 แท็บอื่นของผู้เรียกจะได้ event `received` ทาง `Home/InboxStream`

        **Error** 400 ไม่ได้ส่ง `id` · 404 ไม่พบเรื่อง หรือเรื่องถูกปิดใช้งาน

        เอกสารเต็ม: `docs/ReceiveService.md`
        """)]
    [ProducesResponseType(typeof(ReceiveServiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReceiveService(
        [FromQuery] string? id,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot identify the employee."));
        }

        // Ids are stored in upper case and the DB collation is case-sensitive.
        var serviceId = Normalize(id)?.ToUpperInvariant();
        if (serviceId is null)
        {
            ModelState.AddModelError(nameof(id), "An id is required.");
            return ValidationProblem(ModelState);
        }

        if (!await _db.TblServices.AnyAsync(s => s.Id == serviceId && s.IsEnable == "T", cancellationToken))
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลเรื่อง"));
        }

        var receivedCount = await _db.TblActivities
            .Where(a => a.ServiceId == serviceId
                && a.OwnerId == actingEmployeeId
                && a.IsReceived == "F"
                && a.IsEnable == "T")
            .ExecuteUpdateAsync(setters => setters.SetProperty(a => a.IsReceived, "T"), cancellationToken);

        if (receivedCount > 0)
        {
            _logger.LogInformation(
                "{ReceivedCount} operation(s) of service {ServiceId} received by {ActingEmployeeId}.",
                receivedCount,
                serviceId,
                actingEmployeeId);

            // The employee's other tabs still list the service in their inbox until they reload.
            NotifyInbox(InboxSignalReasons.Received, serviceId, actingEmployeeId);
        }

        return Ok(new ReceiveServiceResponse { ServiceId = serviceId, ReceivedCount = receivedCount });
    }

    /// <summary>
    /// เพิ่มงาน (การดำเนินการ) ของเรื่องลงใน <c>TblActivity</c> แล้วคืนแถวนั้นกลับไป
    /// <c>Line</c> ต่อจากงานล่าสุดของเรื่องเดียวกัน (งานแรกได้ 1) ส่วน <c>Code</c> ใช้รูปแบบเดียวกับ
    /// <see cref="AddNewService"/>: <c>yyMMdd</c> ปี พ.ศ. ตามด้วยเลขรัน 5 หลักที่เริ่มนับใหม่ทุกวัน
    /// (นับแยกจากเลขของ <c>TblService</c>) <c>IsEnable</c> เป็น <c>T</c> เสมอ ส่วน
    /// <c>CreatedBy</c>/<c>UpdatedBy</c> มาจาก token <c>ContactId</c> บังคับและต้องมีอยู่ใน <c>TblContact</c>
    /// (ระบบเดิมใส่ให้จาก session แต่ API ไม่มี session)
    /// </summary>
    [HttpPost("AddNewServiceOperations")]
    [EndpointSummary("เพิ่มงาน (การดำเนินการ) ให้เรื่อง หรือโอนงานให้คนอื่น")]
    [EndpointDescription("""
        เพิ่มงาน 1 รายการใน `TblActivity` ของเรื่องที่มีอยู่ ระบบใส่ `line` (ต่อจากงานล่าสุด) และ `code`
        (`yyMMdd` ปี พ.ศ. + เลขรัน 5 หลักต่อวัน แยกจากเลขเรื่อง) ให้เอง

        **Body**
        - `serviceId` (บังคับ) = `TblService.Id` ไม่ใช่เลขเรื่อง
        - `statusId` (บังคับ) สถานะของงาน จาก `ListOfValues/GetStatusByStatusTypeActivity` (ห้ามใช้สถานะของเรื่อง)
        - `summary` (บังคับ) หัวข้องาน · `detail` รายละเอียด
        - `contactId` (บังคับ) = `id` จาก `Contact/AddNewContact` รายงานใช้หาเบอร์ผู้ติดต่อ
        - `categoryId` ประเภทงาน ชุด `ACTIVITY` จาก `ListOfValues/GetCategory` (ตอนนี้ต้องส่ง เพราะยังไม่มีค่าเริ่มต้น)
        - `groupId` จาก `ListOfValues/GetEmployeeGroup` · `ownerId` ผู้รับ จาก `ListOfValues/GetEmployeeByGroup` ไม่ส่ง = ผู้เรียก
        - `dateOpened` เวลาเริ่ม เวลาไทยไม่มี `Z` ไม่ส่ง = เวลาที่บันทึก

        มอบให้คนอื่น = โอนงาน (`isReceived = F`) เรื่องจะเข้ารายการรับของผู้รับเมื่อสถานะงานเป็นประเภทปิด และผู้รับได้ event ทาง
        `Home/InboxStream` · สถานะประเภทปิด/ยกเลิก ระบบใส่ `dateClosed` ให้เอง · กดซ้ำ = บันทึกซ้ำ

        **ผลลัพธ์** 201 งานที่บันทึก

        **Error** 400 ข้อมูลไม่ครบหรือ id ไม่มีอยู่จริง · 404 ไม่พบเรื่อง · 409 เลขงานของวันนี้เต็ม

        เอกสารเต็ม: `docs/AddNewServiceOperations.md`
        """)]
    [ProducesResponseType(typeof(ServiceOperationResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddNewServiceOperations(
        [FromBody] CreateServiceOperationRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the new operation."));
        }

        // Ids are stored in upper case and the DB collation is case-sensitive.
        var serviceId = request.ServiceId!.Trim().ToUpperInvariant();
        if (!await _db.TblServices.AnyAsync(s => s.Id == serviceId && s.IsEnable == "T", cancellationToken))
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลเรื่อง"));
        }

        // An operation's category is an ACTIVITY category; none sent = the default one.
        var categoryId = Normalize(request.CategoryId);
        if (categoryId is null)
        {
            categoryId = await ActivityCategories()
                .Where(c => c.IsDefault == "T")
                .OrderBy(c => c.NameTh)
                .Select(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (categoryId is null)
            {
                // TblActivity.CategoryId is NOT NULL.
                ModelState.AddModelError(nameof(request.CategoryId), "No default ACTIVITY category; send a CategoryId.");
            }
        }
        else
        {
            await CheckActivityCategoryAsync(nameof(request.CategoryId), categoryId, cancellationToken);
        }

        var statusId = request.StatusId!.Trim();
        if (!await _db.TblStatuses.AnyAsync(
                s => s.Id == statusId && s.StatusType == StatusTypes.Activity, cancellationToken))
        {
            ModelState.AddModelError(nameof(request.StatusId), $"No ACTIVITY TblStatus row with Id '{statusId}'.");
        }

        var ownerId = Normalize(request.OwnerId) ?? actingEmployeeId;
        if (!await _db.TblEmployees.AnyAsync(e => e.Id == ownerId, cancellationToken))
        {
            ModelState.AddModelError(nameof(request.OwnerId), $"No row with Id '{ownerId}'.");
        }

        // Required: the legacy application filled it from the session (ContactIDNow), which the API does not
        // have. [Required] has already rejected a missing or blank value.
        var contactId = request.ContactId!.Trim();
        await CheckContactAsync(nameof(request.ContactId), contactId, cancellationToken);

        if (string.IsNullOrWhiteSpace(request.Summary))
        {
            ModelState.AddModelError(nameof(request.Summary), "The Summary field is required.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var now = Now();

        // The app lock makes concurrent requests take codes and lines one at a time, so no two
        // operations get the same Code, or the same Line within a service.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await _db.Database.ExecuteSqlRawAsync(
            "EXEC sp_getapplock @Resource = 'TblActivity.Code', @LockMode = 'Exclusive', @LockOwner = 'Transaction'",
            cancellationToken);

        var code = await NextDailyCodeAsync(_db.TblActivities.Select(a => a.Code), now, cancellationToken);
        if (code is null)
        {
            return Conflict(new MessageResponse(
                StatusCodes.Status409Conflict,
                "The daily limit of operation codes has been reached."));
        }

        var lastLine = await _db.TblActivities
            .Where(a => a.ServiceId == serviceId)
            .MaxAsync(a => (int?)a.Line, cancellationToken);

        var activity = new TblActivity
        {
            ServiceId = serviceId,
            Line = (lastLine ?? 0) + 1,
            Code = code,
            ContactId = contactId,
            CategoryId = categoryId!,
            StatusId = statusId,
            DateOpened = request.DateOpened ?? now,
            DateClosed = ResolveDateClosed(
                await LoadStatusIsTypeAsync(statusId, StatusTypes.Activity, cancellationToken),
                statusSent: true,
                current: null,
                now),
            Summary = request.Summary!.Trim(),
            Detail = request.Detail,
            OwnerId = ownerId,
            GroupId = Normalize(request.GroupId),
            // As in the legacy application: an operation assigned to oneself is already received.
            IsReceived = ownerId == actingEmployeeId ? "T" : "F",
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };
        _db.TblActivities.Add(activity);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Operation {OperationCode} (service {ServiceId}, line {Line}) created by {ActingEmployeeId}.",
            activity.Code,
            activity.ServiceId,
            activity.Line,
            actingEmployeeId);

        // Sent to someone else, so it waits in their inbox.
        if (activity.IsReceived == "F")
        {
            NotifyInbox(InboxSignalReasons.Assigned, activity.ServiceId, activity.OwnerId);
        }

        return StatusCode(StatusCodes.Status201Created, ToOperationResponse(activity));
    }

    /// <summary>
    /// แก้ไขงาน (<c>TblActivity</c>) ตาม <c>id</c> (<c>TblActivity.Id</c>) เฉพาะช่องที่ส่งมา
    /// (ดู <see cref="UpdateServiceOperationRequest"/>) <c>ServiceId</c>, <c>Line</c> และ <c>Code</c> แก้ไม่ได้
    /// <c>Updated</c>/<c>UpdatedBy</c> มาจากเวลาปัจจุบันและ token
    /// </summary>
    [HttpPut("UpdateServiceOperations")]
    [EndpointSummary("แก้ไขงาน (การดำเนินการ) 1 รายการ")]
    [EndpointDescription("""
        แก้งานเฉพาะ field ที่ส่งมา (ไม่ส่ง = คงเดิม) แก้ `serviceId`, `line`, `code` ไม่ได้

        **Query** `id` (บังคับ) = `id` ของงาน (GUID จาก `GetServiceOperations`)

        **Body** `statusId`, `summary`, `detail`, `categoryId`, `contactId`, `ownerId`, `groupId`, `dateOpened`
        กติกาของค่าเหมือน `AddNewServiceOperations` เปลี่ยนเป็นสถานะประเภทปิด/ยกเลิก ระบบใส่ `dateClosed` ให้เอง
        เปลี่ยนผู้รับหรือสถานะจะแจ้งรายการรับของผู้ที่เกี่ยวข้องทาง `Home/InboxStream`

        **ผลลัพธ์** 200 งานหลังแก้ `updated`/`updatedBy` มาจากเวลาปัจจุบันและ token

        **Error** 400 `id` ไม่ใช่ GUID หรือข้อมูลไม่ถูกต้อง · 404 ไม่พบงาน หรือถูกลบไปแล้ว

        เอกสารเต็ม: `docs/UpdateServiceOperations.md`
        """)]
    [ProducesResponseType(typeof(ServiceOperationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateServiceOperations(
        [FromQuery] string? id,
        [FromBody] UpdateServiceOperationRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the update."));
        }

        // TblActivity.Id is a uniqueidentifier, so parse it (any case, with or without dashes).
        if (!Guid.TryParse(Normalize(id), out var operationId))
        {
            ModelState.AddModelError(nameof(id), "A valid operation id (GUID) is required.");
            return ValidationProblem(ModelState);
        }

        var activity = await _db.TblActivities
            .FirstOrDefaultAsync(a => a.Id == operationId && a.IsEnable == "T", cancellationToken);
        if (activity is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลการดำเนินการ"));
        }

        var statusId = Normalize(request.StatusId);
        if (statusId is not null && !await _db.TblStatuses.AnyAsync(
                s => s.Id == statusId && s.StatusType == StatusTypes.Activity, cancellationToken))
        {
            ModelState.AddModelError(nameof(request.StatusId), $"No ACTIVITY TblStatus row with Id '{statusId}'.");
        }

        var categoryId = Normalize(request.CategoryId);
        if (categoryId is not null)
        {
            await CheckActivityCategoryAsync(nameof(request.CategoryId), categoryId, cancellationToken);
        }

        var ownerId = Normalize(request.OwnerId);
        if (ownerId is not null && !await _db.TblEmployees.AnyAsync(e => e.Id == ownerId, cancellationToken))
        {
            ModelState.AddModelError(nameof(request.OwnerId), $"No row with Id '{ownerId}'.");
        }

        var contactId = Normalize(request.ContactId);
        if (contactId is not null)
        {
            await CheckContactAsync(nameof(request.ContactId), contactId, cancellationToken);
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        // Kept to tell, after saving, whose inbox the change may touch.
        var previousOwnerId = activity.OwnerId;
        var previousStatusId = activity.StatusId;

        // NOT NULL columns: a blank value keeps the current one instead of clearing it.
        activity.StatusId = statusId ?? activity.StatusId;
        activity.CategoryId = categoryId ?? activity.CategoryId;
        activity.Summary = Normalize(request.Summary) ?? activity.Summary;
        // Nullable columns: null keeps, blank clears.
        activity.Detail = request.Detail is null ? activity.Detail : string.IsNullOrWhiteSpace(request.Detail) ? null : request.Detail;
        // Required when an operation is created, so a blank value keeps it instead of clearing it.
        activity.ContactId = contactId ?? activity.ContactId;
        var newOwnerId = Merge(request.OwnerId, activity.OwnerId);
        if (newOwnerId != activity.OwnerId)
        {
            // As in the legacy application: a new owner has not received the operation yet.
            activity.IsReceived = "F";
        }

        activity.OwnerId = newOwnerId;
        activity.GroupId = Merge(request.GroupId, activity.GroupId);
        activity.DateOpened = request.DateOpened ?? activity.DateOpened;
        var now = Now();
        activity.DateClosed = ResolveDateClosed(
            await LoadStatusIsTypeAsync(activity.StatusId, StatusTypes.Activity, cancellationToken),
            statusSent: statusId is not null,
            activity.DateClosed,
            now);
        activity.Updated = now;
        activity.UpdatedBy = actingEmployeeId;

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Operation {OperationCode} ({OperationId}, service {ServiceId}) updated by {ActingEmployeeId}.",
            activity.Code,
            activity.Id,
            activity.ServiceId,
            actingEmployeeId);

        // A new owner moves the operation from one inbox to another; a status change can move a
        // waiting operation in or out of its owner's inbox (the inbox lists CLOSE operations only).
        if (activity.OwnerId != previousOwnerId)
        {
            NotifyInbox(InboxSignalReasons.Updated, activity.ServiceId, previousOwnerId, activity.OwnerId);
        }
        else if (activity.StatusId != previousStatusId && activity.IsReceived == "F")
        {
            NotifyInbox(InboxSignalReasons.Updated, activity.ServiceId, activity.OwnerId);
        }

        return Ok(ToOperationResponse(activity));
    }

    /// <summary>
    /// ลบงาน (<c>TblActivity</c>) ตาม <c>id</c> (<c>TblActivity.Id</c>) แบบระบบเดิม คือปิดใช้งาน (<c>IsEnable = F</c>)
    /// ไม่ลบแถวจริง งานที่ลบจะหายจากทุกรายการที่แสดงงาน ลบซ้ำได้ 404 และยังกู้คืนผ่าน API ไม่ได้
    /// <c>Line</c> ของงานอื่นไม่เปลี่ยน ระบบเดิมตรวจแค่สิทธิ์ลบของ role (<c>TblRolePage</c>) ซึ่งยังไม่มีข้อมูล
    /// จึงลบได้ทุกคนที่ login
    /// </summary>
    [HttpDelete("DeleteServiceOperations")]
    [EndpointSummary("ลบงาน (การดำเนินการ) 1 รายการ")]
    [EndpointDescription("""
        ลบแบบระบบเดิม คือปิดใช้งาน (`IsEnable = F`) แถวยังอยู่ใน DB งานที่ลบจะหายจากทุกรายการ
        `line` ของงานอื่นไม่เปลี่ยน ยังกู้คืนผ่าน API ไม่ได้ ตอนนี้ทุกคนที่ login ลบได้ (ยังไม่ตรวจสิทธิ์ตามบทบาท)
        ถ้างานนั้นรอให้ใครรับอยู่ ผู้นั้นจะได้ event `removed` ทาง `Home/InboxStream`

        **Query** `id` (บังคับ) = `id` ของงาน (GUID)

        **ผลลัพธ์** 200 งานที่ถูกลบ

        **Error** 400 `id` ไม่ใช่ GUID · 404 ไม่พบงาน หรือถูกลบไปแล้ว

        เอกสารเต็ม: `docs/DeleteServiceOperations.md`
        """)]
    [ProducesResponseType(typeof(ServiceOperationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteServiceOperations(
        [FromQuery] string? id,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the change."));
        }

        // TblActivity.Id is a uniqueidentifier, so parse it (any case, with or without dashes).
        if (!Guid.TryParse(Normalize(id), out var operationId))
        {
            ModelState.AddModelError(nameof(id), "A valid operation id (GUID) is required.");
            return ValidationProblem(ModelState);
        }

        var activity = await _db.TblActivities
            .FirstOrDefaultAsync(a => a.Id == operationId && a.IsEnable == "T", cancellationToken);
        if (activity is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลการดำเนินการ"));
        }

        // As the legacy ActivityRepo.Delete does: the row is kept and disabled.
        activity.IsEnable = "F";
        activity.Updated = Now();
        activity.UpdatedBy = actingEmployeeId;

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Operation {OperationCode} ({OperationId}, service {ServiceId}) disabled by {ActingEmployeeId}.",
            activity.Code,
            activity.Id,
            activity.ServiceId,
            actingEmployeeId);

        // An operation still waiting for receipt leaves its owner's inbox.
        if (activity.IsReceived == "F")
        {
            NotifyInbox(InboxSignalReasons.Removed, activity.ServiceId, activity.OwnerId);
        }

        return Ok(ToOperationResponse(activity));
    }

    private static ServiceOperationResponse ToOperationResponse(TblActivity activity) => new()
    {
        Id = activity.Id,
        ServiceId = activity.ServiceId,
        Line = activity.Line,
        Code = activity.Code,
        ContactId = activity.ContactId,
        CategoryId = activity.CategoryId,
        StatusId = activity.StatusId,
        DateOpened = activity.DateOpened,
        DateClosed = activity.DateClosed,
        Summary = activity.Summary,
        Detail = activity.Detail,
        OwnerId = activity.OwnerId,
        GroupId = activity.GroupId,
        IsReceived = activity.IsReceived,
        IsEnable = activity.IsEnable,
        Created = activity.Created,
        CreatedBy = activity.CreatedBy,
        Updated = activity.Updated,
        UpdatedBy = activity.UpdatedBy,
    };

    /// <summary>
    /// เลขถัดไปของวันนี้ในรูปแบบ <c>yyMMdd</c> (ปี พ.ศ.) + เลขรัน 5 หลัก จากรหัสที่มีอยู่ใน <paramref name="codes"/>
    /// คืน <c>null</c> เมื่อเลขรันของวันเต็มแล้ว ผู้เรียกต้องถือ app lock ไว้ ไม่งั้นสอง request อาจได้เลขเดียวกัน
    /// </summary>
    private static async Task<string?> NextDailyCodeAsync(
        IQueryable<string> codes,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var prefix = ServiceCodePrefix(now);
        var lastCode = await codes
            .Where(c => c.StartsWith(prefix) && c.Length == ServiceCodeLength)
            .MaxAsync(cancellationToken);
        var next = lastCode is null ? 1 : int.Parse(lastCode[prefix.Length..], CultureInfo.InvariantCulture) + 1;
        return next > MaxDailyRunningNumber ? null : prefix + next.ToString("D5", CultureInfo.InvariantCulture);
    }

    /// <summary><c>TblCategory.Id</c> ของประเภทการดำเนินการ "Call - Inbound" ใช้กับงานแรกที่สร้างพร้อมเรื่อง</summary>
    internal const string InitialOperationCategoryId = "1987E8FF8070CEFA483F881ED0CD2171";

    /// <summary>หัวข้อและรายละเอียดของงานแรกที่สร้างพร้อมเรื่อง ตามระบบเดิม</summary>
    private const string InitialOperationSummary = "Call Inbound";

    private const string InitialOperationDetail = "เริ่มให้บริการ";

    /// <summary>ประเภทการดำเนินการ (<c>TblCategory</c> ชุด <c>ACTIVITY</c>) ที่เปิดใช้งาน</summary>
    private IQueryable<TblCategory> ActivityCategories() =>
        _db.TblCategories.Where(c => c.CategoryType == CategoryTypes.Activity && c.IsEnable == "T");

    /// <summary>ตรวจว่า <paramref name="categoryId"/> เป็นประเภทการดำเนินการที่เปิดใช้งาน ไม่ใช่ก็ใส่ error ใน <c>ModelState</c></summary>
    private async Task CheckActivityCategoryAsync(string field, string categoryId, CancellationToken cancellationToken)
    {
        if (!await ActivityCategories().AnyAsync(c => c.Id == categoryId, cancellationToken))
        {
            ModelState.AddModelError(field, $"No enabled ACTIVITY TblCategory row with Id '{categoryId}'.");
        }
    }

    /// <summary>
    /// <c>TblStatus.IsType</c> ของสถานะชุด <paramref name="statusType"/> (<see cref="StatusTypes"/>) ที่
    /// <paramref name="statusId"/> ชี้ไป หรือ <c>null</c>
    /// </summary>
    private async Task<string?> LoadStatusIsTypeAsync(
        string? statusId,
        string statusType,
        CancellationToken cancellationToken) =>
        string.IsNullOrEmpty(statusId)
            ? null
            : await _db.TblStatuses
                .Where(s => s.Id == statusId && s.StatusType == statusType)
                .Select(s => s.IsType)
                .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// <c>DateClosed</c> ที่จะบันทึก ใช้ทั้งเรื่องและงาน server เป็นคนกำหนดเสมอ ไม่รับเวลาจาก client
    /// (นาฬิกาฝั่ง client เชื่อไม่ได้)
    /// <list type="bullet">
    /// <item>สถานะใหม่เป็นปิด/ยกเลิก (<c>CLOSE</c>/<c>CANCEL</c>): ค่าเดิม ถ้ายังไม่มี = <paramref name="now"/></item>
    /// <item>ส่งสถานะ <c>OPEN</c> มา (<paramref name="statusSent"/>) ให้รายการที่ปิดแล้ว: ล้างเป็น <c>null</c> (เปิดซ้ำ)</item>
    /// <item>อื่น ๆ: คงค่าเดิม (แก้ช่องอื่นของรายการเก่าที่ <c>DateClosed</c> ค้างอยู่จึงไม่ถือเป็นการเปิดซ้ำ)</item>
    /// </list>
    /// </summary>
    private static DateTime? ResolveDateClosed(
        string? statusIsType,
        bool statusSent,
        DateTime? current,
        DateTime now)
    {
        if (StatusIsTypes.IsFinished(statusIsType))
        {
            return current ?? now;
        }

        return statusSent && statusIsType == StatusIsTypes.Open ? null : current;
    }

    /// <summary>
    /// ค่าที่จะบันทึกของช่องข้อความใน <see cref="UpdateService"/>: <c>null</c> = คงค่าเดิม,
    /// ค่าว่าง = ล้างเป็น NULL, อื่น ๆ = ค่าใหม่ (ตัดช่องว่างหน้า/หลัง)
    /// </summary>
    private static string? Merge(string? requested, string? current) =>
        requested is null ? current : string.IsNullOrWhiteSpace(requested) ? null : requested.Trim();

    /// <summary>เวลาไทยปัจจุบัน ปัดเศษวินาทีทิ้ง (คอลัมน์เป็น <c>datetime2(0)</c>)</summary>
    private static DateTime Now()
    {
        var now = DateTime.Now;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
    }

    /// <summary>
    /// <c>yyMMdd</c> โดยใช้เลข 2 หลักท้ายของปี พ.ศ. เช่น <c>690825</c> คือวันที่
    /// 25 ส.ค. 2026 (พ.ศ. 2569)
    /// </summary>
    private static string ServiceCodePrefix(DateTime date) =>
        string.Create(CultureInfo.InvariantCulture, $"{(date.Year + 543) % 100:D2}{date.Month:D2}{date.Day:D2}");

    /// <summary>
    /// คอลัมน์เหล่านี้ไม่มี FK constraint ใน DB ถ้าไม่ตรวจ id ที่ผิดก็จะถูกบันทึกลงไปเฉย ๆ
    /// จึงตรวจกับตาราง lookup แต่ละตัว แล้วรายงานเป็น validation error
    /// </summary>
    private async Task ValidateLookupsAsync(
        ServiceFieldsRequest request,
        string? serviceTitleId,
        string? currentOrganizationId,
        CancellationToken cancellationToken)
    {
        await CheckAsync(nameof(request.CategoryId), request.CategoryId, _db.TblCategories.Select(x => x.Id));
        await CheckAsync(nameof(request.StatusId), request.StatusId,
            _db.TblStatuses.Where(x => x.StatusType == StatusTypes.Service).Select(x => x.Id));
        await CheckAsync(nameof(request.OwnerId), request.OwnerId, _db.TblEmployees.Select(x => x.Id!));
        await CheckAsync(nameof(request.ChannelIncomingId), request.ChannelIncomingId, _db.TblChannels.Select(x => x.Id));
        await CheckAsync(nameof(request.ChannelOutgoingId), request.ChannelOutgoingId, _db.TblChannels.Select(x => x.Id));
        await CheckAsync(nameof(request.AccountId), request.AccountId, _db.TblAccounts.Select(x => x.Id));
        // Only an enabled organization, except the one the service already has (UpdateService), so that a service
        // whose organization was disabled later can still be edited without choosing another one.
        await CheckAsync(nameof(request.OrganizationId), request.OrganizationId,
            _db.TblOrganizations.Where(x => x.IsEnable == "T" || x.Id == currentOrganizationId).Select(x => x.Id),
            "No enabled TblOrganization row with Id '{0}'.");
        await CheckAsync(nameof(request.ServiceReference), request.ServiceReference, _db.TblReferences.Select(x => x.Id));
        await CheckAsync(nameof(request.AreaId), request.AreaId, _db.TblAreas.Select(x => x.Id));

        // TblServiceTitles.Id is a uniqueidentifier, so parse it rather than compare text. A missing
        // value is AddNewService's [Required] to report, and means "unchanged" to UpdateService.
        if (!string.IsNullOrWhiteSpace(serviceTitleId))
        {
            if (!Guid.TryParse(serviceTitleId.Trim(), out var titleId)
                || !await _db.TblServiceTitles.AnyAsync(t => t.Id == titleId && t.IsEnable == "T", cancellationToken))
            {
                ModelState.AddModelError(
                    nameof(CreateServiceRequest.ServiceTitleId),
                    $"No enabled TblServiceTitles row with Id '{serviceTitleId}'.");
            }
        }
        // One table holds all three kinds of level, so the id must also be of the right LevelType.
        await CheckAsync(nameof(request.LevelSeverityId), request.LevelSeverityId, LevelIds(LevelTypes.Severity));
        await CheckAsync(nameof(request.LevelPriorityId), request.LevelPriorityId, LevelIds(LevelTypes.Priority));
        await CheckAsync(nameof(request.LevelSecretId), request.LevelSecretId, LevelIds(LevelTypes.Secret));

        IQueryable<string> LevelIds(string levelType) =>
            _db.TblLevels.Where(x => x.LevelType == levelType).Select(x => x.Id);

        async Task CheckAsync(string field, string? id, IQueryable<string> ids, string message = "No row with Id '{0}'.")
        {
            if (!string.IsNullOrEmpty(id) && !await ids.AnyAsync(x => x == id, cancellationToken))
            {
                ModelState.AddModelError(field, string.Format(CultureInfo.InvariantCulture, message, id));
            }
        }
    }

    /// <summary>
    /// <c>TblActivity.ContactId</c> ไม่มี FK ใน DB จึงตรวจเองว่ามีแถวใน <c>TblContact</c> ถ้าไม่มีจะเพิ่ม validation error
    /// ที่ <paramref name="field"/> เทียบตามที่ส่งมา (collation แยกตัวพิมพ์) ส่ง id ตามที่ <c>AddNewContact</c> คืนให้
    /// </summary>
    private async Task CheckContactAsync(string field, string contactId, CancellationToken cancellationToken)
    {
        if (!await _db.TblContacts.AnyAsync(c => c.Id == contactId, cancellationToken))
        {
            ModelState.AddModelError(field, $"No row with Id '{contactId}'.");
        }
    }

    /// <summary>
    /// ตรวจ <c>ContactId</c> ที่จะเก็บลง <c>TblService.ContactId</c> (<c>uniqueidentifier</c>): ต้องมีแถวใน <c>TblContact</c>
    /// (ดู <see cref="CheckContactAsync"/>) และอ่านเป็น UUID ได้ คืน Guid ที่อ่านได้ หรือ <c>null</c> พร้อม validation error
    /// </summary>
    private async Task<Guid?> CheckServiceContactAsync(string field, string contactId, CancellationToken cancellationToken)
    {
        if (!ContactIds.TryParse(contactId, out var parsed))
        {
            ModelState.AddModelError(field, $"'{contactId}' is not a UUID, so it cannot be stored on TblService.");
            return null;
        }

        await CheckContactAsync(field, contactId, cancellationToken);
        return parsed;
    }

    /// <summary>ตัดช่องว่างหน้า/หลังของค่าจาก query string ค่าว่างหรือมีแต่ช่องว่างถือว่าไม่ได้ส่งมา</summary>
    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>ต่อคำนำหน้า ชื่อ และนามสกุลภาษาไทย ข้ามส่วนที่ไม่มีค่า</summary>
    private static string BuildFullName(string? salutation, string? firstname, string? lastname) =>
        string.Join(' ', new[] { salutation, firstname, lastname }
            .Where(part => !string.IsNullOrWhiteSpace(part)));

    /// <summary>
    /// เติมชื่อสถานะของแต่ละเรื่อง และเรียงตาม <c>Code</c> TblService ไม่มี key ผู้เรียกจึงต้องส่ง query
    /// แบบ untracked มา Status_ID ไม่มี FK constraint จึงต้อง left join เอง
    /// </summary>
    private IQueryable<ServiceResponse> ToResponses(IQueryable<TblService> services) =>
            from service in services
            join status in _db.TblStatuses.AsNoTracking() on service.StatusId equals status.Id into statuses
            from status in statuses.DefaultIfEmpty()
            orderby service.Code
            select new ServiceResponse
            {
                Id = service.Id,
                Code = service.Code,
                CategoryId = service.CategoryId,
                StatusId = service.StatusId,
                StatusNameTh = status != null ? status.NameTh : null,
                StatusNameEn = status != null ? status.NameEn : null,
                ServiceTitleId = service.ServiceTitleId,
                OwnerId = service.OwnerId,
                // Top-level projection, so EF formats it client-side after reading the Guid.
                ContactId = ContactIds.Format(service.ContactId),
                DateOpened = service.DateOpened,
                DateClosed = service.DateClosed,
                ChannelIncomingId = service.ChannelIncomingId,
                CallBack = service.CallBack,
                ChannelOutgoingId = service.ChannelOutgoingId,
                AccountId = service.AccountId,
                Summary = service.Summary,
                Detail = service.Detail,
                ServiceArea = service.ServiceArea,
                OrganizationId = service.OrganizationId,
                OnScene = service.OnScene,
                ServiceReference = service.ServiceReference,
                ServiceReferenceLink = service.ServiceReferenceLink,
                AreaId = service.AreaId,
                Remark = service.Remark,
                LevelSeverityId = service.LevelSeverityId,
                LevelPriorityId = service.LevelPriorityId,
                LevelSecretId = service.LevelSecretId,
                IsEnable = service.IsEnable,
                Created = service.Created,
                CreatedBy = service.CreatedBy,
                Updated = service.Updated,
                UpdatedBy = service.UpdatedBy,
            };
}

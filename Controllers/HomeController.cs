using System.Text.Json;
using ContactTogetherApi.Auth;
using ContactTogetherApi.Data;
using ContactTogetherApi.Dtos;
using ContactTogetherApi.Helper;
using ContactTogetherApi.Models;
using ContactTogetherApi.Realtime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ContactTogetherApi.Controllers;

/// <summary>
/// รายการในหน้าแรกหลังล็อกอิน (กล่อง "รายการให้บริการ" ของระบบเดิม): แท็บรายการรับ และแท็บงานดำเนินการ
/// ทั้งสองแท็บใช้ตารางเดียวกัน ต่างกันแค่เงื่อนไข พนักงานมาจาก claim <c>sub</c> เสมอ ไม่รับจาก request
/// การรับงาน (ทำให้หายจากรายการรับ) ใช้ <c>POST /Services/ReceiveService</c> ที่มีอยู่แล้ว
/// </summary>
[ApiController]
[Route("[controller]")]
[Authorize]
public class HomeController : ControllerBase
{
    /// <summary>ค่าสูงสุดของ <see cref="HomeServiceListRequest.PageSize"/></summary>
    private const int MaxPageSize = 100;

    private const string LangTh = "th";
    private const string LangEn = "en";

    /// <summary>เรื่องที่เปิดมาแล้วตั้งแต่ 7 วันขึ้นไปถือว่าเกินกำหนด (ไอคอน <c>*_over_due</c> ของระบบเดิม)</summary>
    private const int OverDueMinutes = 7 * 24 * 60;

    /// <summary>ค่า <c>TblService.Call_Back</c> ที่หมายถึงต้องโทรกลับ <c>D</c> (สายหลุด) ไม่นับ เหมือนรายงาน 03</summary>
    private const string CallBackRequired = "Y";

    /// <summary>
    /// <c>TblStatus.IsType</c> ของเรื่องที่ยังไม่ปิด ระบบเดิมดูแค่ <c>PENDING</c> แต่ระบบนี้เปิดเรื่องซ้ำด้วยสถานะ
    /// <c>OPEN</c> (เช่น "เปิดเรื่อง") จึงนับทั้งสองค่า
    /// </summary>
    private static readonly string[] OpenStatusIsTypes = [StatusIsTypes.Open, StatusIsTypes.Pending];

    /// <summary>
    /// ช่วงส่ง heartbeat ของ <see cref="InboxStream"/> ต้องน้อยกว่า 120 วินาทีที่ rewrite ของ Vercel
    /// ยอมให้ stream เงียบได้ และใช้เป็นรอบตรวจว่า token ถูก logout แล้วหรือยัง
    /// </summary>
    private static readonly TimeSpan InboxHeartbeat = TimeSpan.FromSeconds(25);

    /// <summary>
    /// อายุสูงสุดของ stream หนึ่งเส้น ครบแล้วปิดเอง ให้ EventSource ต่อใหม่ด้วย cookie ล่าสุด
    /// (stream ปิดเมื่อ token หมดอายุด้วย ถ้าถึงก่อน)
    /// </summary>
    private static readonly TimeSpan InboxStreamLifetime = TimeSpan.FromMinutes(30);

    /// <summary>EventSource รอเท่านี้ (ms) ก่อนต่อใหม่หลัง stream ปิด</summary>
    private const int InboxRetryMs = 3000;

    private readonly ApplicationDbContext _db;
    private readonly IInboxNotifier _inboxNotifier;
    private readonly ITokenRevocationStore _revocations;

    public HomeController(ApplicationDbContext db, IInboxNotifier inboxNotifier, ITokenRevocationStore revocations)
    {
        _db = db;
        _inboxNotifier = inboxNotifier;
        _revocations = revocations;
    }

    /// <summary>
    /// รายการรับ: เรื่องที่ยังไม่ปิด ซึ่งคนอื่นโอนงานมาให้พนักงานที่เรียก และยังไม่ได้รับงาน คือมีงาน
    /// (<c>TblActivity</c>) ที่เปิดใช้งาน มอบให้พนักงานคนนี้ <c>IsReceived = F</c> และสถานะของงานเป็นประเภท
    /// <c>CLOSE</c> (ขั้นตอนโอนทำเสร็จแล้ว) ตามระบบเดิม เรียงตาม <c>Code</c> มากไปน้อย แบ่งหน้าที่ DB
    /// </summary>
    [HttpGet("GetInboxServices")]
    [EndpointSummary("หน้าแรก แท็บรายการรับ: เรื่องที่ถูกโอนมาให้ฉันและยังไม่ได้รับ")]
    [EndpointDescription("""
        เรื่องที่ยังไม่ปิด (สถานะประเภท `OPEN`/`PENDING`) ที่มีงาน (`TblActivity`) มอบให้ผู้เรียก
        สถานะของงานเป็นประเภท `CLOSE` (โอนเสร็จแล้ว) และยังไม่ได้รับงาน (`IsReceived = F`) ตามระบบเดิม
        ผู้เรียกมาจาก token เรื่องจะออกจากรายการเมื่อเรียก `Services/ReceiveService`

        **Query**
        - `pageNumber` เริ่มที่ 1 (ค่าเริ่มต้น 1), `pageSize` 1–100 (ค่าเริ่มต้น 10)
        - `lang` ภาษาของชื่อประเภทและสถานะ: `th` (ค่าเริ่มต้น) หรือ `en`

        **ผลลัพธ์** 200 `{ status, message, data, meta.pagination }` เรียงตามเลขเรื่องมากไปน้อย
        แต่ละแถวมีเลขเรื่อง วันเปิด ประเภท สถานะ สรุปเรื่อง `requireCallBack`, `elapsedHours`, `isOverDue` (เปิดมาแล้ว 7 วันขึ้นไป)
        ไม่มีเรื่อง = `data: []`

        **Error** 400 `pageNumber`/`pageSize`/`lang` ไม่ถูกต้อง · 401 ไม่มี token

        อัปเดตแบบ real-time ด้วย `Home/InboxStream` · เอกสารเต็ม: `docs/HomeServices.md`
        """)]
    [ProducesResponseType(typeof(PagedEnvelope<HomeServiceListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetInboxServices(
        [FromQuery] HomeServiceListRequest request,
        CancellationToken cancellationToken)
    {
        var employeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(employeeId))
        {
            return NoEmployee();
        }

        // Any() returns a service once, however many such operations it has.
        var services = OpenServices().Where(service => _db.TblActivities.Any(activity =>
            activity.ServiceId == service.Id
            && activity.IsEnable == "T"
            && activity.OwnerId == employeeId
            && activity.IsReceived == "F"
            && _db.TblStatuses.Any(status => status.Id == activity.StatusId
                && status.IsType == StatusIsTypes.Close)));

        return await ListAsync(services, request, cancellationToken);
    }

    /// <summary>
    /// งานดำเนินการ: เรื่องที่ยังไม่ปิดซึ่งพนักงานที่เรียกเป็นเจ้าของ (<c>TblService.Owner_ID</c>)
    /// เรียงตาม <c>Code</c> มากไปน้อย แบ่งหน้าที่ DB เรื่องที่โอนมาแต่ยังไม่รับอยู่ทั้งแท็บนี้และรายการรับ (เหมือนระบบเดิม)
    /// </summary>
    [HttpGet("GetProcessingServices")]
    [EndpointSummary("หน้าแรก แท็บงานดำเนินการ: เรื่องที่ฉันเป็นเจ้าของและยังไม่ปิด")]
    [EndpointDescription("""
        เรื่องที่ยังไม่ปิด (สถานะประเภท `OPEN`/`PENDING`) ซึ่งผู้เรียกเป็นเจ้าของเรื่อง (`TblService.Owner_ID`)
        ผู้เรียกมาจาก token เรื่องที่โอนมาแต่ยังไม่รับจะอยู่ทั้งแท็บนี้และแท็บรายการรับ (เหมือนระบบเดิม)

        **Query** `pageNumber`, `pageSize` (1–100, ค่าเริ่มต้น 10), `lang` (`th`/`en`) เหมือน `GetInboxServices`

        **ผลลัพธ์** 200 `{ status, message, data, meta.pagination }` เรียงตามเลขเรื่องมากไปน้อย
        แถวรูปแบบเดียวกับ `GetInboxServices` ไม่มีเรื่อง = `data: []`

        **Error** 400 `pageNumber`/`pageSize`/`lang` ไม่ถูกต้อง · 401 ไม่มี token

        เอกสารเต็ม: `docs/HomeServices.md`
        """)]
    [ProducesResponseType(typeof(PagedEnvelope<HomeServiceListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetProcessingServices(
        [FromQuery] HomeServiceListRequest request,
        CancellationToken cancellationToken)
    {
        var employeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(employeeId))
        {
            return NoEmployee();
        }

        var services = OpenServices().Where(service => service.OwnerId == employeeId);

        return await ListAsync(services, request, cancellationToken);
    }

    /// <summary>
    /// รายการรับแบบ real-time: Server-Sent Events (<c>text/event-stream</c>) ของพนักงานที่เรียก
    /// ส่ง <c>event: ready</c> ทันทีที่ต่อติด และ <c>event: inbox</c> (<see cref="InboxSignal"/>) เมื่อรายการรับอาจเปลี่ยน
    /// ทั้งสองแบบให้ frontend โหลด <c>GetInboxServices</c> ใหม่ ไม่ได้ส่งรายการมาด้วย ส่ง heartbeat (<c>: ping</c>)
    /// ทุก 25 วินาที ปิดเองเมื่อ logout, token หรือ session หมดอายุ หรือครบ 30 นาที แล้ว EventSource ต่อใหม่เอง
    /// การต่อ stream ไม่นับเป็นการใช้งาน จึงไม่ต่ออายุ session (<see cref="SkipSessionReSignAttribute"/>)
    /// Swagger "Try it out" จะค้าง เพราะ stream ไม่จบ
    /// </summary>
    [HttpGet("InboxStream")]
    [EndpointSummary("แจ้งเตือนรายการรับแบบ real-time (Server-Sent Events)")]
    [EndpointDescription("""
        stream `text/event-stream` ของผู้เรียก (ใช้ `EventSource` ฝั่ง browser ผ่าน proxy ของ frontend)
        บอกเพียงว่ารายการรับอาจเปลี่ยน ไม่ได้ส่งรายการมา ให้ frontend โหลด `Home/GetInboxServices` ใหม่เมื่อได้ event

        **Event**
        - `ready` ส่งทันทีที่ต่อติด
        - `inbox` เมื่อรายการรับอาจเปลี่ยน `data` = `{ reason, serviceId }`
          `reason`: `assigned` (มีงานใหม่มาให้), `updated` (งานหรือเรื่องเปลี่ยน), `removed` (งานที่รอรับถูกลบ),
          `received` (รับงานแล้ว จากแท็บอื่นของคนเดียวกัน)
        - `: ping` ทุก 25 วินาที กันการเชื่อมต่อถูกตัด

        ปิดเองเมื่อ logout, token หรือ session หมดอายุ หรือครบ 30 นาที แล้ว `EventSource` ต่อใหม่เอง
        การต่อ stream ไม่นับเป็นการใช้งาน จึงไม่ต่ออายุ session

        **Error** 401 ไม่มี token หรือ session หมดอายุ

        ปุ่ม "Try it out" ใน Swagger จะดูเหมือนค้าง เพราะ stream ไม่จบ · เอกสารเต็ม: `docs/InboxStream.md`
        """)]
    [SkipSessionReSign] // EventSource reconnects by itself, which must not keep an idle session alive.
    [Produces("text/event-stream")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> InboxStream(CancellationToken cancellationToken)
    {
        var employeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(employeeId))
        {
            return NoEmployee();
        }

        var tokenId = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        var lifetime = InboxStreamLifetime;
        if (long.TryParse(User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value, out var exp))
        {
            var untilExpiry = DateTimeOffset.FromUnixTimeSeconds(exp) - DateTimeOffset.UtcNow;
            if (untilExpiry < lifetime)
            {
                lifetime = untilExpiry > TimeSpan.Zero ? untilExpiry : TimeSpan.Zero;
            }
        }

        // Also end with the session (TblSession.ExpiresAt, Thai local time). Other calls may extend it
        // meanwhile; then the stream just ends early and EventSource reconnects with the new expiry.
        if (HttpContext.Items[SessionService.SessionExpiresAtItem] is DateTime sessionExpiresAt)
        {
            var untilSessionEnd = sessionExpiresAt - DateTime.Now;
            if (untilSessionEnd < lifetime)
            {
                lifetime = untilSessionEnd > TimeSpan.Zero ? untilSessionEnd : TimeSpan.Zero;
            }
        }

        using var subscription = _inboxNotifier.Subscribe(employeeId);
        using var streamEnd = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, subscription.Closed);
        streamEnd.CancelAfter(lifetime);
        var token = streamEnd.Token;

        Response.Headers.ContentType = "text/event-stream";
        // no-transform stops proxies (e.g. Next.js rewrites) from gzipping the stream, which buffers it.
        Response.Headers.CacheControl = "no-cache, no-transform";
        Response.Headers["X-Accel-Buffering"] = "no";
        HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

        try
        {
            // "ready" tells the client to reload now, which covers anything it missed while disconnected.
            await Response.WriteAsync($"retry: {InboxRetryMs}\n\nevent: ready\ndata: {{}}\n\n", token);
            await Response.Body.FlushAsync(token);

            while (true)
            {
                using var tick = CancellationTokenSource.CreateLinkedTokenSource(token);
                tick.CancelAfter(InboxHeartbeat);

                bool hasSignals;
                try
                {
                    hasSignals = await subscription.Reader.WaitToReadAsync(tick.Token);
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    // Heartbeat: nothing arrived. Stop if the token was logged out since the stream opened.
                    if (string.IsNullOrEmpty(tokenId) || _revocations.IsRevoked(tokenId))
                    {
                        break;
                    }

                    await Response.WriteAsync(": ping\n\n", token);
                    await Response.Body.FlushAsync(token);
                    continue;
                }

                if (!hasSignals)
                {
                    break; // The notifier closed this stream.
                }

                while (subscription.Reader.TryRead(out var signal))
                {
                    var payload = JsonSerializer.Serialize(signal, JsonSerializerOptions.Web);
                    await Response.WriteAsync($"event: inbox\ndata: {payload}\n\n", token);
                }

                await Response.Body.FlushAsync(token);
            }
        }
        catch (OperationCanceledException)
        {
            // The client left, the token expired, the lifetime ran out or the stream was pushed out:
            // all normal ends of an SSE stream. EventSource reconnects by itself.
        }

        return new EmptyResult();
    }

    /// <summary>เรื่องที่เปิดใช้งาน และสถานะเป็นประเภทที่ยังไม่ปิด (<see cref="OpenStatusIsTypes"/>)</summary>
    private IQueryable<TblService> OpenServices() =>
        _db.TblServices.AsNoTracking().Where(service => service.IsEnable == "T"
            && _db.TblStatuses.Any(status => status.Id == service.StatusId
                && OpenStatusIsTypes.Contains(status.IsType)));

    /// <summary>
    /// ตรวจ query แล้วคืนหน้าที่ขอของ <paramref name="services"/> พร้อมชื่อประเภทและสถานะ
    /// ห่อด้วย <see cref="PagedEnvelope{T}"/> แบบเดียวกับ <c>SearchService</c>
    /// </summary>
    private async Task<IActionResult> ListAsync(
        IQueryable<TblService> services,
        HomeServiceListRequest request,
        CancellationToken cancellationToken)
    {
        var lang = string.IsNullOrWhiteSpace(request.Lang) ? LangTh : request.Lang.Trim().ToLowerInvariant();
        if (lang is not (LangTh or LangEn))
        {
            ModelState.AddModelError(nameof(request.Lang), $"{nameof(request.Lang)} must be '{LangTh}' or '{LangEn}'.");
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

        // Counted before the joins below: each adds at most one row per service (both ids are keys).
        var total = await services.CountAsync(cancellationToken);

        // long, because a huge PageNumber would overflow int into a negative OFFSET (a SQL error).
        var skip = (long)(request.PageNumber - 1) * request.PageSize;
        if (skip >= total)
        {
            return Ok(Paged([], total, request));
        }

        // No FK constraints, hence the manual joins. Every service here has a status (OpenServices
        // checks it); a missing category leaves the name null rather than hiding the service.
        var rows = await (
            from service in services
            join status in _db.TblStatuses.AsNoTracking() on service.StatusId equals status.Id
            join category in _db.TblCategories.AsNoTracking() on service.CategoryId equals category.Id into categories
            from category in categories.DefaultIfEmpty()
            // Id after Code makes the order total, so a row cannot move between pages.
            orderby service.Code descending, service.Id
            select new
            {
                service.Id,
                service.Code,
                service.ContactId,
                service.DateOpened,
                CategoryNameTh = category != null ? category.NameTh : null,
                CategoryNameEn = category != null ? category.NameEn : null,
                StatusNameTh = status.NameTh,
                StatusNameEn = status.NameEn,
                service.Summary,
                service.CallBack,
            })
            .Skip((int)skip)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        // Thai local time, like DateOpened.
        var now = DateTime.Now;
        var english = lang == LangEn;
        var data = rows.Select(row =>
        {
            var elapsed = now - row.DateOpened;
            return new HomeServiceListItemResponse
            {
                Id = row.Id,
                Code = row.Code,
                ContactId = ContactIds.Format(row.ContactId),
                DateOpened = row.DateOpened,
                CategoryName = PickName(row.CategoryNameTh, row.CategoryNameEn, english),
                StatusName = PickName(row.StatusNameTh, row.StatusNameEn, english),
                Summary = row.Summary,
                CallBack = row.CallBack,
                RequireCallBack = row.CallBack == CallBackRequired,
                ElapsedHours = elapsed is { } e ? (int)Math.Round(e.TotalHours) : null,
                IsOverDue = elapsed?.TotalMinutes >= OverDueMinutes,
            };
        }).ToList();

        return Ok(Paged(data, total, request));
    }

    /// <summary>ชื่ออังกฤษเมื่อขอ <c>en</c> และมีค่า ไม่งั้นชื่อไทย</summary>
    private static string? PickName(string? nameTh, string? nameEn, bool english) =>
        english && !string.IsNullOrWhiteSpace(nameEn) ? nameEn : nameTh;

    private static PagedEnvelope<HomeServiceListItemResponse> Paged(
        IEnumerable<HomeServiceListItemResponse> data,
        int total,
        HomeServiceListRequest request) => new()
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

    private UnauthorizedObjectResult NoEmployee() => Unauthorized(new MessageResponse(
        StatusCodes.Status401Unauthorized,
        "Token has no sub claim; cannot identify the employee."));
}

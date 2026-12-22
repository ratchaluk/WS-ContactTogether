using System.Globalization;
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
public class AccountController : ControllerBase
{
    /// <summary>
    /// <c>TblAccount.Created</c>/<c>Updated</c> are <c>nvarchar(50)</c>, and every existing row uses
    /// this format, so new rows have to match it or the legacy application cannot parse them.
    /// </summary>
    private const string LegacyDateFormat = "M/d/yyyy H:mm";

    /// <summary>
    /// <c>TblAccountDetail.DetailType</c> values that hold a telephone number; <c>MAIL</c> holds
    /// e-mail addresses and is deliberately excluded.
    /// </summary>
    private static readonly string[] PhoneDetailTypes = ["MOBILE", "HOME", "OFFICE", "FAX"];

    /// <summary>Upper bound on <see cref="GetAccounts"/> results, so a one-letter search stays cheap.</summary>
    private const int MaxSearchResults = 100;

    private readonly ApplicationDbContext _db;
    private readonly ILogger<AccountController> _logger;

    public AccountController(ApplicationDbContext db, ILogger<AccountController> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>
    /// Creates a <c>TblAccount</c> row and returns it. Each item of <c>Contacts</c> also becomes a
    /// <c>TblAccountDetail</c> row with <c>AccountId</c> = the new account's <c>Id</c>; everything is saved
    /// together or not at all.
    /// </summary>
    [HttpPost("AddNewAccount")]
    [EndpointSummary("เพิ่มผู้ติดต่อใหม่ พร้อมเบอร์โทร/อีเมล")]
    [EndpointDescription("""
        สร้างผู้ติดต่อ (`TblAccount`) หนึ่งคน และเบอร์โทร/อีเมลใน `contacts` (แต่ละรายการเป็น 1 แถวใน `TblAccountDetail`)
        บันทึกพร้อมกันทั้งหมด หรือไม่บันทึกเลยถ้ามีข้อผิดพลาด

        **Body**
        - `firstnameTh` บังคับ ที่เหลือไม่บังคับ
        - `genderId` จาก `ListOfValues/GetGender`, `areaId` จาก `ListOfValues/GetArea`
        - `isScret` (ชื่อคอลัมน์สะกดตาม DB) = `T` เก็บเป็นความลับ ค่าเริ่มต้น `F`; `isEnable` ค่าเริ่มต้น `T`
        - `contacts` ไม่บังคับ สูงสุด 10 รายการ รายการที่ชนิดและค่าซ้ำกันนับเป็นอันเดียว
          `detailType` จาก `ListOfValues/GetAccountDetailType` (ว่าง = `MOBILE`)
          `regionId` ไม่บังคับ ไม่ส่ง = ระบบหาภูมิภาคจากเบอร์ให้ (อีเมลหรือเบอร์ที่หาไม่พบ = null)

        **ผลลัพธ์** 201 ผู้ติดต่อที่สร้าง พร้อม `contacts` (id และภูมิภาคของแต่ละเบอร์)
        `createdBy`/`updatedBy` มาจาก token ไม่ใช่จาก body

        **Error** 400 ข้อมูลไม่ถูกต้อง หรือ id ของ lookup ไม่มีอยู่จริง (ดู `errors`)

        เอกสารเต็ม: `docs/AddNewAccount.md`
        """)]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddNewAccount(
        [FromBody] CreateAccountRequest request,
        CancellationToken cancellationToken)
    {
        // CreatedBy/UpdatedBy are the acting employee, taken from the token rather than the body.
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the new account."));
        }

        await ValidateLookupsAsync(request, cancellationToken);
        var regions = await RegionLookup.LoadAsync(_db, cancellationToken);
        var contacts = ValidateContacts(request, regions);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var clock = DateTime.Now;
        var now = clock.ToString(LegacyDateFormat, CultureInfo.InvariantCulture);
        var account = new TblAccount
        {
            // Set here rather than left to Add(), so the detail row below can point at it.
            Id = GuidStringValueGenerator.NewId(),
            SalutationTh = request.SalutationTh,
            FirstnameTh = request.FirstnameTh,
            LastnameTh = request.LastnameTh,
            SalutationEn = request.SalutationEn,
            FirstnameEn = request.FirstnameEn,
            LastnameEn = request.LastnameEn,
            GenderId = request.GenderId,
            Birthdate = request.Birthdate,
            Address = request.Address,
            AreaId = request.AreaId,
            Zipcode = request.Zipcode,
            Remark = request.Remark,
            IsScret = request.IsScret,
            IsEnable = request.IsEnable,
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        };

        _db.TblAccounts.Add(account);

        // TblAccountDetail dates are yyyy-MM-dd HH:mm:ss text (every existing row), unlike TblAccount.
        var detailNow = clock.ToString(AccountDetailDateFormat, CultureInfo.InvariantCulture);
        var details = contacts.Select(c => new TblAccountDetail
        {
            // Id is left null: Add() assigns a UUID (see ApplicationDbContext.Keys.cs).
            AccountId = account.Id,
            Detail = c.Detail,
            DetailType = c.DetailType,
            RegionId = c.Region?.Id,
            IsEnable = "T",
            Created = detailNow,
            CreatedBy = actingEmployeeId,
            Updated = detailNow,
            UpdatedBy = actingEmployeeId,
        }).ToList();
        _db.TblAccountDetails.AddRange(details);

        // One SaveChanges runs in one transaction, so the account and its detail are saved together.
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Account {AccountId} created by {ActingEmployeeId}.",
            account.Id,
            actingEmployeeId);

        var response = ToResponse(account);
        response.Contacts.AddRange(details.Zip(contacts, (d, c) => new CreatedAccountContactResponse
        {
            Id = d.Id,
            DetailType = d.DetailType,
            Detail = d.Detail,
            RegionId = c.Region?.Id,
            RegionName = c.Region?.Name,
        }));

        return StatusCode(StatusCodes.Status201Created, response);
    }

    /// <summary>The text format of <c>TblAccountDetail.Created</c>/<c>Updated</c> in every existing row.</summary>
    private const string AccountDetailDateFormat = "yyyy-MM-dd HH:mm:ss";

    /// <summary>Every <c>TblAccountDetail.DetailType</c> value in use.</summary>
    private static readonly string[] AccountDetailTypes = Helper.AccountDetailTypes.Codes;

    /// <summary>Upper-cases the type (the collation is case-sensitive) and defaults a blank one to <c>MOBILE</c>.</summary>
    private static string NormalizeDetailType(string? detailType) =>
        string.IsNullOrWhiteSpace(detailType) ? "MOBILE" : detailType.Trim().ToUpperInvariant();

    /// <summary>
    /// Looks up accounts by one of their telephone numbers in <c>TblAccountDetail</c>. A number can
    /// belong to several accounts, so this returns a list.
    /// </summary>
    [HttpGet("GetAccountByPhoneNo")]
    [EndpointSummary("หาผู้ติดต่อจากเบอร์โทร (ตรงทั้งเบอร์)")]
    [EndpointDescription("""
        หาผู้ติดต่อที่เปิดใช้งานซึ่งมีเบอร์ `phoneNo` (ต้องตรงทั้งเบอร์) ในเบอร์ประเภท `MOBILE`/`HOME`/`OFFICE`/`FAX`
        ไม่รวมอีเมล เบอร์เดียวอาจเป็นของหลายคน จึงคืนเป็นรายการ คนละหนึ่งแถว เรียงตามชื่อ แล้วนามสกุล

        **Query** `phoneNo` (บังคับ)

        **ผลลัพธ์** 200 รายการผู้ติดต่อ (`accountId`, ชื่อเต็ม, เพศ, ที่อยู่) ไม่พบ = `[]`

        **Error** 400 ไม่ได้ส่ง `phoneNo`

        ค้นแบบบางส่วนของชื่อ/เบอร์/อีเมล ใช้ `GetAccounts` · เอกสารเต็ม: `docs/GetAccountByPhoneNo.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AccountByPhoneResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAccountByPhoneNo(
        [FromQuery] string phoneNo,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(phoneNo))
        {
            ModelState.AddModelError(nameof(phoneNo), "A phone number is required.");
            return ValidationProblem(ModelState);
        }

        // Projected and untracked: TblAccount.Id has legacy duplicates, see ApplicationDbContext.Keys.cs.
        var matches = await (
            from detail in _db.TblAccountDetails.AsNoTracking()
            join account in _db.TblAccounts.AsNoTracking() on detail.AccountId equals account.Id
            join gender in _db.TblGenders.AsNoTracking() on account.GenderId equals gender.Id into genders
            from gender in genders.DefaultIfEmpty()
            where detail.Detail == phoneNo && PhoneDetailTypes.Contains(detail.DetailType) && account.IsEnable == "T"
            orderby account.FirstnameTh, account.LastnameTh
            select new
            {
                AccountId = account.Id,
                PhoneNo = detail.Detail,
                account.SalutationTh,
                account.FirstnameTh,
                account.LastnameTh,
                Gender = gender != null ? gender.NameTh : null,
                account.Address,
                account.Created,
            }).ToListAsync(cancellationToken);

        // One row per account: the same account appears more than once when it holds this number in several
        // TblAccountDetail rows, or when its TblAccount.Id is one of the legacy duplicates.
        var results = matches.DistinctBy(m => m.AccountId).Select(m => new AccountByPhoneResponse
        {
            AccountId = m.AccountId,
            PhoneNo = m.PhoneNo,
            FullName = BuildFullName(m.SalutationTh, m.FirstnameTh, m.LastnameTh),
            Gender = m.Gender,
            Address = m.Address,
            Created = m.Created,
        });

        return Ok(results);
    }

    /// <summary>
    /// Searches enabled accounts by partial first name, last name and/or contact info; at least one
    /// is required, and every one given must match. Names match Thai or English. Contact info matches
    /// the address or any <c>TblAccountDetail</c> row (phone, e-mail, ...). Returns at most
    /// <see cref="MaxSearchResults"/> accounts.
    /// </summary>
    [HttpGet("GetAccounts")]
    [EndpointSummary("ค้นหาผู้ติดต่อจากชื่อ นามสกุล หรือเบอร์/อีเมล/ที่อยู่")]
    [EndpointDescription("""
        ค้นหาผู้ติดต่อที่เปิดใช้งาน ใช้กับหน้ารับสายและช่องค้นหาผู้ติดต่อ
        ต้องส่งอย่างน้อย 1 เงื่อนไข และต้องตรงทุกเงื่อนไขที่ส่ง ทุกตัวค้นแบบบางส่วน

        **Query**
        - `firstName` ส่วนหนึ่งของชื่อ ไทยหรืออังกฤษ
        - `lastName` ส่วนหนึ่งของนามสกุล ไทยหรืออังกฤษ
        - `contactInfo` ส่วนหนึ่งของที่อยู่ หรือของเบอร์/อีเมลใดก็ได้ของผู้ติดต่อ

        **ผลลัพธ์** 200 ผู้ติดต่อไม่เกิน 100 คน เรียงตามชื่อ แต่ละคนมีเบอร์/อีเมลที่เปิดใช้งานทั้งหมดใน `contacts` ไม่พบ = `[]`

        **Error** 400 ไม่ได้ส่งเงื่อนไขเลย

        เอกสารเต็ม: `docs/GetAccounts.md`
        """)]
    [ProducesResponseType(typeof(IEnumerable<AccountSearchResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAccounts(
        [FromQuery] string? firstName,
        [FromQuery] string? lastName,
        [FromQuery] string? contactInfo,
        CancellationToken cancellationToken)
    {
        firstName = firstName?.Trim();
        lastName = lastName?.Trim();
        contactInfo = contactInfo?.Trim();

        if (string.IsNullOrEmpty(firstName) && string.IsNullOrEmpty(lastName) && string.IsNullOrEmpty(contactInfo))
        {
            ModelState.AddModelError(
                string.Empty,
                $"At least one of {nameof(firstName)}, {nameof(lastName)} or {nameof(contactInfo)} is required.");
            return ValidationProblem(ModelState);
        }

        // Contains() becomes LIKE '%...%'. The DB collation is Thai_100_CS_AI, so it is case-sensitive.
        var accounts = _db.TblAccounts.AsNoTracking().Where(a => a.IsEnable == "T");

        if (!string.IsNullOrEmpty(firstName))
        {
            accounts = accounts.Where(a => a.FirstnameTh!.Contains(firstName) || a.FirstnameEn!.Contains(firstName));
        }

        if (!string.IsNullOrEmpty(lastName))
        {
            accounts = accounts.Where(a => a.LastnameTh!.Contains(lastName) || a.LastnameEn!.Contains(lastName));
        }

        if (!string.IsNullOrEmpty(contactInfo))
        {
            // Collect the matching ids with a UNION, then filter with IN. Neither table has an index on
            // these columns (TblAccount is a heap, TblAccountDetail has none on AccountId), and the
            // obvious "Address LIKE ... OR EXISTS (detail ...)" makes SQL Server re-scan
            // TblAccountDetail once per account: over 30 s, so the request timed out. The UNION scans
            // each table once and finishes in well under 100 ms.
            var matchingIds = _db.TblAccounts
                .Where(a => a.Address!.Contains(contactInfo))
                .Select(a => a.Id)
                .Union(_db.TblAccountDetails
                    .Where(d => d.IsEnable == "T" && d.Detail.Contains(contactInfo))
                    .Select(d => d.AccountId));

            accounts = accounts.Where(a => matchingIds.Contains(a.Id));
        }

        // Projected and untracked: TblAccount.Id has legacy duplicates, see ApplicationDbContext.Keys.cs.
        var results = await (
            from account in accounts
            join gender in _db.TblGenders.AsNoTracking() on account.GenderId equals gender.Id into genders
            from gender in genders.DefaultIfEmpty()
            orderby account.FirstnameTh, account.LastnameTh
            select new AccountSearchResponse
            {
                Id = account.Id,
                SalutationTh = account.SalutationTh,
                FirstnameTh = account.FirstnameTh,
                LastnameTh = account.LastnameTh,
                SalutationEn = account.SalutationEn,
                FirstnameEn = account.FirstnameEn,
                LastnameEn = account.LastnameEn,
                GenderId = account.GenderId,
                Gender = gender != null ? gender.NameTh : null,
                Birthdate = account.Birthdate,
                Address = account.Address,
                AreaId = account.AreaId,
                Zipcode = account.Zipcode,
                Remark = account.Remark,
                IsScret = account.IsScret,
                IsEnable = account.IsEnable,
                Created = account.Created,
            }).Take(MaxSearchResults).ToListAsync(cancellationToken);

        // Second query for the contacts of the accounts found, rather than one per account.
        var accountIds = results.Select(r => r.Id).Distinct().ToList();
        var contacts = (await _db.TblAccountDetails
                .AsNoTracking()
                .Where(d => accountIds.Contains(d.AccountId) && d.IsEnable == "T")
                .OrderBy(d => d.DetailType)
                .ThenBy(d => d.Detail)
                .Select(d => new { d.Id, d.AccountId, d.DetailType, d.Detail })
                .ToListAsync(cancellationToken))
            .ToLookup(d => d.AccountId);

        foreach (var result in results)
        {
            result.FullName = BuildFullName(result.SalutationTh, result.FirstnameTh, result.LastnameTh);
            result.Contacts = contacts[result.Id]
                .Select(d => new AccountContactResponse { Id = d.Id, DetailType = d.DetailType, Detail = d.Detail })
                .ToList();
        }

        return Ok(results);
    }

    /// <summary>
    /// Returns one account by <c>TblAccount.Id</c>, with its gender name and enabled contact details, in
    /// the shape of a <see cref="GetAccounts"/> row. Disabled accounts are returned too, so the account
    /// of an old service can still be shown; <c>IsEnable</c> tells them apart.
    /// </summary>
    [HttpGet("GetAccountById")]
    [EndpointSummary("ดูผู้ติดต่อหนึ่งคนจาก id")]
    [EndpointDescription("""
        คืนผู้ติดต่อหนึ่งคน (รูปแบบเดียวกับแถวของ `GetAccounts`) พร้อมชื่อเพศ และเบอร์/อีเมลที่เปิดใช้งานใน `contacts`
        ผู้ติดต่อที่ปิดใช้งานก็ได้ด้วย เพื่อให้เปิดดูผู้ติดต่อของเรื่องเก่าได้ ดูจาก `isEnable`

        **Query** `id` (บังคับ) = `accountId` ของผู้ติดต่อ

        **ผลลัพธ์** 200 ผู้ติดต่อ · ใช้โหลดฟอร์มก่อนแก้ด้วย `UpdateAccountById`

        **Error** 400 ไม่ได้ส่ง `id` · 404 ไม่พบผู้ติดต่อ

        เอกสารเต็ม: `docs/GetAccountById.md`
        """)]
    [ProducesResponseType(typeof(AccountSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAccountById(
        [FromQuery] string? id,
        CancellationToken cancellationToken)
    {
        // Ids are stored in upper case and the DB collation is case-sensitive.
        var accountId = id?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(accountId))
        {
            ModelState.AddModelError(nameof(id), "An id is required.");
            return ValidationProblem(ModelState);
        }

        var account = await _db.LoadAccountAsync(accountId, cancellationToken);
        if (account is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลผู้ติดต่อ"));
        }

        return Ok(account);
    }

    /// <summary>
    /// Replaces the editable columns of one account (names, gender, birth date, address, zip code,
    /// remark, flags) and returns it as <see cref="GetAccountById"/> does. Phone numbers and e-mail
    /// addresses (<c>TblAccountDetail</c>) are not touched. <c>Updated</c>/<c>UpdatedBy</c> come from the
    /// clock and the token; <c>Created</c>/<c>CreatedBy</c> are kept.
    /// </summary>
    [HttpPut("UpdateAccountById")]
    [EndpointSummary("แก้ไขข้อมูลผู้ติดต่อ (ไม่รวมเบอร์/อีเมล)")]
    [EndpointDescription("""
        แทนที่ข้อมูลของผู้ติดต่อทั้งชุด: ชื่อ-นามสกุลไทย/อังกฤษ เพศ วันเกิด ที่อยู่ พื้นที่ รหัสไปรษณีย์ หมายเหตุ `isScret` และ `isEnable`

        **Query** `id` (บังคับ) = `accountId`

        **Body** field เดียวกับ `AddNewAccount` แต่ไม่สนใจ `contacts`
        field ที่ไม่ส่งจะถูกบันทึกเป็นค่าว่าง จึงต้องส่งข้อมูลทั้งคน (เช่น ค่าที่ได้จาก `GetAccountById` แล้วแก้)
        แก้เบอร์/อีเมลใช้ `AddAccountDetail` / `UpdateAccountDetail` / `DeleteAccountDetail`

        **ผลลัพธ์** 200 ผู้ติดต่อหลังแก้ (รูปแบบเดียวกับ `GetAccountById`)
        `updated`/`updatedBy` มาจากเวลาปัจจุบันและ token ส่วน `created`/`createdBy` คงเดิม

        **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบผู้ติดต่อ

        เอกสารเต็ม: `docs/UpdateAccountById.md`
        """)]
    [ProducesResponseType(typeof(AccountSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAccountById(
        [FromQuery] string? id,
        [FromBody] UpdateAccountRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the change."));
        }

        // Ids are stored in upper case and the DB collation is case-sensitive.
        var accountId = id?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(accountId))
        {
            ModelState.AddModelError(nameof(id), "An id is required.");
            return ValidationProblem(ModelState);
        }

        // Projected and untracked: TblAccount.Id has legacy duplicates, see ApplicationDbContext.Keys.cs.
        var current = await _db.TblAccounts.AsNoTracking()
            .Where(a => a.Id == accountId)
            .Select(a => new { a.AreaId })
            .FirstOrDefaultAsync(cancellationToken);
        if (current is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลผู้ติดต่อ"));
        }

        // Some accounts hold a legacy AreaId that is not in TblArea (e.g. the text " ราขเทวี"), which cannot
        // pass the lookup check. Keeping that value is allowed, or saving an unchanged form would fail.
        await ValidateLookupsAsync(request, cancellationToken, keepAreaId: current.AreaId);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var now = DateTime.Now.ToString(LegacyDateFormat, CultureInfo.InvariantCulture);

        // A set-based UPDATE, so every duplicate row of this id gets the same values and none is lost
        // the way a tracked entity would collapse them.
        await _db.TblAccounts
            .Where(a => a.Id == accountId)
            .ExecuteUpdateAsync(s => s
                    .SetProperty(a => a.SalutationTh, request.SalutationTh)
                    .SetProperty(a => a.FirstnameTh, request.FirstnameTh)
                    .SetProperty(a => a.LastnameTh, request.LastnameTh)
                    .SetProperty(a => a.SalutationEn, request.SalutationEn)
                    .SetProperty(a => a.FirstnameEn, request.FirstnameEn)
                    .SetProperty(a => a.LastnameEn, request.LastnameEn)
                    .SetProperty(a => a.GenderId, request.GenderId)
                    .SetProperty(a => a.Birthdate, request.Birthdate)
                    .SetProperty(a => a.Address, request.Address)
                    .SetProperty(a => a.AreaId, request.AreaId)
                    .SetProperty(a => a.Zipcode, request.Zipcode)
                    .SetProperty(a => a.Remark, request.Remark)
                    .SetProperty(a => a.IsScret, request.IsScret)
                    .SetProperty(a => a.IsEnable, request.IsEnable)
                    .SetProperty(a => a.Updated, now)
                    .SetProperty(a => a.UpdatedBy, actingEmployeeId),
                cancellationToken);

        _logger.LogInformation(
            "Account {AccountId} updated by {ActingEmployeeId}.",
            accountId,
            actingEmployeeId);

        return Ok(await _db.LoadAccountAsync(accountId, cancellationToken));
    }

    /// <summary>
    /// The schema has no FK constraints on these columns, so a bad id would otherwise be stored
    /// happily. Check them against the lookup tables and report them as validation errors.
    /// </summary>
    /// <param name="keepAreaId">An update passes the account's current <c>AreaId</c>, which is accepted unchecked.</param>
    private async Task ValidateLookupsAsync(
        CreateAccountRequest request,
        CancellationToken cancellationToken,
        string? keepAreaId = null)
    {
        if (!string.IsNullOrEmpty(request.GenderId)
            && !await _db.TblGenders.AsNoTracking().AnyAsync(g => g.Id == request.GenderId, cancellationToken))
        {
            ModelState.AddModelError(nameof(request.GenderId), $"No TblGender row with Id '{request.GenderId}'.");
        }

        if (!string.IsNullOrEmpty(request.AreaId)
            && request.AreaId != keepAreaId
            && !await _db.TblAreas.AsNoTracking().AnyAsync(a => a.Id == request.AreaId, cancellationToken))
        {
            ModelState.AddModelError(nameof(request.AreaId), $"No TblArea row with Id '{request.AreaId}'.");
        }
    }

    /// <summary>
    /// Adds one phone number / e-mail (<c>TblAccountDetail</c> row) to an existing account and returns
    /// the account with all its enabled contacts.
    /// </summary>
    [HttpPost("AddAccountDetail")]
    [EndpointSummary("เพิ่มเบอร์โทร/อีเมลให้ผู้ติดต่อ")]
    [EndpointDescription("""
        เพิ่มเบอร์โทรหรืออีเมล 1 รายการ (1 แถวใน `TblAccountDetail`) ให้ผู้ติดต่อที่มีอยู่แล้ว

        **Query** `accountId` (บังคับ)

        **Body**
        - `detailType` จาก `ListOfValues/GetAccountDetailType`: `MOBILE` (ค่าเริ่มต้นเมื่อว่าง), `HOME`, `OFFICE`, `FAX`, `MAIL`
        - `detail` (บังคับ) เบอร์โทร หรืออีเมลเมื่อเป็น `MAIL`

        endpoint นี้ยังไม่บันทึกภูมิภาคของเบอร์

        **ผลลัพธ์** 201 ผู้ติดต่อพร้อมเบอร์/อีเมลที่เปิดใช้งานทั้งหมด

        **Error** 400 ข้อมูลไม่ถูกต้อง หรือผู้ติดต่อมีครบ 10 รายการแล้ว · 404 ไม่พบผู้ติดต่อ · 409 ผู้ติดต่อมีรายการนี้อยู่แล้ว

        เอกสารเต็ม: `docs/AccountDetail.md`
        """)]
    [ProducesResponseType(typeof(AccountSearchResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddAccountDetail(
        [FromQuery] string? accountId,
        [FromBody] AccountContactRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the change."));
        }

        var id = accountId?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(id))
        {
            ModelState.AddModelError(nameof(accountId), "An id is required.");
            return ValidationProblem(ModelState);
        }

        var (detailType, detail) = ValidateContact(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (!await _db.TblAccounts.AsNoTracking().AnyAsync(a => a.Id == id, cancellationToken))
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลผู้ติดต่อ"));
        }

        var current = await _db.TblAccountDetails.AsNoTracking()
            .Where(d => d.AccountId == id && d.IsEnable == "T")
            .Select(d => new { d.DetailType, d.Detail })
            .ToListAsync(cancellationToken);
        if (current.Count >= MaxContactsPerAccount)
        {
            ModelState.AddModelError("Contacts", $"At most {MaxContactsPerAccount} contacts are allowed.");
            return ValidationProblem(ModelState);
        }

        if (current.Any(d => d.DetailType == detailType && d.Detail == detail))
        {
            return Conflict(new MessageResponse(StatusCodes.Status409Conflict, "มีรายการติดต่อนี้อยู่แล้ว"));
        }

        var now = DateTime.Now.ToString(AccountDetailDateFormat, CultureInfo.InvariantCulture);
        // Id is left null: Add() assigns a UUID (see ApplicationDbContext.Keys.cs).
        _db.TblAccountDetails.Add(new TblAccountDetail
        {
            AccountId = id,
            DetailType = detailType,
            Detail = detail,
            IsEnable = "T",
            Created = now,
            CreatedBy = actingEmployeeId,
            Updated = now,
            UpdatedBy = actingEmployeeId,
        });
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Contact detail added to account {AccountId} by {ActingEmployeeId}.", id, actingEmployeeId);

        var account = await _db.LoadAccountAsync(id, cancellationToken);
        return account is null
            ? NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลผู้ติดต่อ"))
            : StatusCode(StatusCodes.Status201Created, account);
    }

    /// <summary>
    /// Changes the type and value of one enabled <c>TblAccountDetail</c> row and returns its account with
    /// all enabled contacts. <c>id</c> is <c>contacts[].id</c> from <c>GetAccountById</c>. A changed number
    /// also gets its own <c>RegionId</c> (see <see cref="RegionLookup"/>).
    /// </summary>
    [HttpPut("UpdateAccountDetail")]
    [EndpointSummary("แก้เบอร์โทร/อีเมล 1 รายการของผู้ติดต่อ")]
    [EndpointDescription("""
        เปลี่ยนชนิดและค่าของเบอร์/อีเมล 1 รายการที่เปิดใช้งาน ถ้าเบอร์เปลี่ยน ระบบหาภูมิภาคของเบอร์ใหม่ให้เอง

        **Query** `id` (บังคับ) = `contacts[].id` จาก `GetAccountById`

        **Body** `detailType` และ `detail` แบบเดียวกับ `AddAccountDetail`

        **ผลลัพธ์** 200 ผู้ติดต่อพร้อมเบอร์/อีเมลที่เปิดใช้งานทั้งหมด

        **Error** 400 ข้อมูลไม่ถูกต้อง · 404 ไม่พบรายการ (หรือถูกลบไปแล้ว) · 409 ผู้ติดต่อมีค่านี้ในรายการอื่นอยู่แล้ว

        เอกสารเต็ม: `docs/AccountDetail.md`
        """)]
    [ProducesResponseType(typeof(AccountSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateAccountDetail(
        [FromQuery] string? id,
        [FromBody] AccountContactRequest request,
        CancellationToken cancellationToken)
    {
        var actingEmployeeId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(actingEmployeeId))
        {
            return Unauthorized(new MessageResponse(
                StatusCodes.Status401Unauthorized,
                "Token has no sub claim; cannot attribute the change."));
        }

        var detailId = id?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(detailId))
        {
            ModelState.AddModelError(nameof(id), "An id is required.");
            return ValidationProblem(ModelState);
        }

        var (detailType, detail) = ValidateContact(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var row = await _db.TblAccountDetails.FirstOrDefaultAsync(d => d.Id == detailId && d.IsEnable == "T", cancellationToken);
        if (row is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบรายการติดต่อ"));
        }

        if (await _db.TblAccountDetails.AsNoTracking().AnyAsync(
                d => d.AccountId == row.AccountId && d.IsEnable == "T" && d.Id != detailId
                    && d.DetailType == detailType && d.Detail == detail,
                cancellationToken))
        {
            return Conflict(new MessageResponse(StatusCodes.Status409Conflict, "มีรายการติดต่อนี้อยู่แล้ว"));
        }

        // The region belongs to the number, so a new number gets its own (or NULL when none matches). An
        // unchanged number keeps its region, which may have been chosen by hand, unless it has none yet.
        if (row.Detail != detail || row.RegionId is null)
        {
            var regions = await RegionLookup.LoadAsync(_db, cancellationToken);
            row.RegionId = regions.FindByPhoneNo(detail)?.Id;
        }

        row.DetailType = detailType;
        row.Detail = detail;
        row.Updated = DateTime.Now.ToString(AccountDetailDateFormat, CultureInfo.InvariantCulture);
        row.UpdatedBy = actingEmployeeId;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Contact detail {DetailId} updated by {ActingEmployeeId}.", detailId, actingEmployeeId);

        var account = await _db.LoadAccountAsync(row.AccountId, cancellationToken);
        return account is null
            ? NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลผู้ติดต่อ"))
            : Ok(account);
    }

    /// <summary>
    /// Disables one <c>TblAccountDetail</c> row (<c>IsEnable</c> = <c>F</c>); the row is kept, as the legacy
    /// system does. Returns its account with the remaining enabled contacts.
    /// </summary>
    [HttpDelete("DeleteAccountDetail")]
    [EndpointSummary("ลบเบอร์โทร/อีเมล 1 รายการของผู้ติดต่อ")]
    [EndpointDescription("""
        ลบแบบระบบเดิม คือปิดใช้งาน (`IsEnable = F`) แถวยังอยู่ใน DB แต่จะไม่แสดงในรายการเบอร์/อีเมลอีก

        **Query** `id` (บังคับ) = `contacts[].id` จาก `GetAccountById`

        **ผลลัพธ์** 200 ผู้ติดต่อพร้อมเบอร์/อีเมลที่ยังเปิดใช้งาน

        **Error** 400 ไม่ได้ส่ง `id` · 404 ไม่พบรายการ (หรือถูกลบไปแล้ว)

        เอกสารเต็ม: `docs/AccountDetail.md`
        """)]
    [ProducesResponseType(typeof(AccountSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAccountDetail(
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

        var detailId = id?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(detailId))
        {
            ModelState.AddModelError(nameof(id), "An id is required.");
            return ValidationProblem(ModelState);
        }

        var row = await _db.TblAccountDetails.FirstOrDefaultAsync(d => d.Id == detailId && d.IsEnable == "T", cancellationToken);
        if (row is null)
        {
            return NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบรายการติดต่อ"));
        }

        row.IsEnable = "F";
        row.Updated = DateTime.Now.ToString(AccountDetailDateFormat, CultureInfo.InvariantCulture);
        row.UpdatedBy = actingEmployeeId;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Contact detail {DetailId} disabled by {ActingEmployeeId}.", detailId, actingEmployeeId);

        var account = await _db.LoadAccountAsync(row.AccountId, cancellationToken);
        return account is null
            ? NotFound(new MessageResponse(StatusCodes.Status404NotFound, "ไม่พบข้อมูลผู้ติดต่อ"))
            : Ok(account);
    }

    /// <summary>Upper-cases the type and trims the value; errors go to <see cref="ModelState"/>.</summary>
    private (string DetailType, string Detail) ValidateContact(AccountContactRequest request)
    {
        var type = NormalizeDetailType(request.DetailType);
        if (!AccountDetailTypes.Contains(type))
        {
            ModelState.AddModelError(
                nameof(request.DetailType),
                $"DetailType must be one of {string.Join(", ", AccountDetailTypes)}.");
        }

        var detail = request.Detail.Trim();
        if (detail.Length == 0)
        {
            ModelState.AddModelError(nameof(request.Detail), "The Detail field is required.");
        }

        return (type, detail);
    }

    /// <summary>Most contact rows one account can be created with (the largest existing account has 9).</summary>
    private const int MaxContactsPerAccount = 10;

    /// <summary>
    /// Trims, upper-cases the type and drops repeats of the same type and number. Errors are keyed
    /// <c>Contacts[i].DetailType</c> by the position the caller sent. Each contact also gets its region:
    /// the <c>RegionId</c> sent, or else the one its number belongs to.
    /// </summary>
    private List<(string DetailType, string Detail, RegionLookup.Region? Region)> ValidateContacts(
        CreateAccountRequest request,
        RegionLookup regions)
    {
        if (request.Contacts.Count > MaxContactsPerAccount)
        {
            ModelState.AddModelError(nameof(request.Contacts), $"At most {MaxContactsPerAccount} contacts are allowed.");
        }

        var result = new List<(string DetailType, string Detail, RegionLookup.Region? Region)>();
        for (var i = 0; i < request.Contacts.Count; i++)
        {
            var type = NormalizeDetailType(request.Contacts[i].DetailType);
            if (!AccountDetailTypes.Contains(type))
            {
                ModelState.AddModelError(
                    $"{nameof(request.Contacts)}[{i}].{nameof(AccountContactRequest.DetailType)}",
                    $"DetailType must be one of {string.Join(", ", AccountDetailTypes)}.");
                continue;
            }

            var detail = request.Contacts[i].Detail.Trim();
            if (!regions.TryResolve(request.Contacts[i].RegionId, detail, out var region))
            {
                ModelState.AddModelError(
                    $"{nameof(request.Contacts)}[{i}].{nameof(CreateAccountContactRequest.RegionId)}",
                    $"No enabled TblRegion row with Id '{request.Contacts[i].RegionId}'.");
                continue;
            }

            if (detail.Length > 0 && !result.Any(c => c.DetailType == type && c.Detail == detail))
            {
                result.Add((type, detail, region));
            }
        }

        return result;
    }

    /// <summary>Joins the Thai name parts, skipping the ones that are missing.</summary>
    private static string BuildFullName(string? salutation, string? firstname, string? lastname) =>
        string.Join(' ', new[] { salutation, firstname, lastname }
            .Where(part => !string.IsNullOrWhiteSpace(part)));

    private static AccountResponse ToResponse(TblAccount account) => new()
    {
        StatusCode = StatusCodes.Status201Created,
        Id = account.Id,
        SalutationTh = account.SalutationTh,
        FirstnameTh = account.FirstnameTh,
        LastnameTh = account.LastnameTh,
        SalutationEn = account.SalutationEn,
        FirstnameEn = account.FirstnameEn,
        LastnameEn = account.LastnameEn,
        GenderId = account.GenderId,
        Birthdate = account.Birthdate,
        Address = account.Address,
        AreaId = account.AreaId,
        Zipcode = account.Zipcode,
        Remark = account.Remark,
        IsScret = account.IsScret,
        IsEnable = account.IsEnable,
        Created = account.Created,
        CreatedBy = account.CreatedBy,
        Updated = account.Updated,
        UpdatedBy = account.UpdatedBy,
    };
}

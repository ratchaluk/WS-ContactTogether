# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

ASP.NET Core Web API (`net10.0`, controller-based) over an existing SQL Server database for a
contact-center / service-request ("Contact Together") system. The EF Core data layer is scaffolded
from the database (database-first); endpoints are hand-written controllers on top of it. There is
no solution file and no test project (`FilesTest/` is a placeholder, not tests).

## Team handoffs (read first)

Two people work on this backend, so **before starting any task, read the most recent
`docs/handoff-*.md`** (files are named `handoff-YYYY-MM-DD.md`; the newest date is the latest) and
skim `git log` to see what the team did recently. A `SessionStart` hook in
[.claude/settings.json](.claude/settings.json) loads the latest handoff into context automatically,
but open it directly if you need the full detail.

When you finish a meaningful piece of work, **write or update that day's handoff** (follow the
format of the existing ones: branch/build status, what was done per area, what is still pending).
This is how the other developer learns what changed without reading every commit.

## Commands

```powershell
dotnet build
dotnet run                          # uses the "http" launch profile -> http://localhost:5018
dotnet run --launch-profile https   # https://localhost:7066
dotnet run watch                    # same as dotnet run (the app ignores "watch"); no hot reload
```

Swagger UI (`/swagger`) is only mapped when `ASPNETCORE_ENVIRONMENT=Development`; both launch
profiles set it. In Development, [Helper/SwaggerBrowserLauncher.cs](Helper/SwaggerBrowserLauncher.cs)
logs the Swagger URL and opens it in the browser on startup. Turn that off with
`Swagger:OpenBrowser=false` (e.g. `dotnet run -- --Swagger:OpenBrowser=false`).

Every action carries a Thai `[EndpointSummary]` (the line Swagger shows beside the path) and a Thai
`[EndpointDescription]` (Markdown: what it does, query/body rules, result, errors, `docs/` link), which
Swashbuckle reads directly; XML comments are not fed to Swagger. Give new actions both, and keep them
in step when behaviour changes. Each controller's group description is in
[Helper/SwaggerTagDescriptions.cs](Helper/SwaggerTagDescriptions.cs); add a line there for a new controller.

[ContactTogetherApi.http](ContactTogetherApi.http) holds runnable request samples (VS / VS Code REST
clients). Its `login` request captures the token into `@token` for the requests after it; keep new
endpoint samples in that file.

### Secrets

`ConnectionStrings:DefaultConnection` and `Jwt:Key` are intentionally empty in
[appsettings.json](appsettings.json); the real values live in user secrets (`UserSecretsId`
`5bd7ea0f-c854-4557-bbae-52312de693be`). Startup throws if `Jwt:Key` is shorter than 32 characters.

```powershell
dotnet user-secrets list
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<value>"
dotnet user-secrets set "Jwt:Key" "<random value, 32+ chars>"
```

The rest of the `Jwt` section (`Issuer`, `Audience`, `ExpiresMinutes`) and the `Session` section are
safe to keep in `appsettings.json`. `ExpiresMinutes` (720) is the longest a session can last. Inactivity
(`Session:IdleMinutes`) ends it sooner.

### Regenerating the data layer

Models and `ApplicationDbContext` are **scaffolded output**. Do not hand-edit them, because the
next scaffold overwrites the changes. Re-scaffold after a schema change:

```powershell
dotnet ef dbcontext scaffold "Name=ConnectionStrings:DefaultConnection" Microsoft.EntityFrameworkCore.SqlServer `
  --context ApplicationDbContext --context-dir Data --output-dir Models --no-onconfiguring --force
```

Keep both the `Name=` connection argument and `--no-onconfiguring`. Without them the scaffolder
writes an `OnConfiguring` override into `ApplicationDbContext` that hard-codes the connection
string, password included, and emits a `CS1030` `#warning`. That override runs after the options
from `AddDbContext` in `Program.cs`, so it silently replaces the user-secrets connection string. It
also puts the password into git. If it ever shows up, delete the whole `OnConfiguring` method
before committing. `Program.cs` already configures the context, and nothing calls the
parameterless constructor.

There are no EF migrations and none should be added; the database is the source of truth.

## Git workflow

From [README.md](README.md): work on a new branch per task, push it, open a pull request on GitHub,
and wait for approval. Delete the branch (remote and local `git branch -D`) after it is merged.
[.github/workflows/telegram-pr.yml](.github/workflows/telegram-pr.yml) posts PR and review events to
Telegram. It is the only CI and does not build or test anything.

The project skill `.claude/skills/git-commit-guide` (`<type>(<scope>): <subject>`, English subject,
72 chars or fewer, present tense) was copied from a Next.js project. Its type list applies here, but
its scopes, `.env`/Prisma gotchas and `npm run lint` checklist do not. Use scopes that match this
repo (e.g. `auth`, `account`, `report`, `user-management`, `lov`, `data`). Existing history mixes
these with free-form Thai messages.

## Architecture

- [Program.cs](Program.cs): controllers, `ApplicationDbContext` on SQL Server, JWT bearer auth,
  Swagger (with a bearer scheme) in Development, QuestPDF licence and font registration, the
  `report-export` rate limiter, a CORS default policy, and `UseCors()` → `UseAuthentication()` →
  `UseAuthorization()` → `UseRateLimiter()`. CORS allows **any origin**, header and method (since
  2026-11-26), without credentials, and exposes `Content-Disposition` for export file names. The
  frontend itself still calls through its Vercel rewrite (`/api/backend/*`), which needs no CORS.
  Narrow the policy to the real frontend origins before release if open access is not wanted.
- [Reports/](Reports/): report export layouts and the PDF/Excel writers (see Exports below).
- [Auth/](Auth/): hand-written auth services. The singletons: `JwtTokenService`
  issues tokens, `PasswordVerifier` checks `TblEmployee.UserPassword`, and
  `MemoryTokenRevocationStore` holds logged-out `jti` values. `SessionService` (scoped) owns
  `TblSession`/`TblLoginHistory`, and `PagePermissionService` (scoped) reads the page rights of a role for
  `[RequirePage]` (see Authentication).
- [Realtime/](Realtime/): `InboxNotifier` (singleton `IInboxNotifier`) pushes "inbox may have changed"
  signals to the open `GET /Home/InboxStream` connections of an employee (see `HomeController` below).
- [Data/ApplicationDbContext.cs](Data/ApplicationDbContext.cs): a single `partial` DbContext with
  all mapping in `OnModelCreating`. **Put hand-written model configuration in a separate partial
  class implementing `OnModelCreatingPartial`** so re-scaffolding does not clobber it.
- [Models/](Models/): one scaffolded `partial` POCO per table, no data annotations.
- [Dtos/](Dtos/): hand-written request/response shapes. Never put these in `Models/`.
- [Controllers/](Controllers/): `[ApiController]` + `[Route("[controller]")]`. Controllers
  inject `ApplicationDbContext` directly and query with LINQ. There is no service or repository
  layer.

### Controllers

- `AuthController`: `POST /Auth/login`, `POST /Auth/logout`.
- `UserManagementController` (`POST AddEmployee`, `GET GetEmployeeProfile` and `GET GetMyPermission` for the caller,
  `GET GetAllEmployee` (paged table rows; its text filters compare in `Thai_100_BIN2`, because the linguistic
  Thai collation makes `LIKE` miss partly typed names), `GET GetEmployeeById` and `PUT UpdateEmployee` for
  the admin page; the update replaces every editable column but never the user name, password or picture,
  and replaces the groups only when `groupIds` is sent, because null means keep; its role rules are under Page rights),
  `AccountController` (`POST accounts`,
  `GET by-phone`), and `ListOfValuesController` (`GET channels`, lookup lists for UI drop-downs;
  `GetEmployeeGroup` + `GetEmployeeByGroup` feed the กลุ่ม/ผู้รับ drop-downs of the operation form;
  `GetRegionByPhoneNo` maps a phone number to its `TblRegion`; `GetCategory` lists every enabled `TblCategory` of all
  three `CategoryType` sets, flat, and the client filters (its old name `GetServiceType` was removed on 2026-12-10;
  `Admin/GetServiceType` is a different endpoint); `GetBroadcast` returns the caller's broadcasts of today, by
  `TblEmployeeGroup` membership;
  read-only, so master-data writes belong in `AdminController`).
  These set the house style: namespaced DTOs in `Dtos/`, `[ProducesResponseType]`, a
  `CancellationToken`, `AsNoTracking()` for reads, `ValidationProblem(ModelState)` for bad input,
  and `MessageResponse` for other errors. Because the schema has no FKs, these controllers check
  lookup ids (`GenderId`, `RoleId`, `AreaId`, …) against their tables in a `ValidateLookupsAsync`
  helper before inserting.
- `ReportController`: `POST /Report/GetReport01`…`GetReport07`, each a large multi-join LINQ query
  over `TblService`. The whole class, exports included, needs a token and the `Report` page right
  (`[RequirePage]` on the class, since 2026-12-24). It is a `partial` class. Its DTOs
  (`ServiceRequestReportRequest*`, `ServiceRequestReportDto`, …) live in
  [Dtos/RequestModel.cs](Dtos/RequestModel.cs) and [Dtos/ResponseModel.cs](Dtos/ResponseModel.cs)
  in the **global namespace**. Every report takes `ServiceRequestReportDateTimeRequest` (04 and 07
  take its subclasses `ServiceRequestReportRequestMainOrganization` and
  `ServiceRequestReportRequestService`): `P_Start`/`P_Finish` as ISO 8601 Thai
  local date-times, `yyyy-MM-ddTHH:mm:ss` (seconds optional, no offset or `Z`), parsed by
  `TryBuildDateTimeRange`. It uses `InvariantCulture` and does no time-zone conversion, so the
  server's locale and time zone do not affect it. The range includes the end value.
  - 01–04 and 07 filter `TblService.Created` by the full date-time. 02 = `Call_Back` `D` (dropped
    call), 03 = `Y` (callback wanted; its rows also carry `ContactNo`, the account's phone).
  - 07 also requires `P_Service`, a top-level `TblCategory.Id` (Q&A, Claim, …), compared with
    `TblService.CategoryId`. Those top-level categories point `RefId` at themselves.
  - 04 takes optional `P_MainOrg`/`P_SubOrg`: none = every organization, `P_MainOrg` alone = that
    organization or its direct sub-organizations (`org.Id` or `org2.Id`), `P_SubOrg` = only it.
  - 05/06 count contacts per day and use only the date part, because `TblContact.ContactStart`
    holds dates only. 05 counts contacts created by employees whose `Position` contains "Claim"; 06
    counts the rest (creator not Claim, in some group other than 39). Both count only the four
    top-level Non-Service categories.
  - Each report's query lives in a `LoadReportXXAsync` method that returns every row of the range,
    sorted. `GetReportXX` pages that list in memory, because EF Core 10 cannot translate
    `Count()`/`OFFSET` over a `Distinct()` of these projections. `ExportReportXX` uses the same
    method, so a file always matches the screen.
- **Exports**: `POST /Report/ExportReport01`…`07?format=xlsx|pdf`
  ([Controllers/ReportController.Export.cs](Controllers/ReportController.Export.cs)) take the
  `GetReportXX` body, ignore paging, and return a file. The `report-export` concurrency limiter
  (`ReportExport:MaxConcurrent`, default 2) answers 429 beyond that. Layouts (title, columns, legacy value formats) are in
  [Reports/ReportLayouts.cs](Reports/ReportLayouts.cs) and follow the legacy samples in
  `docs/report01.pdf`–`report06.pdf`. The writers in [Reports/Export/](Reports/Export/) are generic:
  Excel via SpreadCheetah (streams rows), PDF via QuestPDF (Community licence, Sarabun font embedded
  from `Assets/Fonts`). PDFs over 3,000 rows are generated in chunks, merged with QuestPDF's
  `DocumentOperation`, and numbered by an overlay, which keeps memory per chunk. Design notes and
  measurements: [docs/report-export-design.md](docs/report-export-design.md); frontend guide:
  [docs/report-api.md](docs/report-api.md).

#### Response shape and status codes

`GetReportXX` answer 200 with `PagedEnvelope<T>` ([Dtos/ResponseModel.cs](Dtos/ResponseModel.cs)):
`{ status, message, data, meta.pagination }`, with snake_case pagination keys. `message` is Thai
text that can be shown to users (`พบข้อมูล N รายการ` / `ไม่พบข้อมูล`). Bad input returns
`ValidationProblem(ModelState)`, and other failures return `MessageResponse`, as in the other
controllers. Never put `ex.Message` in a response.

| HTTP | When | Body |
|---|---|---|
| 200 | Success, **including a report with no rows** (`data: []`) | `PagedEnvelope<T>`, or the file for exports |
| 400 | Bad input: missing field, wrong format, start after finish, malformed JSON | ProblemDetails |
| 401 | No token, an expired token, or a logged-out token | empty (JwtBearer) |
| 403 | The role lacks the page right (`ไม่มีสิทธิ์ใช้งานส่วนนี้`), or a rule of the action forbids it | `MessageResponse` |
| 429 | Too many exports running at once | `MessageResponse` |
| 500 | Unexpected failure. Log it and answer `เกิดข้อผิดพลาดภายในระบบ` | `MessageResponse` |

A request the client cancels (`OperationCanceledException`) is not caught and gets no body.
- `HomeController`: the home page's two tabs, `GET GetInboxServices` (open services with an operation
  assigned to the caller whose status is `CLOSE` and `IsReceived = 'F'`) and `GET GetProcessingServices`
  (open services the caller owns). "Open" means status `IsType` `OPEN` or `PENDING`. Both page in the DB,
  sort by `Code` descending, and answer `PagedEnvelope<T>`. `POST /Services/ReceiveService` takes a
  service off the inbox. They replace neither `ServicesController.GetPendingServices` nor
  `GetInProcessServices`, which use other rules. Frontend guide: [docs/HomeServices.md](docs/HomeServices.md).
  `GET InboxStream` makes the inbox real-time: a Server-Sent Events stream (the frontend reaches it
  through its Vercel rewrite and `proxy.ts`, like `/Helper/time/stream`) that sends `ready` on connect
  and `inbox` (`InboxSignal`: `reason`, `serviceId`) when the caller's inbox may have changed. It only
  signals; the client reloads `GetInboxServices`. It pings every 25 s (Vercel cuts proxied streams
  silent for 120 s) and closes on logout, token expiry or after 30 min. The signals come from
  `ServicesController.NotifyInbox`, called after the change is saved in `AddNewServiceOperations`,
  `UpdateServiceOperations`, `DeleteServiceOperations`, `ReceiveService`, `CancelServices` and `UpdateService` (on
  close or reopen). **Any new code that changes `TblActivity.OwnerId`/`IsReceived`/`IsEnable`/`StatusId`, or a
  service's open/closed state, must call it too.** Frontend guide: [docs/InboxStream.md](docs/InboxStream.md).
  Backend walkthrough of the whole controller: [docs/HomeController.md](docs/HomeController.md).
- `AdminController` (each action has the `[RequirePage]` of its own sub-menu): master data of the admin page, all in
  one file. `GetGroup`/`AddGroup`/`UpdateGroup`/`DeleteGroup` manage `TblUserGroup` (delete means
  `Enable = F`; the next `GroupId` is taken under an app lock).
  `GetGender`/`AddGender`/`UpdateGender`/`DeleteGender` do the same for `TblGender` (delete means `IsEnable = F`; setting `isDefault`
  clears it on the other rows, under an app lock), and `…Channel` for `TblChannel` by the same rules, plus
  `remark` (the call page's regular expression; null keeps it on update). `…Status` manage `TblStatus` (two
  levels per `StatusType`; one default per sibling group; `RefId`, `StatusType` and `IsType` never change, because
  `IsType` decides whether services are open; the last enabled `ACTIVITY`/`CLOSE` status, which `AddNewService`
  needs, cannot be disabled). `…Level` manage `TblLevel` (one default per `LevelType`, which never changes).
  `…ServiceType` manage `TblCategory` (all three `CategoryType` trees; depth is capped for `CONTACT` and
  `ACTIVITY`; `ServicesController.InitialOperationCategoryId` cannot be disabled; reports 05/06 and the frontend
  match some category names, see [docs/ServiceType.md](docs/ServiceType.md)). `…Organization` manage `TblOrganization`
  (two levels, กระทรวง → กรม; `RefId` never changes; disabling a main organization disables its enabled
  sub-organizations too, as the legacy page did, and enabling it again does not bring them back; `AddNewService` accepts
  only an enabled organization, `UpdateService` also the service's current one; its `GetOrganization` is the only paged one, a `PagedEnvelope` with `search`/`refId` filters;
  [docs/Organization.md](docs/Organization.md)). `…Broadcast` manage `TblBroadcast` and its `TblBroadcastGroup` rows
  (the top bar's announcements; descriptions are unsanitized HTML, so the frontend sanitizes them; `Seq` of the enabled
  ones is renumbered 1..n on every write, as the legacy page did; no groups = everyone; dates are date-only and
  `DateExpire` is the last day shown; [docs/Broadcast.md](docs/Broadcast.md)). Their `GetXxx` include disabled rows, unlike the drop-down
  lists of `ListOfValuesController`. Employees stay in `UserManagementController`.
  `…Role` manage `TblRole` (disabling the caller's own role, or one that enabled employees still have, is 409; `IsAdmin` is
  stored only and gives no rights), `GetRolePage`/`UpdateRolePage` the rights of one role as a whole set (a page left out
  loses its row; the caller cannot take `RolePage` from their own role), and `GetPage` is the read-only page register
  ([docs/Permission.md](docs/Permission.md)).
  `GET Secret/Services`, `Secret/Contacts` (paged, latest first, disabled rows included) and `Secret/Service?code=|id=`
  are read-only views for checking what was saved without SSMS: every column of `TblService`/`TblContact`/`TblActivity`
  as stored, plus the name behind each id (a null name beside a filled id = an id that matches no row). The detail lists
  every `TblActivity` line and the `TblContact` rows they point at ([docs/Secret.md](docs/Secret.md)).
- `WeatherForecastController` + [WeatherForecast.cs](WeatherForecast.cs)
  are leftover template code and can be deleted.

When inserting rows, follow the existing conventions. Leave `Id` unset (see **Keys** below), and
take `CreatedBy`/`UpdatedBy` from the token's `sub` claim, never from the request body.

### Authentication

Endpoints opt in with `[Authorize]`; anything without it is anonymous.

- **Passwords** — `TblEmployee.UserPassword` is an unconstrained `nvarchar(255)` (widened from
  `varchar(50)` on 2026-10-07). Nearly every row uses the legacy GCC web application's format,
  `MD5String(encryptString(pw))` from `2022GCC/ClassCode/General/GeneralClass.cs`: RC2-CBC with a
  fixed key and IV, Base64, then MD5 as 32 lower-case hex digits, unsalted. That application still
  logs users in against this column, so `IPasswordVerifier.Hash` writes this format; always store new
  passwords through it. **Do not switch to a plain `MD5(password)`**: it matches almost no rows.
  `Verify` also accepts a bare MD5 digest, an ASP.NET Core PBKDF2 hash, and plain text; the plain-text
  fallback is on by default, so set `Auth:AllowLegacyPlaintextPasswords` to `false` once no rows need it.
- **Sessions** (since 2026-12-02, [Auth/SessionService.cs](Auth/SessionService.cs), frontend guide
  [docs/Session.md](docs/Session.md)) — login writes `TblLoginHistory` (success, and failures of an existing
  employee with the reason in `Remark`) and opens a `TblSession` row whose `Id` is the token's `jti`.
  `TokenHash` is the SHA-256 hex of the token, never the token itself. `ServerName` holds the caller's
  `User-Agent`. `OnTokenValidated` in `Program.cs` calls `ISessionService.ReSignAsync` (the "ReSignToken")
  on every request with a token. It rejects a missing, expired or ended session (401), and slides
  `ExpiresAt` to now + `Session:IdleMinutes` (60), capped at `SessionTime` + `Jwt:ExpiresMinutes`
  (720, the token's own lifetime). It writes at most once per `Session:ReSignIntervalSeconds`. Endpoints
  marked `[SkipSessionReSign]` (`InboxStream`) only check the session. A token without a session row (any
  hand-signed test token) is rejected.
- **Logout** — sets `TblSession.ExpiresAt` to now, which works on every instance. It also records the
  `jti` in [Auth/MemoryTokenRevocationStore.cs](Auth/MemoryTokenRevocationStore.cs) until its `exp`, which
  is per-process and lets open InboxStreams on this instance close at the next heartbeat. `InboxNotifier`
  is per-process too and would need a shared bus (Redis pub/sub) across instances.
- **Claims** — `sub` = `TblEmployee.Id`, `name` = `UserName`, `role` = `RoleId`, `org` =
  `OrganizationId`, `lang` = `DefaultLanguage`. Inbound claim mapping is disabled, so these arrive
  under exactly those names (constants are in [Auth/AuthClaimTypes.cs](Auth/AuthClaimTypes.cs)).
  `role` is the raw `RoleId`, so `[Authorize(Roles = ...)]` matches ids, not names. Use `[RequirePage]` instead.
- **Page rights** (since 2026-12-24, frontend guide [docs/Permission.md](docs/Permission.md), design and decisions
  [docs/plan-role-permission.md](docs/plan-role-permission.md)) — `[RequirePage(PageCodes.X, PageRight.Insert)]`
  ([Auth/RequirePageAttribute.cs](Auth/RequirePageAttribute.cs)) requires a token and that flag, plus `IsOpen`, in the
  `TblRolePage` row of the caller's role. A page is known by its code, `TblPage.PageFileName`
  ([Auth/PageCodes.cs](Auth/PageCodes.cs)). Rights are cached per role for 60 s; code that writes `TblRole` or
  `TblRolePage` must call `IPagePermissionService.Evict`. **`Permissions:Enforce` is `false` for now: a missing right is
  only logged as a warning.** Turn it on after the team has run
  [docs/sql/patch-role-permission.sql](docs/sql/patch-role-permission.sql); before that QA has no rights at all. Actions
  with `AlwaysEnforce` (writes to roles and rights, `CancelServices`) answer 403 either way. `Services` (except
  `CancelServices`), `Account`, `Contact`, `Home` and `ListOfValues` only need a token. Give every new `AdminController`
  action a `[RequirePage]`; Swagger adds the right to its description by itself.
  Always on, whatever `Enforce` says: `UpdateEmployee` saves only the profile columns of someone without the `Employee`
  page who edits themselves (the other fields are ignored, not refused), nobody can change their own role, nobody can give
  a role with a higher secrecy level than their own ([Helper/AssignableRoles.cs](Helper/AssignableRoles.cs), the legacy
  rule), and changing someone's role ends all their sessions.

### Domain shape

`TblService` is the central service-request entity (opened/closed dates, incoming/outgoing
channel, owner, category, status, severity/priority/secrecy levels, area, organization). Its `Id`
(`varchar(200)`) has been the primary key (`PK_TblService`, non-clustered) since 2026-11-26.
`AddNewService`/`UpdateService` still write it with SQL from before then, and could move to EF.
`ContactId` (`uniqueidentifier`, since 2026-12-15) links the call that opened it: `AddNewService` requires it and
`UpdateService` takes it optionally (`""` clears). The API speaks it in `TblContact.ID` form (32 upper-case hex,
[Helper/ContactIds.cs](Helper/ContactIds.cs)), and every service response returns it that way; older services have NULL.
`Summary` and `Service_Reference_Link` are `nvarchar(max)`.
`TblActivity` is its per-request work log (`Id` is a `uniqueidentifier` filled by
`newsequentialid()` and the table's primary key since 2026-11-25; `ApplicationDbContext.Keys.cs` still
declares it from before the DB had the PK, which is now redundant but harmless; `Line` numbers the rows of one service from 1; `ContactId` → `TblContact` holds the caller's number,
which the reports and the legacy application read, so `AddNewService` (for Line 1) and `AddNewServiceOperations`
require an existing one; the legacy application filled it from the session). `TblReOpenService` logs reopenings
(`ServiceId` + `Line`, written by `UpdateService`, which answers 403 when the service closed more than 60 minutes
ago and the token's `role` is not System Admin, Supervisor or Super User by `TblRole.NameEn`; `CancelServices` cancels up to
100 services by `Code`, setting the status "ทำซ้ำ" and `DateClosed`. `Code` is **not unique** (54 codes repeated on 2026-12-24), so it
skips a code with more than one open service; the older `TblReopenedLog`, composite key `SrId` +
`Line`, is unused). `TblContact` is the call log: one row per call, written by `POST /Contact/AddNewContact` when the
agent confirms the call page (before searching or opening a service, never at open-service time; see
[docs/AddNewContact.md](docs/AddNewContact.md)); reports 05/06 count its rows by the date of `ContactStart` (when the
call started, sent by the frontend), and it has no account or call-count column. `ContactEnd` is the confirm time until
`AddNewService` moves it to the time the service is saved, as the legacy application did (only forward;
`AddNewServiceOperations` leaves it alone, because it also runs outside a call). Since 2026-12-22 `AddNewService` also
sets the service's `DateOpened` (and so Line 1's start) to the call's `ContactStart`, as the legacy application did, so
every service of one call opens at the same time; the request's `dateOpened` is used only for a call without one
(`UpdateService` still takes `dateOpened`).
`TblContact.IsService` (since 2026-12-16) is `T` when the call type sits under the "Service" root
(`ContactController.ServiceRootId`: New Service, Follow Up) and `F` otherwise; it does not mean a service was opened.
`AddNewContact` writes it by the same rule the one-off SQL used for older rows; nothing writes `MenuIVR`.
`TblAccount`/`TblAccountDetail` is the caller/contact side. In `TblAccountDetail`,
`DetailType` is `MOBILE`/`HOME`/`OFFICE`/`FAX`/`MAIL`.
`TblAccountDetail.RegionId` and `TblContact.RegionId` point at `TblRegion` (no FK). `Helper/RegionLookup.cs` finds it
from the first 3 digits of the number (any length): the longest matching prefix in `TblPhoneRegion`, or the region named
`มือถือ` for 033/06/08/09, which have no rows there. `AddNewAccount`, `AddNewContact` and
`UpdateAccountDetail` write it; `AddAccountDetail` does not yet. `TblEmployee` + `TblRole` + `TblRolePage` is
the agent side and per-page permission matrix. Agents belong to groups: `TblUserGroup` (`int`
`GroupId`, not generated by the DB; `Enable` is `char(1)` `T`/`F`; two levels via `RefGroupId`, a main
group points at itself) and the keyless mapping `TblEmployeeGroup` (`EmployeeId`, `GroupId` as text; many groups per employee, no unique key by
decision, so `UserManagementController.ChangeGroupsAsync` writes it with SQL under a per-employee app lock).
`TblActivity.GroupId` stores the group id as text too. `TblOrganizationGroup` is an older copy of the
sub-groups and is unused. `TblRunning` drives formatted running numbers for
codes such as service-request numbers. Reports resolve the "main organization" by joining
`TblOrganization` twice (`org.RefId` → parent).

### Conventions inherited from the database

These are quirks of the existing schema. Do not "clean them up" in the models:

- **Flags are `string`, not `bool`** — `IsEnable`, `IsDefault`, `IsAdmin`, `TblAccount.IsScret` (sic), etc. are
  `nvarchar(10)`. Compare/assign them as strings; do not change the property types.
- **Keys are `string`** (`nvarchar(50)`), not `int`/`Guid`, across nearly every table.
  New rows get a UUID key automatically (32 upper-case hex chars, no dashes): `ApplicationDbContext.Keys.cs`
  attaches `GuidStringValueGenerator` to every single-string primary key, so leave `Id` unset when
  inserting. Use `GuidStringValueGenerator.NewId()` if you need an id before `Add()`.
- **Dates are mixed.** `TblService.Created`/`Updated`/`DateOpened`/`DateClosed`/`OnScene`,
  `TblContact.ContactStart`/`ContactEnd` and `TblOrganization.Created`/`Updated` (since 2026-12-10, write them with
  `AdminController.NowToSecond`) are `datetime2(0)` (`DateTime?`) holding Thai local time, so
  compare them as `DateTime`. They used to be text, and copies of the database that still have text
  columns no longer match these models. `TblStatus.Created`/`Updated` are text too, but
  as `2011-06-06 15:13:35.0000000`. Other date columns (`TblAccount`, `TblEmployee`, …) are still
  month-first text such as `05/30/2024 15:26`, which the legacy application parses. Write them with
  the `LegacyDateFormat` constant of `AccountController`/`UserManagementController`, and filter them
  in SQL with `ApplicationDbContext.ParseLegacyDate`.
- **Lookup tables are self-referencing hierarchies** via `RefId` → `Ref` / `InverseRef`:
  `TblCategory`, `TblArea`, `TblStatus`, `TblOrganization`. The root/parent convention matters when
  querying these.
- **Bilingual columns** — most reference data carries `NameTh` / `NameEn` (and
  `SalutationTh`/`FirstnameTh`/… on people). The DB collation is `Thai_100_CS_AI` (case-sensitive,
  accent-insensitive), so string comparisons executed in SQL are case-sensitive.
- Most navigation properties were **not** scaffolded because the schema lacks the corresponding FK
  constraints — only a handful exist (`TblAccountDetail→TblAccount`,
  `TblService→TblStatus`, `TblRolePage→TblRole`, `TblReportParameter→TblReport`,
  `TblBroadcastGroup→TblBroadcast`, plus the self-references). Expect to join on ID columns
  manually rather than assuming a navigation exists.
- `TblAccount1` maps the keyless legacy import table `TblAccounts` (columns literally named
  `Column1 Address`, etc.). It is a staging artifact, distinct from `TblAccount`.

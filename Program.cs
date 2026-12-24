using System.Text;
using ContactTogetherApi.Auth;
using ContactTogetherApi.Data;
using ContactTogetherApi.Dtos;
using ContactTogetherApi.Helper;
using ContactTogetherApi.Realtime;
using ContactTogetherApi.Reports.Export;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();

// CORS: any origin may call the API from a browser. The token travels in the Authorization header,
// not a cookie, so no credentials are allowed (AllowAnyOrigin cannot be combined with them anyway).
// Content-Disposition is exposed so a page can read the file name of a report export.
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy
        .AllowAnyOrigin()
        .AllowAnyHeader()
        .AllowAnyMethod()
        .WithExposedHeaders("Content-Disposition")));

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Authentication ------------------------------------------------------------

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();

if (jwtSettings.Key.Length < 32)
{
    throw new InvalidOperationException(
        $"{JwtSettings.SectionName}:Key must be at least 32 characters. Set it in user secrets: " +
        $"dotnet user-secrets set \"{JwtSettings.SectionName}:Key\" \"<random value>\"");
}

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));
builder.Services.Configure<SessionSettings>(builder.Configuration.GetSection(SessionSettings.SectionName));
builder.Services.AddScoped<ISessionService, SessionService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ITokenRevocationStore, MemoryTokenRevocationStore>();
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.AddSingleton<IPasswordVerifier, PasswordVerifier>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Keep "sub", "jti" and friends as-is instead of rewriting them to WS-Federation claim URIs.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Name,
            RoleClaimType = AuthClaimTypes.Role,
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var tokenId = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                var services = context.HttpContext.RequestServices;

                // Logout revokes a token by its jti; this instance rejects it at once without a DB read.
                if (string.IsNullOrEmpty(tokenId) || services.GetRequiredService<ITokenRevocationStore>().IsRevoked(tokenId))
                {
                    context.Fail("This token has been revoked.");
                    return;
                }

                // ReSignToken: the token must have a live TblSession row (id = jti), and every call moves
                // its expiry forward. A logout on any instance or 60 idle minutes end it here.
                if (!Guid.TryParse(tokenId, out var sessionId) || context.SecurityToken is not JsonWebToken jwt)
                {
                    context.Fail("This token has no session.");
                    return;
                }

                var extend = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<SkipSessionReSignAttribute>() is null;
                var expiresAt = await services.GetRequiredService<ISessionService>()
                    .ReSignAsync(sessionId, jwt.EncodedToken, extend, context.HttpContext.RequestAborted);

                if (expiresAt is null)
                {
                    context.Fail("The session has expired.");
                    return;
                }

                context.HttpContext.Items[SessionService.SessionExpiresAtItem] = expiresAt.Value;
            },
            // A missing page right ([RequirePage]) is the only thing that forbids a logged-in caller here.
            OnForbidden = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return context.Response.WriteAsJsonAsync(
                    new MessageResponse(StatusCodes.Status403Forbidden, PagePermissionService.ForbiddenMessage),
                    context.HttpContext.RequestAborted);
            },
        };
    });

// Page rights per role ([RequirePage], TblRolePage). Only logged while Permissions:Enforce is false.
builder.Services.Configure<PermissionSettings>(builder.Configuration.GetSection(PermissionSettings.SectionName));
builder.Services.AddScoped<IPagePermissionService, PagePermissionService>();
builder.Services.AddScoped<IAuthorizationHandler, RequirePageHandler>();
builder.Services.AddAuthorization();

// Real-time inbox (GET /Home/InboxStream) -------------------------------------

builder.Services.AddSingleton<IInboxNotifier, InboxNotifier>();

// Report export (ExportReport01-07) ----------------------------------------

QuestPDF.Settings.License = LicenseType.Community;
// A character the font cannot draw becomes a placeholder instead of failing the whole export.
QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
ReportFonts.Register();

var exportSection = builder.Configuration.GetSection(ReportExportOptions.SectionName);
builder.Services.Configure<ReportExportOptions>(exportSection);
var exportOptions = exportSection.Get<ReportExportOptions>() ?? new ReportExportOptions();

builder.Services.AddRateLimiter(options =>
{
    // Exports are heavy (whole date range, file generation), so only a few may run at once.
    options.AddConcurrencyLimiter(ReportExportOptions.RateLimitPolicy, limiter =>
    {
        limiter.PermitLimit = Math.Max(1, exportOptions.MaxConcurrent);
        limiter.QueueLimit = 0;
    });
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new MessageResponse(StatusCodes.Status429TooManyRequests, "มีการ Export อื่นกำลังทำงาน กรุณาลองใหม่อีกครั้ง"),
            cancellationToken);
    };
});

// ---------------------------------------------------------------------------

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the token returned by /Auth/login (without the \"Bearer \" prefix).",
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, document)] = [],
    });

    // Each action's own description comes from its [EndpointSummary]/[EndpointDescription].
    options.DocumentFilter<SwaggerTagDescriptions>();
    options.OperationFilter<RequirePageOperationFilter>();
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.OpenSwaggerOnStart();
}

app.UseHttpsRedirection();

// Before authentication, so preflight (OPTIONS) requests get their CORS headers without a token.
app.UseCors();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

app.Run();

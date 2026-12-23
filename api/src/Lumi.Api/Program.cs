using System.Threading.RateLimiting;
using Lumi.Api.Features.Admin;
using Lumi.Api.Features.Auth;
using Lumi.Api.Features.Config;
using Lumi.Api.Features.Leaderboards;
using Lumi.Api.Features.Inbox;
using Lumi.Api.Features.Market;
using Lumi.Api.Features.Obstacles;
using Lumi.Api.Features.Payments;
using Lumi.Api.Features.Rivers;
using Lumi.Api.Features.Settlements;
using Lumi.Api.Features.Site;
using Lumi.Api.Features.Ads;
using Lumi.Api.Features.Saves;
using Lumi.Api.Features.Trades;
using Lumi.Api.Features.Worlds;
using Lumi.Api.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, logger) => logger.ReadFrom.Configuration(context.Configuration));

// --- Cơ sở dữ liệu ---
string connectionString = builder.Configuration.GetConnectionString("Lumi")
    ?? throw new InvalidOperationException("Thiếu ConnectionStrings:Lumi (đặt qua biến môi trường ConnectionStrings__Lumi).");
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));

// --- Đăng nhập bằng JWT ---
// Đánh dấu trong HttpContext.Items khi token hợp lệ nhưng tài khoản đã bị khóa
const string SuspendedItem = "lumi.accountSuspended";
// Đánh dấu khi token đã bị thu hồi (đăng xuất / khóa / đổi role) hoặc thiếu claim kind, tv
const string RevokedItem = "lumi.tokenRevoked";
var jwt =builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key phải dài ít nhất 32 ký tự (đặt qua biến môi trường Jwt__Key).");

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
var sessions = new SessionPolicy(builder.Configuration.GetValue<bool>("Sessions:Enabled"));
builder.Services.AddSingleton(sessions);
var portal = builder.Configuration.GetValue<bool>("AdminPortal:Enabled") ? new AdminPortal(builder.Configuration) : null;
if (portal != null) builder.Services.AddSingleton(portal);
bool realtime = sessions.Enabled && portal?.AdminOnly != true;
if (realtime)
{
    builder.Services.AddSignalR(options =>
    {
        options.MaximumReceiveMessageSize = 1024;
        options.ClientTimeoutInterval = TimeSpan.FromSeconds(45);
        options.KeepAliveInterval = TimeSpan.FromSeconds(10);
    });
    builder.Services.AddSingleton<Microsoft.AspNetCore.SignalR.IUserIdProvider, PlayerUpdateIds>();
    builder.Services.AddHostedService<UpdateRelay>();
}
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton(new LauncherTickets(TimeProvider.System));
builder.Services.AddSingleton<IPasswordHasher<PlayerAccount>, PasswordHasher<PlayerAccount>>();
builder.Services.AddSingleton<GameConfigService>();
builder.Services.AddSingleton<PublicLeaderboardCache>();
if (portal?.AdminOnly!=true)
{
builder.Services.AddHostedService<ListingExpiryService>();
builder.Services.AddHostedService<TradeExpiryService>();
builder.Services.AddHostedService<PaymentExpiryService>();
builder.Services.AddHostedService<VnPayReconcileService>();
}
builder.Services.AddHttpClient<VnPayClient>(client => client.Timeout = TimeSpan.FromSeconds(15));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Giữ nguyên tên claim "sub", "name", "role" thay vì đổi sang URI dài của .NET
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = sessions.Enabled ? jwt.Audience + ".sessions" : jwt.Audience,
            IssuerSigningKey = jwt.SigningKey(),
            NameClaimType = "name",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        // 401 cũng trả problem+json có code, để client nhận ra hết phiên và mở lại màn đăng nhập
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context => sessions.Enabled ? BrowserSession.ReadCookie(context) : Task.CompletedTask,
            // Kiểm tra token với database ở mỗi request (một query):
            //  - tài khoản bị admin khóa (hoặc đã xóa): token còn hạn cũng hết tác dụng ngay → 403 ACCOUNT_SUSPENDED
            //  - token đã bị thu hồi: claim "tv" khác token_version (token game) / admin_token_version (token admin),
            //    do đăng xuất, bị khóa hoặc đổi role → 401 TOKEN_REVOKED
            //  - token cấp trước khi có claim "kind"/"tv" (trước migration 019) cũng bị coi là thu hồi:
            //    mọi người phải đăng nhập lại một lần sau khi cập nhật server
            OnTokenValidated = async context =>
            {
                if (!Guid.TryParse(context.Principal?.FindFirst("sub")?.Value, out Guid playerId))
                {
                    context.Fail("Token has no player id.");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<NpgsqlDataSource>();
                if (sessions.Enabled)
                {
                    if (!BrowserSession.Matches(context.Request, context.Principal!))
                    {
                        context.Fail("Session does not match this tab.");
                        return;
                    }
                    var ct = context.HttpContext.RequestAborted;
                    await using var conn = await db.OpenConnectionAsync(ct);
                    if (await SessionAccess.FailureAsync(conn, context.Principal!, ct, recordActivity: true) is string failure)
                    {
                        context.HttpContext.Items[failure == ErrorCodes.AccountSuspended ? SuspendedItem : RevokedItem] = failure;
                        context.Fail("Session unavailable.");
                    }
                    return;
                }

                await using var cmd = db.CreateCommand(
                    "select player_locked(is_suspended,suspended_until), token_version, admin_token_version from players where id = @p");
                cmd.Parameters.AddWithValue("p", playerId);
                await using var reader = await cmd.ExecuteReaderAsync(context.HttpContext.RequestAborted);
                if (!await reader.ReadAsync(context.HttpContext.RequestAborted) || reader.GetBoolean(0))
                {
                    context.HttpContext.Items[SuspendedItem] = true;
                    context.Fail("Account suspended.");
                    return;
                }

                string? kind = context.Principal!.FindFirst(TokenKinds.ClaimKind)?.Value;
                int? current = kind switch
                {
                    TokenKinds.Player => reader.GetInt32(1),
                    TokenKinds.Admin => reader.GetInt32(2),
                    _ => null
                };
                if (current == null
                    || !int.TryParse(context.Principal.FindFirst(TokenKinds.ClaimVersion)?.Value,
                        System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int version)
                    || version != current)
                {
                    context.HttpContext.Items[RevokedItem] = true;
                    context.Fail("Token revoked.");
                    return;
                }
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                IResult problem =
                    context.HttpContext.Items.ContainsKey(SuspendedItem)
                        ? ApiProblem.Create(403, ErrorCodes.AccountSuspended, "This account can't be used right now.")
                    : context.HttpContext.Items[RevokedItem] as string == SessionAccess.Replaced
                        ? SessionAccess.Lost()
                    : context.HttpContext.Items.ContainsKey(RevokedItem)
                        ? ApiProblem.Create(401, ErrorCodes.TokenRevoked, "You were signed out. Log in again to continue.")
                        : ApiProblem.Create(401, ErrorCodes.Unauthorized, "Log in again to continue.");
                await problem.ExecuteAsync(context.HttpContext);
            }
        };
    });
builder.Services.AddAuthorization();

// --- Giới hạn số lần thử đăng nhập theo IP (client hiện "Too many attempts") ---
int authPerMinute = builder.Configuration.GetValue("RateLimit:AuthPerMinute", 10);
int launcherPerMinute = builder.Configuration.GetValue("RateLimit:LauncherPerMinute", 20);
// API công khai cho website (xếp hạng cho khách): rộng hơn đăng nhập nhưng vẫn chặn quét liên tục
int publicPerMinute = builder.Configuration.GetValue("RateLimit:PublicPerMinute", 60);
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("otp", context => RateLimitPartition.GetFixedWindowLimiter(
        "otp:" + context.Connection.RemoteIpAddress,
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPerMinute, Window = TimeSpan.FromMinutes(1) }));
    // Two calls per launch. Never spend password attempts on ticket exchange.
    options.AddPolicy("launcher", context => RateLimitPartition.GetFixedWindowLimiter(
        "launcher:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = launcherPerMinute, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("public", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = publicPerMinute, Window = TimeSpan.FromMinutes(1) }));

    options.OnRejected = async (context, _) =>
        await ApiProblem.Create(429, ErrorCodes.TooManyRequests, "Too many attempts. Wait a minute, then try again.")
            .ExecuteAsync(context.HttpContext);
});

// --- Mọi lỗi đều là problem+json có trường code ---
// Body JSON hỏng trả 400 cả khi chạy Development (mặc định dev ném exception thành 500)
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        int status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
        context.ProblemDetails.Extensions.TryAdd("code", ApiProblem.DefaultCode(status));
    };
});

// --- Chạy sau cloudflared (cùng máy): lấy IP thật của người chơi từ X-Forwarded-For ---
// Chỉ tin proxy loopback (mặc định), để giới hạn đăng nhập theo IP không gộp mọi người vào 127.0.0.1
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

// --- Tài liệu API /swagger (Swagger UI) ---
// Bật bằng Swagger:Enabled (biến môi trường Swagger__Enabled=true); mặc định chỉ bật khi Development.
// Trang này liệt kê toàn bộ endpoint cho bất kỳ ai mở link, nên để tắt khi không demo/chấm bài
// (share-server.ps1 tự bật, chạy với -NoSwagger để tắt).
bool swaggerEnabled = builder.Configuration.GetValue("Swagger:Enabled", builder.Environment.IsDevelopment());
if (swaggerEnabled)
    builder.Services.AddLumiSwagger();

// Validate at startup: a wrong host or a weak secret stops the server instead of leaving the origin open.
var originGuard = OriginGuard.Create(builder.Configuration);

var app = builder.Build();

// First in the pipeline: direct calls to the named tunnel host never reach any other middleware.
if (originGuard != null) app.Use(originGuard.Protect);

// The public demo tunnel exposes only player APIs and the payment callbacks.
var demoInstance = app.Configuration["Demo:Instance"];
if (!string.IsNullOrEmpty(demoInstance))
{
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path;
        bool playerApi = path.StartsWithSegments("/api/v1") && !path.StartsWithSegments("/api/v1/admin");
        if (!playerApi && path.Value is not ("/health" or "/topup/pay" or "/payments/vnpay/return" or "/payments/vnpay/ipn"))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        context.Response.Headers.CacheControl = "private, no-store";
        await next();
    });
}

if (portal?.AdminOnly==true) app.Use(portal.Separate);
app.Use(AdminAudit.Observe);
if (portal is { AdminOnly:false }) app.Use(portal.Separate);
if (portal?.AdminOnly!=true) app.UseForwardedHeaders();
// Behind Vercel and the named tunnel, the loopback hop is cloudflared and the last forwarded address is Vercel.
// Requests proven by the origin secret take the visitor address Vercel recorded, so limits are per player.
if (originGuard != null && portal?.AdminOnly!=true) app.Use(OriginGuard.ApplyVisitor);
app.UseExceptionHandler();
// Lỗi không có body: /api trả problem+json như trước, đường dẫn web không tồn tại trả wwwroot/404.html
if (portal?.AdminOnly!=true) app.UseSiteStatusCodePages(app.Environment.WebRootFileProvider);
app.UseSerilogRequestLogging();

// Swagger UI có middleware file tĩnh riêng (nhúng trong gói), đặt trước UseStaticFiles
// nên không nhận header CSP chặt của trang /admin, /topup bên dưới
if (swaggerEnabled && portal?.Remote!=true)
    app.UseLumiSwagger();

// --- Trang tĩnh trong wwwroot: website ở "/" (trang con là thư mục có index.html),
// quản trị /admin và nạp Gem /topup ---
// Chỉ là vỏ HTML/JS: không có dữ liệu, mọi số liệu lấy qua API bằng token đăng nhập.
// Header CSP chặt, chặn nhúng trang; HTML luôn tải bản mới, /assets/...?v= giữ 7 ngày (xem SitePages).
// "/dang-nhap" → "/dang-nhap/" (cả /admin, /topup như trước)
// Đọc trước game_config để CSP có nguồn kho video (site.media.baseUrl)
if (portal?.AdminOnly!=true)
{
app.UseSiteConfigWarmup();
app.UseDirectorySlashRedirect(app.Environment.WebRootFileProvider);
app.UseDefaultFiles();
app.UseStaticFiles(SitePages.StaticFileOptions());
}

if (sessions.Enabled) app.Use(BrowserSession.Protect);
app.UseAuthentication();
app.UseAuthorization();
// Token admin (kind = admin) không dùng được cho API gameplay
app.UseAdminTokenGate();
app.UseRateLimiter();
if (sessions.Enabled)
{
    app.Use(SessionAccess.Gate);
    if (portal?.AdminOnly!=true) app.MapSessionEndpoints();
}

if (portal?.AdminOnly!=true)
{
app.MapGet("/health", IResult () => string.IsNullOrEmpty(demoInstance)
    ? Results.Ok(new { status = "ok" })
    : Results.Ok(new { status = "ok", instance = demoInstance }));
app.MapAuthEndpoints();
app.MapConfigEndpoints();
if (realtime)
{
    app.MapHub<PlayerUpdates>("/api/v1/inbox/live", options =>
    {
        options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
        options.LongPolling.PollTimeout = TimeSpan.FromSeconds(12);
        options.CloseOnAuthenticationExpiration = true;
    }).RequireAuthorization();
}
app.MapSaveEndpoints();
app.MapWorldEndpoints();
app.MapRiverEndpoints();
app.MapSettlementEndpoints();
app.MapTradeEndpoints();
app.MapPaymentEndpoints();
app.MapVnPayEndpoints();
app.MapGemRewardEndpoints();
app.MapGemSpendEndpoints();
app.MapInboxEndpoints(app.Environment);
app.MapMarketEndpoints();
app.MapObstacleEndpoints();
app.MapLeaderboardEndpoints();
app.MapLeaderboardsEndpoints();
app.MapSiteEndpoints();
app.MapAdsEndpoints();
}
if (portal != null) AdminTransfer.Map(app,portal);
if (portal?.PlayerOnly!=true)
{
    app.MapAdminAuthEndpoints();
    app.MapAdminEndpoints();
    app.MapAdminPlayerEndpoints();
    app.MapAdminDailyStatsEndpoints();
    app.MapAdminLeaderboardEndpoints();
}

// Bảng do D:\LumiDB\scripts\migrate.ps1 tạo; thiếu migration thì dừng trước khi nhận request
await SchemaCheck.EnsureAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), app.Logger, sessionsEnabled: sessions.Enabled);

if (portal != null)
{
    await using var check = app.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
        "select 1 from schema_migrations where version='025_admin_portal'");
    if (await check.ExecuteScalarAsync() is null) throw new InvalidOperationException("Admin portal requires migration 025.");
}
app.Run();

// Cho phép project test dựng server trong bộ nhớ (WebApplicationFactory<Program>)
public partial class Program;

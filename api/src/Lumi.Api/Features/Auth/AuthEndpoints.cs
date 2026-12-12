using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Lumi.Api.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Lumi.Api.Features.Auth;

public static partial class AuthEndpoints
{
    // Cùng luật với AuthScreen.cs phía client
    [GeneratedRegex("^[A-Za-z0-9_]{3,20}$")]
    private static partial Regex UsernamePattern();

    private const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 128;
    private const int MinBirthYear = 1900;
    // Dưới 18 tuổi (tính theo năm, chưa biết ngày sinh): Nghị định 147/2024/NĐ-CP về giờ chơi, nạp tiền cần phụ huynh
    private const int AdultAge = 18;

    /// <summary>Năm hiện tại theo giờ Việt Nam (UTC+7), dùng cho kiểm tra năm sinh và isMinor.</summary>
    private static int CurrentYear() => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year;

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth");
        if (app.ServiceProvider.GetRequiredService<SessionPolicy>().Enabled)
        {
            group.MapPost("/web/login", Login).WithMetadata(new BrowserSession()).RequireRateLimiting("auth");
            group.MapPost("/web/register", Register).WithMetadata(new BrowserSession()).RequireRateLimiting("auth");
            group.MapPost("/game/login", Login).WithMetadata(new LoginChannel("game")).RequireRateLimiting("auth");
            group.MapPost("/launcher/login", Login).WithMetadata(new LoginChannel("launcher")).RequireRateLimiting("auth");
        }

        group.MapPost("/register", Register).RequireRateLimiting("auth");
        group.MapPost("/login", Login).RequireRateLimiting("auth");
        group.MapPost("/launcher/ticket", IssueTicket).RequireAuthorization().RequireRateLimiting("launcher");
        group.MapPost("/launcher/exchange", ExchangeTicket).RequireRateLimiting("launcher");
        // /me dùng được với cả token admin: trang /admin đọc role ở đây sau khi đăng nhập
        group.MapGet("/me", Me).RequireAuthorization().AllowAdminToken();
        group.MapPost("/logout", Logout).RequireAuthorization();
    }

    private static async Task<IResult> Register(
        RegisterRequest body, SessionPolicy policy, HttpContext http,
        NpgsqlDataSource db,
        TokenService tokens,
        IPasswordHasher<PlayerAccount> hasher,
        CancellationToken ct)
    {
        string username = body.Username?.Trim() ?? "";
        string password = body.Password ?? "";

        if (!UsernamePattern().IsMatch(username))
            return ApiProblem.Create(400, ErrorCodes.UsernameInvalid,
                "Usernames must be 3-20 characters, using only letters, numbers and underscores.");

        if (password.Length < MinPasswordLength || password.Length > MaxPasswordLength)
            return ApiProblem.Create(400, ErrorCodes.PasswordTooShort, "Passwords must be at least 8 characters.");

        if (password != body.ConfirmPassword)
            return ApiProblem.Create(400, ErrorCodes.PasswordMismatch, "The passwords don't match.");

        // Năm sinh chỉ lưu lại (không chặn đăng ký theo tuổi): /auth/me báo isMinor để web nhắc cần phụ huynh đồng ý khi nạp
        int currentYear = CurrentYear();
        if (body.BirthYear is not int birthYear || birthYear < MinBirthYear || birthYear > currentYear)
            return ApiProblem.Create(400, ErrorCodes.BirthYearInvalid, $"Enter your birth year (from {MinBirthYear} to {currentYear}).");

        if (body.AcceptTerms != true)
            return ApiProblem.Create(400, ErrorCodes.TermsNotAccepted,
                "You need to accept the Terms of Use and the Privacy Policy to create an account.");

        var playerId = Guid.NewGuid();
        string hash = hasher.HashPassword(new PlayerAccount(), password);

        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        // on conflict do nothing: hai người đăng ký cùng tên một lúc thì một người nhận USERNAME_TAKEN
        await using (var insert = new NpgsqlCommand(
            """
            insert into players (id, username, username_normalized, display_name, password_hash, birth_year, terms_accepted_at)
            values (@id, @u, @n, @u, @h, @y, now())
            on conflict (username_normalized) do nothing
            """, conn, tx))
        {
            insert.Parameters.AddWithValue("id", playerId);
            insert.Parameters.AddWithValue("u", username);
            insert.Parameters.AddWithValue("n", username.ToLowerInvariant());
            insert.Parameters.AddWithValue("h", hash);
            insert.Parameters.AddWithValue("y", (short)birthYear);

            if (await insert.ExecuteNonQueryAsync(ct) == 0)
                return ApiProblem.Create(409, ErrorCodes.UsernameTaken, "That username is already taken.");
        }

        await ActionLog.WriteAsync(conn, playerId, "register", tx: tx, ct: ct);
        await tx.CommitAsync(ct);

        if (policy.Enabled)
            return await SessionEndpoints.Issue(conn,tokens,playerId,"web",0,null,body.DeviceLabel,ct, BrowserSession.IsLogin(http) ? http : null);
        // Tài khoản mới: token_version mặc định 0
        return Results.Ok(CreateResponse(tokens, playerId, username, username, "player", TokenKinds.Player, 0));
    }

    private static async Task<IResult> Login(
        LoginRequest body, SessionPolicy policy, HttpContext http,
        NpgsqlDataSource db,
        TokenService tokens,
        IPasswordHasher<PlayerAccount> hasher,
        CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var (account, refused) = await CheckPasswordAsync(conn, body.Username, body.Password, hasher, ct);
        if (account == null) return refused!;

        await ActionLog.WriteAsync(conn, account.Id, "login", ct: ct);

        if (policy.Enabled)
            return await SessionEndpoints.Issue(conn,tokens,account.Id,
                http.GetEndpoint()!.Metadata.GetMetadata<LoginChannel>()?.Name ?? "web",account.TokenVersion,null,body.DeviceLabel,ct, BrowserSession.IsLogin(http) ? http : null);

        // Admin đăng nhập trong game cũng nhận token player: quyền admin chỉ có qua /api/v1/admin/login
        return Results.Ok(CreateResponse(tokens, account.Id, account.Username, account.DisplayName, account.Role,
            TokenKinds.Player, account.TokenVersion));
    }

    /// <summary>
    /// Đăng xuất phía server: tăng token_version nên MỌI token game của tài khoản (mọi máy, cả trang /topup)
    /// hết tác dụng ngay ở request kế tiếp (401 TOKEN_REVOKED). Không đụng token admin.
    /// </summary>
    private static async Task<IResult> Logout(ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        if (user.Channel()!=null) return await SessionEndpoints.End(conn,user,null,null,"legacy",ct);
        await using (var cmd = new NpgsqlCommand("update players set token_version = token_version + 1 where id = @p", conn))
        {
            cmd.Parameters.AddWithValue("p", user.PlayerId());
            await cmd.ExecuteNonQueryAsync(ct);
        }
        await ActionLog.WriteAsync(conn, user.PlayerId(), "logout", ct: ct);
        return Results.NoContent();
    }

    internal sealed record Account(Guid Id, string Username, string DisplayName, string Role, int TokenVersion, int AdminTokenVersion);

    /// <summary>
    /// Kiểm tra tên + mật khẩu (dùng chung cho /auth/login và /admin/login). Đúng thì ghi last_login_at
    /// (và băm lại mật khẩu nếu thuật toán cũ) rồi trả Account; sai thì trả lỗi để gửi thẳng cho client.
    /// </summary>
    internal static async Task<(Account? Account, IResult? Refused)> CheckPasswordAsync(
        NpgsqlConnection conn, string? rawUsername, string? rawPassword, IPasswordHasher<PlayerAccount> hasher, CancellationToken ct)
    {
        string username = rawUsername?.Trim() ?? "";
        string password = rawPassword ?? "";

        Account account;
        string hash;
        bool suspended;

        await using (var find = new NpgsqlCommand(
            "select id, username, display_name, password_hash, role, player_locked(is_suspended,suspended_until), token_version, admin_token_version " +
            "from players where username_normalized = @n",
            conn))
        {
            find.Parameters.AddWithValue("n", username.ToLowerInvariant());
            await using var reader = await find.ExecuteReaderAsync(ct);

            if (!await reader.ReadAsync(ct))
                return (null, InvalidCredentials());

            account = new Account(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(4),
                reader.GetInt32(6), reader.GetInt32(7));
            hash = reader.GetString(3);
            suspended = reader.GetBoolean(5);
        }

        var check = hasher.VerifyHashedPassword(new PlayerAccount(), hash, password);
        if (check == PasswordVerificationResult.Failed)
            return (null, InvalidCredentials());

        // Báo bị khóa chỉ sau khi đúng mật khẩu, để người lạ không dò được tài khoản nào bị khóa
        if (suspended)
            return (null, ApiProblem.Create(403, ErrorCodes.AccountSuspended, "This account can't be used right now."));

        await using (var update = new NpgsqlCommand(
            "update players set last_login_at = now(), password_hash = coalesce(@h, password_hash) where id = @id", conn))
        {
            // Hash cũ (thuật toán yếu hơn) thì băm lại bằng thuật toán hiện tại
            string? rehash = check == PasswordVerificationResult.SuccessRehashNeeded
                ? hasher.HashPassword(new PlayerAccount(), password)
                : null;

            update.Parameters.AddWithValue("h", (object?)rehash ?? DBNull.Value);
            update.Parameters.AddWithValue("id", account.Id);
            await update.ExecuteNonQueryAsync(ct);
        }

        return (account, null);
    }

    internal static async Task<IResult> Me(HttpContext http, ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "select username, display_name, role, created_at, birth_year from players where id = @id", conn);
        cmd.Parameters.AddWithValue("id", user.PlayerId());

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return ApiProblem.Create(401, ErrorCodes.Unauthorized, "This account no longer exists.");

        int? birthYear = reader.IsDBNull(4) ? null : reader.GetInt16(4);

        return Results.Ok(new MeResponse(
            user.PlayerId().ToString(),
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetFieldValue<DateTimeOffset>(3).ToString("o", CultureInfo.InvariantCulture),
            birthYear,
            birthYear == null ? null : CurrentYear() - birthYear < AdultAge,
            user.Channel()=="web" && reader.GetString(2)=="admin" && http.Items.ContainsKey(typeof(BrowserSession))
                ? http.RequestServices.GetService<Lumi.Api.Features.Admin.AdminPortal>()?.Callback : null));
    }

    private static IResult InvalidCredentials() =>
        ApiProblem.Create(401, ErrorCodes.InvalidCredentials, "Incorrect username or password.");

    internal static AuthResponse CreateResponse(
        TokenService tokens, Guid playerId, string username, string displayName, string role, string kind, int version, SessionStamp? stamp=null)
    {
        var (token, expiresAt) = tokens.Issue(playerId, username, role, kind, version, stamp);
        return new AuthResponse(
            playerId.ToString(),
            username,
            displayName,
            token,
            expiresAt.ToString("o", CultureInfo.InvariantCulture));
    }
}

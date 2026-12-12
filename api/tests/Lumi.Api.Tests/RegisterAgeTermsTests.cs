using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Lumi.Api.Tests;

/// <summary>Đăng ký có năm sinh và đồng ý điều khoản (migration 021); /auth/me trả birthYear, isMinor.</summary>
[Collection("api")]
public sealed class RegisterAgeTermsTests(LumiApiFactory factory)
{
    private static int ThisYear => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Year;

    private Task<HttpResponseMessage> RegisterAsync(object body) =>
        factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register", body);

    [Fact]
    public async Task Register_without_accepting_terms_is_refused()
    {
        foreach (bool? accept in new bool?[] { null, false })
        {
            var response = await RegisterAsync(new
            {
                username = ApiHelpers.NewName(), password = "password123", confirmPassword = "password123",
                birthYear = 2000, acceptTerms = accept
            });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("TERMS_NOT_ACCEPTED", await response.CodeAsync());
        }
    }

    [Fact]
    public async Task Bad_or_missing_birth_year_is_refused()
    {
        foreach (int? year in new int?[] { null, 1899, ThisYear + 1, 0 })
        {
            var response = await RegisterAsync(new
            {
                username = ApiHelpers.NewName(), password = "password123", confirmPassword = "password123",
                birthYear = year, acceptTerms = true
            });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("BIRTH_YEAR_INVALID", await response.CodeAsync());
        }

        // Năm sinh là chữ: body hỏng
        var text = await factory.CreateClient().PostAsync("/api/v1/auth/register", new StringContent(
            """{"username":"abc_def","password":"password123","confirmPassword":"password123","birthYear":"x","acceptTerms":true}""",
            System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
    }

    [Fact]
    public async Task Register_saves_birth_year_and_terms_and_me_reports_minor()
    {
        int minorYear = ThisYear - 15;
        var response = await RegisterAsync(new
        {
            username = ApiHelpers.NewName(), password = "password123", confirmPassword = "password123",
            birthYear = minorYear, acceptTerms = true
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var minor = (await response.Content.ReadFromJsonAsync<ApiHelpers.Auth>())!;

        var me = await (await factory.As(minor).GetAsync("/api/v1/auth/me")).JsonAsync();
        Assert.Equal(minorYear, me.GetProperty("birthYear").GetInt32());
        Assert.True(me.GetProperty("isMinor").GetBoolean());

        await using (var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "select terms_accepted_at is not null from players where id = @p"))
        {
            cmd.Parameters.AddWithValue("p", Guid.Parse(minor.PlayerId));
            Assert.True((bool)(await cmd.ExecuteScalarAsync())!);
        }

        // RegisterAsync dùng năm 2000: người lớn
        var adult = await factory.CreateClient().RegisterAsync();
        var adultMe = await (await factory.As(adult).GetAsync("/api/v1/auth/me")).JsonAsync();
        Assert.False(adultMe.GetProperty("isMinor").GetBoolean());
    }

    [Fact]
    public async Task Old_accounts_without_birth_year_get_nulls()
    {
        var player = await factory.CreateClient().RegisterAsync();
        await using (var cmd = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(
            "update players set birth_year = null, terms_accepted_at = null where id = @p"))
        {
            cmd.Parameters.AddWithValue("p", Guid.Parse(player.PlayerId));
            await cmd.ExecuteNonQueryAsync();
        }

        var me = await (await factory.As(player).GetAsync("/api/v1/auth/me")).JsonAsync();
        Assert.Equal(JsonValueKind.Null, me.GetProperty("birthYear").ValueKind);
        Assert.Equal(JsonValueKind.Null, me.GetProperty("isMinor").ValueKind);
    }
}

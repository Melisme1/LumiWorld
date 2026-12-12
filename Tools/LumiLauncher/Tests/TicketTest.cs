using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Lumi.Distribution;

internal static class TicketTest
{
    record Session(string PlayerId,string AccessToken);
    record Grant(string Ticket);
    static void Expect(bool success,string detail)
    {
        if(!success)throw new Exception("FAIL "+detail);
        Console.WriteLine("PASS "+detail);
    }

    // Test instance only. Create a fresh account so logout cannot revoke another user's sessions.
    internal static async Task Run()
    {
        using var api=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false})
            {BaseAddress=new Uri("http://127.0.0.1:18083/api/v1/auth/")};
        var username="Qa"+Guid.NewGuid().ToString("N")[..14];
        var password=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        using var registration=await api.PostAsJsonAsync("register",
            new {username,password,confirmPassword=password,acceptTerms=true,birthYear=2000});
        registration.EnsureSuccessStatusCode();
        var account=new LauncherAccount(api,"http://127.0.0.1:18083");
        await account.Login(username,password,default);
        using var login=await api.PostAsJsonAsync("login",new {username,password});
        var session=await login.Content.ReadFromJsonAsync<Session>();
        using var anonymous=await api.PostAsync("launcher/ticket",null);
        Expect(anonymous.StatusCode==HttpStatusCode.Unauthorized,"anonymous issuance refused");
        Task<HttpResponseMessage> Exchange(string ticket)=>api.PostAsJsonAsync("launcher/exchange",new{ticket});
        var expired=await account.Ticket(default);
        var deadline=Task.Delay(62000);
        var key=await account.Ticket(default);
        var attempts=await Task.WhenAll(Exchange(key),Exchange(key));
        Expect(attempts.Count(x=>x.StatusCode==HttpStatusCode.OK)==1 &&
            attempts.Count(x=>x.StatusCode==HttpStatusCode.Unauthorized)==1,"concurrent exchange exactly once");
        var game=await attempts.Single(x=>x.IsSuccessStatusCode).Content.ReadFromJsonAsync<Session>();
        Expect(game!.PlayerId==session!.PlayerId && session.AccessToken!=game.AccessToken,"same identity, separate session");
        foreach(var r in attempts)r.Dispose();
        using var invalid=await Exchange(new string('X',64));
        Expect(invalid.StatusCode==HttpStatusCode.Unauthorized,"invalid ticket refused");
        await deadline;
        using var late=await Exchange(expired);
        Expect(late.StatusCode==HttpStatusCode.Unauthorized,"expired after 62 seconds");
        var pending=await account.Ticket(default);
        using var logout=new HttpRequestMessage(HttpMethod.Post,"logout");
        logout.Headers.Authorization=new("Bearer",session.AccessToken);
        using var loggedOut=await api.SendAsync(logout);
        loggedOut.EnsureSuccessStatusCode();
        using var revoked=await Exchange(pending);
        Expect(revoked.StatusCode==HttpStatusCode.Unauthorized,"ticket refused after server logout");
        try {await account.Ticket(default);throw new Exception("revoked session accepted");}
        catch(InvalidOperationException){Expect(account.Username==null,"launcher forgets revoked session");}
    }
}

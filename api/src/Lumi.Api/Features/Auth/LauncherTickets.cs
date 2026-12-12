using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Auth;

// Single API instance. Restart invalidates pending tickets. Never persist bearer values.
internal sealed class LauncherTickets(TimeProvider clock)
{
    internal sealed record Grant(Guid Player,int Version,DateTimeOffset Expires);
    readonly Dictionary<string,Grant> pending=new();
    static string Key(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(value)));

    public string? Issue(Guid player,int version)
    {
        lock(pending)
        {
            var now=clock.GetUtcNow();
            foreach(var pair in pending.Where(p=>p.Value.Expires<=now).ToArray())pending.Remove(pair.Key);
            if(pending.Count>=4096)return null;
            var ticket=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            pending.Add(Key(ticket),new(player,version,now.AddSeconds(60)));
            return ticket;
        }
    }

    public Grant? Take(string? ticket)
    {
        if(ticket?.Length!=64)return null;
        lock(pending)
            return pending.Remove(Key(ticket),out var grant) && grant.Expires>clock.GetUtcNow()?grant:null;
    }
}

public static partial class AuthEndpoints
{
    public sealed record ExchangeRequest(string? Ticket);
    static async Task<IResult> IssueTicket(ClaimsPrincipal user,LauncherTickets tickets,HttpResponse response, NpgsqlDataSource db, CancellationToken ct)
    {
        response.Headers.CacheControl="no-store";
        if(user.FindFirstValue(TokenKinds.ClaimKind)!=TokenKinds.Player ||
            !int.TryParse(user.FindFirstValue(TokenKinds.ClaimVersion),out var version))return Results.Unauthorized();
        if (user.Channel()!=null) return await SessionEndpoints.Ticket(db,user,ct);
        string? ticket=tickets.Issue(user.PlayerId(),version);
        return ticket==null ? Results.StatusCode(503) : Results.Ok(new {ticket,expiresIn=60});
    }

    static async Task<IResult> ExchangeTicket(ExchangeRequest body,LauncherTickets tickets,NpgsqlDataSource db,
        TokenService tokens,HttpResponse response,SessionPolicy policy,CancellationToken ct)
    {
        response.Headers.CacheControl="no-store";
        if (policy.Enabled) return await SessionEndpoints.Exchange(db,tokens,body.Ticket,ct);
        var grant=tickets.Take(body.Ticket);
        static IResult Invalid()=>ApiProblem.Create(401,"LAUNCH_TICKET_INVALID","Please sign in again.");
        if(grant==null)return Invalid();
        await using var cmd=db.CreateCommand(
            "select username,display_name,role from players where id=@id and not player_locked(is_suspended,suspended_until) and token_version=@v");
        cmd.Parameters.AddWithValue("id",grant.Player);
        cmd.Parameters.AddWithValue("v",grant.Version);
        await using var row=await cmd.ExecuteReaderAsync(ct);
        if(!await row.ReadAsync(ct))return Invalid();
        return Results.Ok(CreateResponse(tokens,grant.Player,row.GetString(0),row.GetString(1),row.GetString(2),
            TokenKinds.Player,grant.Version));
    }
}

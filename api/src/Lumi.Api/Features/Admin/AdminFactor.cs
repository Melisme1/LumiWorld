using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

internal static class AdminFactor
{
    private static string Code(byte[] secret, long step)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(bytes, step);
        var mac = HMACSHA1.HashData(secret, bytes);
        var number = BinaryPrimitives.ReadUInt32BigEndian(mac.AsSpan(mac[^1] & 15)) & 0x7fffffff;
        return (number % 1000000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    // Enrollment is offline. A database dump alone cannot reproduce authenticator keys.
    internal static async Task<bool> Verify(HttpContext http,AdminPortal portal,NpgsqlTransaction tx,Guid id,string proof,CancellationToken ct)
    {
        if (proof.Length is not (6 or 32)) return false;
        await using var select = new NpgsqlCommand("select salt from admin_factors where player_id=@id for update",tx.Connection,tx);
        select.Parameters.AddWithValue("id",id);
        if (await select.ExecuteScalarAsync(ct) is not byte[] salt) return false;
        bool recovery = proof.Length == 32;
        await using var use = new NpgsqlCommand(recovery
            ? "update admin_recovery set used_at=clock_timestamp() where player_id=@id and digest=@digest and used_at is null"
            : "update admin_factors set last_step=@step where player_id=@id and last_step<@step",tx.Connection,tx);
        use.Parameters.AddWithValue("id",id);
        if (recovery) use.Parameters.AddWithValue("digest",SHA256.HashData(Encoding.UTF8.GetBytes(proof)));
        else
        {
            var secret = HMACSHA256.HashData(portal.Key,salt)[..20];
            long step = DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30;
            long matched = -1;
            for (long candidate=step-1;candidate<=step+1;candidate++)
                if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(secret,candidate)),Encoding.UTF8.GetBytes(proof)))
                    matched=candidate;
            CryptographicOperations.ZeroMemory(secret);
            if (matched<0) return false;
            use.Parameters.AddWithValue("step",matched);
        }
        if (await use.ExecuteNonQueryAsync(ct)!=1) return false;
        await ActionLog.WriteAsync(tx.Connection!,id,recovery?"admin.recovery.used":"admin.mfa.ok",AdminAudit.Context(http),tx:tx,ct:ct);
        return true;
    }
}

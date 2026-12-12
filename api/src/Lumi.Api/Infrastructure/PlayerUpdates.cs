using Microsoft.AspNetCore.SignalR;
using Npgsql;

namespace Lumi.Api.Infrastructure;

// Only invalidate views. Amounts, offers and island data must be read through the authenticated APIs.
public sealed class PlayerUpdates : Hub { }

internal sealed class PlayerUpdateIds : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User?.PlayerId().ToString();
}

// PostgreSQL delivers NOTIFY only after commit, including writes from the expiry jobs.
// On connection loss clients still reconcile through the regular REST reads.
internal sealed class UpdateRelay(NpgsqlDataSource db, IHubContext<PlayerUpdates> hub,
    ILogger<UpdateRelay> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var conn = await db.OpenConnectionAsync(stop);
                var signals = new HashSet<string>();
                conn.Notification += (_, e) => signals.Add(e.Payload);
                await using var listen = new NpgsqlCommand("listen lumi_updates", conn);
                await listen.ExecuteNonQueryAsync(stop);
                await hub.Clients.All.SendAsync("Refresh", stop);
                while (!stop.IsCancellationRequested)
                {
                    await conn.WaitAsync(stop);
                    foreach (var signal in signals)
                    {
                        if (signal == "market") await hub.Clients.All.SendAsync("Market", stop);
                        else if (signal.StartsWith("world:") && Guid.TryParse(signal[6..], out var owner))
                            await hub.Clients.All.SendAsync("Island", owner.ToString(), stop);
                        else if (Guid.TryParse(signal, out var player))
                            await hub.Clients.User(player.ToString()).SendAsync("Inbox", stop);
                    }
                    signals.Clear();
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception e)
            {
                log.LogWarning("Player updates paused ({Type}), reconnecting", e.GetType().Name);
                await Task.Delay(2000, stop);
            }
        }
    }

    internal static async Task Notify(NpgsqlTransaction tx, string signal, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand("select pg_notify('lumi_updates', @signal)", tx.Connection, tx);
        cmd.Parameters.AddWithValue("signal", signal);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}

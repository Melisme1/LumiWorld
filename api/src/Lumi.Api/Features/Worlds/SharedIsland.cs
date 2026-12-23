using System.Text.Json;
using Lumi.Api.Infrastructure;
using Npgsql;
using NpgsqlTypes;

namespace Lumi.Api.Features.Worlds;

// Never copy a whole private save into the public gallery. Keep these fields in step
// with Unity's WorldSnapshot, TileRecord and SnapshotPlacement.From.
internal static class SharedIsland
{
    private static readonly HashSet<string> Tile = new(
        "q r hasElevationLevel elevationLevel model objectName terrainTypeIndex terrainDataVersion hasLushEnvironment rotationStep isOccupied originalModel originalTerrainTypeIndex originalElevationLevel originalHasLushEnvironment hasOriginalTileState".Split());
    private static readonly HashSet<string> Placement = new(
        "q r cardID clusterId displayedScore qualityRank animalName animalStar animalTrait riverFlowStep riverIsOrigin placementId buildingLevel".Split());
    // Merged biomes (Wet island triangles...): visitors match members by placementId. Production slots stay private.
    private static readonly HashSet<string> Habitat = new(
        "confirmedFormation habitatId islandId natureCardId affinity island".Split());
    private const int MaxHabitats = 256, MaxHabitatMembers = 64, MaxIdLength = 64;

    private static JsonElement Field(JsonElement o, string key) =>
        o.ValueKind == JsonValueKind.Object && o.TryGetProperty(key, out var value) ? value : default;
    private static int Int(JsonElement o, string key, int fallback = 0) =>
        Field(o,key) is { ValueKind: JsonValueKind.Number } v && v.TryGetInt32(out int i) ? i : fallback;
    private static IEnumerable<JsonElement> ArrayOf(JsonElement o, string key) =>
        Field(o,key) is { ValueKind: JsonValueKind.Array } a ? a.EnumerateArray() : [];
    private static Dictionary<string,JsonElement> Pick(JsonElement item, HashSet<string> fields)
    {
        var result = new Dictionary<string,JsonElement>();
        if (item.ValueKind == JsonValueKind.Object)
            foreach (var pair in item.EnumerateObject())
                if (fields.Contains(pair.Name) && pair.Value.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object))
                    result[pair.Name] = pair.Value;
        return result;
    }

    private static Dictionary<string,object> PickHabitat(JsonElement item)
    {
        var result = Pick(item, Habitat).ToDictionary(p => p.Key, p => (object)p.Value);
        result["memberIds"] = ArrayOf(item,"memberIds").Where(v => v.ValueKind == JsonValueKind.String)
            .Select(v => v.GetString()!).Where(s => s.Length is > 0 and <= MaxIdLength)
            .Take(MaxHabitatMembers).ToArray();
        return result;
    }

    internal static async Task<string> Refresh(NpgsqlTransaction tx, Guid player, JsonElement body,
        JsonElement world, int maxTiles, CancellationToken ct)
    {
        // GuardAsync serializes this with Share/Remove. UPDATE only, even on a stale client's retry.
        await using var lookup = new NpgsqlCommand(
            "select score, data->>'highestIslandId' from world_snapshots where player_id=@p for update", tx.Connection, tx);
        lookup.Parameters.AddWithValue("p", player);
        await using var current = await lookup.ExecuteReaderAsync(ct);
        if (!await current.ReadAsync(ct)) return "private";
        int score = Math.Max(0, Int(body, "islandScore", current.GetInt32(0)));
        string region = current.IsDBNull(1) ? "starter" : WorldEndpoints.NormalizeRegion(current.GetString(1)) ?? "starter";
        await current.CloseAsync();
        if (Field(body,"islandRegion") is { ValueKind: JsonValueKind.String } zone &&
            WorldEndpoints.NormalizeRegion(zone.GetString()) is { } name) region = name;

        var burned = new List<object>();
        var frozenRuins = new List<object>();
        var disasterTiles = new List<object>();
        foreach (var tile in ArrayOf(Field(world,"disasters"),"tiles"))
        {
            int q = Int(tile,"q"), r = Int(tile,"r");
            if (Field(tile,"isBurned").ValueKind == JsonValueKind.True) burned.Add(new {q,r});
            if (Field(tile,"isFrozenRuins").ValueKind == JsonValueKind.True) frozenRuins.Add(new {q,r});
            bool hasObstacle = Field(tile,"hasObstacle").ValueKind == JsonValueKind.True;
            float aridity = Field(tile,"aridity") is { ValueKind: JsonValueKind.Number } a &&
                a.TryGetSingle(out var f) && float.IsFinite(f) ? f : 0;
            var kinds = ArrayOf(tile,"marks").Select(m => Field(m,"kind"))
                .Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString())
                .Where(k => !string.IsNullOrEmpty(k)).Distinct().ToArray();
            if (hasObstacle || aridity > 0 || kinds.Length > 0)
                disasterTiles.Add(new {q,r,hasObstacle,aridity,kinds});
        }
        var snapshot = JsonSerializer.SerializeToElement(new
        {
            version = WorldEndpoints.SupportedVersion, score, highestIslandId = region,
            tiles = ArrayOf(world,"tiles").Select(t => Pick(t,Tile)),
            placements = ArrayOf(world,"placements").Select(p => Pick(p,Placement)),
            habitats = ArrayOf(world,"habitats").Where(h => h.ValueKind == JsonValueKind.Object).Take(MaxHabitats).Select(PickHabitat),
            burned, frozenRuins, disasterTiles
        });
        if (WorldEndpoints.ValidateSnapshot(snapshot,maxTiles) != null) return "invalid";
        await using var update = new NpgsqlCommand("""
            update world_snapshots set data=@data, score=@score, updated_at=now()
            where player_id=@p and data is distinct from @data
            """,tx.Connection,tx);
        update.Parameters.AddWithValue("p",player);
        update.Parameters.AddWithValue("score",score);
        update.Parameters.AddWithValue("data",NpgsqlDbType.Jsonb,snapshot.GetRawText());
        if (await update.ExecuteNonQueryAsync(ct)==0) return "unchanged";
        await UpdateRelay.Notify(tx,"world:" + player,ct);
        return "updated";
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace SoloPenalty;

/// <summary>Seen player levels and the highest level recorded on this server. Survives logoff and restart.</summary>
public sealed class CatchUpRecord
{
    public const string FileName = "catch-up-levels.json";

    /// <summary>Highest recorded level starts here until a higher player is seen.</summary>
    public const int StartingHighestLevel = 6;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public int HighestLevel { get; set; } = StartingHighestLevel;
    public List<CatchUpPlayerRecord> Players { get; set; } = [];

    public static string PathFor(string dataDirectory) => Path.Combine(dataDirectory, FileName);

    public static CatchUpRecord Load(string dataDirectory)
    {
        var path = PathFor(dataDirectory);
        if (!File.Exists(path))
        {
            var fresh = new CatchUpRecord();
            fresh.RecomputeHighest();
            return fresh;
        }
        try
        {
            var json = File.ReadAllText(path);
            var record = JsonSerializer.Deserialize<CatchUpRecord>(json, Json) ?? new CatchUpRecord();
            record.Players ??= [];
            record.RecomputeHighest();
            return record;
        }
        catch (Exception)
        {
            var fresh = new CatchUpRecord();
            fresh.RecomputeHighest();
            return fresh;
        }
    }

    public void Save(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        RecomputeHighest();
        var path = PathFor(dataDirectory);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, overwrite: true);
    }

    public CatchUpPlayerRecord? Find(CatchUpIdentity id)
    {
        if (id.CharacterId != Guid.Empty)
        {
            var byCharacter = Players.Find(p => p.CharacterGuid == id.CharacterId);
            if (byCharacter is not null) return byCharacter;
        }
        if (id.SteamId != 0)
        {
            var bySteam = Players.Find(p => p.SteamId == id.SteamId);
            if (bySteam is not null) return bySteam;
        }
        if (!string.IsNullOrEmpty(id.Name))
        {
            var unnamed = Players.Find(p => string.Equals(p.Name, id.Name, StringComparison.OrdinalIgnoreCase)
                && p.CharacterGuid == Guid.Empty && p.SteamId == 0);
            if (unnamed is not null) return unnamed;
            return Players.Find(p => string.Equals(p.Name, id.Name, StringComparison.OrdinalIgnoreCase));
        }
        return null;
    }

    /// <summary>Record a seen player's current level. Unknown players are not invented.</summary>
    public CatchUpPlayerRecord Observe(CatchUpIdentity id, int level)
    {
        var existing = Find(id);
        if (existing is null)
        {
            existing = new CatchUpPlayerRecord();
            Players.Add(existing);
        }
        existing.Apply(id, level);
        RecomputeHighest();
        return existing;
    }

    public int? SeenLevel(CatchUpIdentity id) => Find(id)?.Level;

    public void RecomputeHighest()
    {
        var highest = StartingHighestLevel;
        foreach (var player in Players)
        {
            if (player.Level > highest) highest = player.Level;
        }
        HighestLevel = highest;
    }
}

public sealed class CatchUpPlayerRecord
{
    public string CharacterId { get; set; } = "";
    public ulong SteamId { get; set; }
    public string Name { get; set; } = "";
    public int Level { get; set; }

    [JsonIgnore]
    public Guid CharacterGuid => Guid.TryParse(CharacterId, out var id) ? id : Guid.Empty;

    public void Apply(CatchUpIdentity id, int level)
    {
        if (id.CharacterId != Guid.Empty) CharacterId = id.CharacterId.ToString("D");
        if (id.SteamId != 0) SteamId = id.SteamId;
        if (!string.IsNullOrEmpty(id.Name)) Name = id.Name;
        Level = level;
    }
}

public readonly record struct CatchUpIdentity(Guid CharacterId, ulong SteamId, string Name)
{
    public string SessionKey
    {
        get
        {
            if (CharacterId != Guid.Empty) return "char:" + CharacterId.ToString("D");
            if (SteamId != 0) return "steam:" + SteamId;
            return "name:" + Name;
        }
    }
}

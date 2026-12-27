using System.Text.Json;
using System.Text.Json.Serialization;

namespace SoloPenalty;

public sealed class CrashJournal
{
    public const string FileName = "penalty-journal.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public bool Penalized { get; set; }
    public bool GroupScaled { get; set; }
    public int PlayerCount { get; set; }
    public Dictionary<string, double> Baseline { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, double> Applied { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static string PathFor(string dataDirectory) => Path.Combine(dataDirectory, FileName);

    public static CrashJournal? TryRead(string dataDirectory)
    {
        var path = PathFor(dataDirectory);
        if (!File.Exists(path)) return null;
        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<CrashJournal>(json, Json);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public void Write(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        var path = PathFor(dataDirectory);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, overwrite: true);
    }

    public static void Delete(string dataDirectory)
    {
        var path = PathFor(dataDirectory);
        if (File.Exists(path)) File.Delete(path);
        var tmp = path + ".tmp";
        if (File.Exists(tmp)) File.Delete(tmp);
    }
}

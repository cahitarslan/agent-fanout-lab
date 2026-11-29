using System.Text.Json;

namespace AgentFanout;

/// <summary>Append-only JSON Lines log of every run. An interrupted experiment resumes where it stopped.</summary>
public sealed class RunLog(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public IReadOnlyList<RunResult> ReadAll() =>
        File.Exists(path)
            ? File.ReadLines(path).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<RunResult>(l, Options)!).ToList()
            : [];

    public void Append(RunResult result)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.AppendAllText(path, JsonSerializer.Serialize(result, Options) + "\n");
    }
}

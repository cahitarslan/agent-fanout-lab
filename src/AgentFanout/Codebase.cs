using System.Text;
using System.Text.RegularExpressions;

namespace AgentFanout;

public sealed record SourceFile(string Name, IReadOnlyList<string> Lines);

/// <summary>A planted bug and every place where reporting it counts: the faulty line and, for cross-file bugs, the contract it breaks.</summary>
public sealed record PlantedBug(string Id, string Kind, string Title, IReadOnlyList<string> Keywords)
{
    public List<(string File, int Line)> Sites { get; } = [];

    /// <summary>Files a reviewer must see together to notice the bug.</summary>
    public IEnumerable<string> Files => Sites.Select(s => s.File).Distinct(StringComparer.Ordinal);

    public bool IsCrossFile => Kind == "cross";
}

/// <summary>
/// The code under review. Bugs are marked in the source with trailing "// #BUG:id" (the faulty line)
/// and "// #SEE:id" (the contract on the other side). Markers are stripped before any model sees the code,
/// and their line numbers become the answer key, so the key can never drift from the code.
/// </summary>
public sealed partial class Codebase
{
    public IReadOnlyList<SourceFile> Files { get; }
    public IReadOnlyList<PlantedBug> Bugs { get; }

    private Codebase(IReadOnlyList<SourceFile> files, IReadOnlyList<PlantedBug> bugs) => (Files, Bugs) = (files, bugs);

    public static Codebase Load(string directory, IReadOnlyList<PlantedBug> bugs)
    {
        var byId = bugs.ToDictionary(b => b.Id, StringComparer.Ordinal);
        var files = new List<SourceFile>();

        foreach (var path in Directory.GetFiles(directory, "*.cs").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(path);
            var lines = new List<string>();
            foreach (var (raw, index) in File.ReadAllLines(path).Select((l, i) => (l, i)))
            {
                var tags = MarkerRegex().Matches(raw);
                foreach (Match tag in tags)
                {
                    var id = tag.Groups["id"].Value;
                    if (!byId.TryGetValue(id, out var bug))
                        throw new InvalidDataException($"{name}:{index + 1} marks unknown bug {id}.");
                    bug.Sites.Add((name, index + 1));
                }
                lines.Add(tags.Count == 0 ? raw : MarkerCommentRegex().Replace(raw, "").TrimEnd());
            }
            files.Add(new SourceFile(name, lines));
        }

        foreach (var bug in bugs)
        {
            if (bug.Sites.Count == 0)
                throw new InvalidDataException($"Bug {bug.Id} has no marker in the code.");
            if (bug.IsCrossFile && bug.Files.Count() < 2)
                throw new InvalidDataException($"Cross-file bug {bug.Id} is marked in only one file.");
            if (!bug.IsCrossFile && bug.Files.Count() != 1)
                throw new InvalidDataException($"Local bug {bug.Id} must live in exactly one file.");
        }

        return new Codebase(files, bugs);
    }

    /// <summary>File with line numbers, the way reviewers see it, so they can cite exact lines.</summary>
    public static string Render(SourceFile file)
    {
        var sb = new StringBuilder();
        sb.Append("// File: ").AppendLine(file.Name);
        for (var i = 0; i < file.Lines.Count; i++)
            sb.Append((i + 1).ToString().PadLeft(3)).Append(" | ").AppendLine(file.Lines[i]);
        return sb.ToString();
    }

    /// <summary>
    /// The module's contracts without its bodies: doc comments, public declarations, constants,
    /// and the full text of interfaces and enums. This is what a worker gets about files it does not review.
    /// </summary>
    public string ContractDigest()
    {
        var sb = new StringBuilder();
        foreach (var file in Files)
        {
            sb.Append("// File: ").AppendLine(file.Name);
            var depth = 0;
            var keepDepth = -1;
            foreach (var line in file.Lines)
            {
                var t = line.Trim();
                var opensContract = ContractBlockRegex().IsMatch(t);
                if (opensContract && keepDepth < 0)
                    keepDepth = depth;

                var keep = keepDepth >= 0 || t.StartsWith("///", StringComparison.Ordinal) || IsPublicDeclaration(t);
                if (keep && t.Length > 0)
                    sb.AppendLine(line.TrimEnd().EndsWith('{') && keepDepth < 0 ? line.TrimEnd()[..^1].TrimEnd() + " { ... }" : line);

                depth += t.Count(c => c == '{') - t.Count(c => c == '}');
                if (keepDepth >= 0 && depth <= keepDepth && t.Contains('}'))
                    keepDepth = -1;
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static bool IsPublicDeclaration(string t) =>
        (t.StartsWith("public ", StringComparison.Ordinal) || t.StartsWith("internal ", StringComparison.Ordinal))
        && !t.StartsWith("public static Money operator", StringComparison.Ordinal);

    [GeneratedRegex(@"#(?:BUG|SEE):(?<id>[A-Z]+\d+)")]
    private static partial Regex MarkerRegex();

    [GeneratedRegex(@"\s*//\s*(?:#(?:BUG|SEE):[A-Z]+\d+\s*)+$")]
    private static partial Regex MarkerCommentRegex();

    [GeneratedRegex(@"^(public |internal )?(sealed )?(interface|enum) ")]
    private static partial Regex ContractBlockRegex();
}

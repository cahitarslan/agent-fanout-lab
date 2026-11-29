using System.Text.Json;

namespace AgentFanout;

public sealed record TicketScore(int Total, int CategoryOk, int AmountOk, int UrgentOk, int AllOk, int Missing, IReadOnlyList<int> WrongIds);

public sealed record ReviewScore(
    IReadOnlyList<string> Found, int LocalFound, int LocalTotal, int CrossFound, int CrossTotal,
    int Findings, IReadOnlyList<Finding> Extra, IReadOnlyList<Finding> NearMiss);

public static class Grading
{
    /// <summary>How far a reported line may be from the marked line and still count.</summary>
    public const int LineTolerance = 3;

    public static TicketScore ScoreTickets(IReadOnlyList<Ticket> truth, string finalJson)
    {
        var labels = (JsonSerializer.Deserialize<TicketLabels>(finalJson, Orchestrator.Json)?.Items ?? [])
            .GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First());

        int cat = 0, amount = 0, urgent = 0, all = 0, missing = 0;
        var wrong = new List<int>();
        foreach (var t in truth)
        {
            if (!labels.TryGetValue(t.Id, out var l))
            {
                missing++;
                wrong.Add(t.Id);
                continue;
            }

            var c = string.Equals(l.Category, t.Category, StringComparison.OrdinalIgnoreCase);
            var a = (l.AmountTry, t.AmountTry) switch
            {
                (null, null) => true,
                ({ } x, { } y) => Math.Abs(x - y) < 0.005m,
                _ => false,
            };
            var u = l.Urgent == t.Urgent;

            cat += c ? 1 : 0;
            amount += a ? 1 : 0;
            urgent += u ? 1 : 0;
            if (c && a && u) all++;
            else wrong.Add(t.Id);
        }

        return new TicketScore(truth.Count, cat, amount, urgent, all, missing, wrong);
    }

    public static ReviewScore ScoreReview(Codebase code, string finalJson)
    {
        var findings = JsonSerializer.Deserialize<Findings>(finalJson, Orchestrator.Json)?.Items ?? [];
        var found = new HashSet<string>(StringComparer.Ordinal);
        var extra = new List<Finding>();
        var nearMiss = new List<Finding>();

        foreach (var f in findings)
        {
            var file = Path.GetFileName(f.File.Replace('\\', '/'));
            var atSite = code.Bugs
                .Where(b => b.Sites.Any(s => string.Equals(s.File, file, StringComparison.OrdinalIgnoreCase)
                                             && Math.Abs(s.Line - f.Line) <= LineTolerance))
                .ToList();
            var matched = atSite
                .Where(b => b.Keywords.Any(k => f.Summary.Contains(k, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            if (matched.Count > 0)
            {
                foreach (var b in matched) found.Add(b.Id);
            }
            else
            {
                extra.Add(f);
                if (atSite.Count > 0) nearMiss.Add(f);
            }
        }

        var local = code.Bugs.Where(b => !b.IsCrossFile).ToList();
        var cross = code.Bugs.Where(b => b.IsCrossFile).ToList();
        return new ReviewScore(
            found.Order(StringComparer.Ordinal).ToList(),
            local.Count(b => found.Contains(b.Id)), local.Count,
            cross.Count(b => found.Contains(b.Id)), cross.Count,
            findings.Count, extra, nearMiss);
    }

    /// <summary>Cross-file bugs whose files all land with the same worker for a given split. The rest cannot be seen by anyone.</summary>
    public static IReadOnlyList<string> CoLocatedCrossBugs(Codebase code, int agents)
    {
        var chunks = Partition.Contiguous(code.Files, agents)
            .Select(c => c.Select(f => f.Name).ToHashSet(StringComparer.Ordinal))
            .ToList();
        return code.Bugs
            .Where(b => b.IsCrossFile && chunks.Any(c => b.Files.All(c.Contains)))
            .Select(b => b.Id)
            .ToList();
    }
}

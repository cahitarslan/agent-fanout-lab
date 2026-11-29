using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AgentFanout;

public sealed record Stat(double Mean, double Min, double Max)
{
    public static Stat Of(IEnumerable<double> values)
    {
        var v = values.ToList();
        return new Stat(Math.Round(v.Average(), 4), Math.Round(v.Min(), 4), Math.Round(v.Max(), 4));
    }
}

public static class Report
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void Write(IReadOnlyList<RunResult> runs, IReadOnlyList<Ticket> tickets, Codebase code, string outDir)
    {
        var simple = runs.Where(r => r.Task == "simple")
            .GroupBy(r => (r.Model, r.Agents, r.Variant))
            .OrderBy(g => g.Key.Model, StringComparer.Ordinal).ThenBy(g => g.Key.Variant, StringComparer.Ordinal).ThenBy(g => g.Key.Agents)
            .Select(g =>
            {
                var scores = g.Select(r => Grading.ScoreTickets(tickets, r.FinalOutput)).ToList();
                return new
                {
                    model = g.Key.Model, agents = g.Key.Agents, variant = g.Key.Variant, reps = g.Count(),
                    wallSeconds = Stat.Of(g.Select(r => r.WallMs / 1000.0)),
                    costUsd = Stat.Of(g.Select(r => (double)r.CostUsd)),
                    inputTokens = Stat.Of(g.Select(r => (double)r.InputTokens)),
                    outputTokens = Stat.Of(g.Select(r => (double)r.OutputTokens)),
                    accuracy = Stat.Of(scores.Select(s => (double)s.AllOk / s.Total)),
                    categoryAccuracy = Stat.Of(scores.Select(s => (double)s.CategoryOk / s.Total)),
                    amountAccuracy = Stat.Of(scores.Select(s => (double)s.AmountOk / s.Total)),
                    urgentAccuracy = Stat.Of(scores.Select(s => (double)s.UrgentOk / s.Total)),
                    missing = scores.Sum(s => s.Missing),
                    wrongIds = scores.SelectMany(s => s.WrongIds).GroupBy(i => i).OrderByDescending(x => x.Count()).ThenBy(x => x.Key)
                        .Select(x => new { id = x.Key, times = x.Count() }).ToList(),
                };
            }).ToList();

        var review = runs.Where(r => r.Task == "review")
            .GroupBy(r => (r.Model, r.Agents, r.Variant))
            .OrderBy(g => g.Key.Model, StringComparer.Ordinal).ThenBy(g => g.Key.Variant, StringComparer.Ordinal).ThenBy(g => g.Key.Agents)
            .Select(g =>
            {
                var scores = g.Select(r => Grading.ScoreReview(code, r.FinalOutput)).ToList();
                return new
                {
                    model = g.Key.Model, agents = g.Key.Agents, variant = g.Key.Variant, reps = g.Count(),
                    wallSeconds = Stat.Of(g.Select(r => r.WallMs / 1000.0)),
                    mergeSeconds = Stat.Of(g.Select(r => r.MergeMs / 1000.0)),
                    costUsd = Stat.Of(g.Select(r => (double)r.CostUsd)),
                    inputTokens = Stat.Of(g.Select(r => (double)r.InputTokens)),
                    outputTokens = Stat.Of(g.Select(r => (double)r.OutputTokens)),
                    localFound = Stat.Of(scores.Select(s => (double)s.LocalFound)),
                    crossFound = Stat.Of(scores.Select(s => (double)s.CrossFound)),
                    findings = Stat.Of(scores.Select(s => (double)s.Findings)),
                    extra = Stat.Of(scores.Select(s => (double)s.Extra.Count)),
                    perBug = code.Bugs.ToDictionary(b => b.Id, b => Math.Round(scores.Count(s => s.Found.Contains(b.Id)) / (double)scores.Count, 3)),
                    nearMiss = scores.SelectMany(s => s.NearMiss).Select(f => $"{f.File}:{f.Line} {f.Summary}").ToList(),
                    extraFindings = scores.SelectMany(s => s.Extra).Select(f => $"{f.File}:{f.Line} {f.Summary}").ToList(),
                };
            }).ToList();

        var agentCounts = runs.Where(r => r.Task == "review").Select(r => r.Agents).Distinct().Order().ToList();
        var result = new
        {
            generatedAt = DateTimeOffset.UtcNow,
            totalCostUsd = Math.Round(runs.Sum(r => r.CostUsd), 4),
            totalCalls = runs.Sum(r => r.Calls.Count),
            tickets = tickets.Count,
            files = code.Files.Select(f => new { name = f.Name, lines = f.Lines.Count }).ToList(),
            bugs = code.Bugs.Select(b => new { id = b.Id, kind = b.Kind, title = b.Title, files = b.Files.ToList() }).ToList(),
            coLocation = agentCounts.Select(k => new
            {
                agents = k,
                split = Partition.Contiguous(code.Files, k).Select(c => c.Select(f => f.Name).ToList()).ToList(),
                coLocatedCrossBugs = Grading.CoLocatedCrossBugs(code, k),
            }).ToList(),
            simple,
            review,
        };

        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "results.json"),
            JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));

        var md = new StringBuilder();
        md.AppendLine("# Results").AppendLine();
        md.AppendLine(Inv, $"{runs.Count} runs, {result.totalCalls} model calls, {result.totalCostUsd:0.0000} USD at list prices.").AppendLine();

        md.AppendLine("## Simple task: label 60 support messages").AppendLine();
        md.AppendLine("| Model | Agents | Wall time (s) | Cost (USD) | All labels right | Category | Amount | Urgent |");
        md.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var s in simple)
            md.AppendLine(Inv, $"| {s.model} | {s.agents} | {s.wallSeconds.Mean:0.0} ({s.wallSeconds.Min:0.0}-{s.wallSeconds.Max:0.0}) | {s.costUsd.Mean:0.0000} | {s.accuracy.Mean:P1} | {s.categoryAccuracy.Mean:P1} | {s.amountAccuracy.Mean:P1} | {s.urgentAccuracy.Mean:P1} |");
        md.AppendLine();

        md.AppendLine("## Complex task: review a 13-file payment module with 10 local and 10 cross-file bugs").AppendLine();
        md.AppendLine("| Model | Variant | Agents | Wall time (s) | Cost (USD) | Local found /10 | Cross-file found /10 | Other findings |");
        md.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|");
        foreach (var r in review)
            md.AppendLine(Inv, $"| {r.model} | {r.variant} | {r.agents} | {r.wallSeconds.Mean:0.0} ({r.wallSeconds.Min:0.0}-{r.wallSeconds.Max:0.0}) | {r.costUsd.Mean:0.0000} | {r.localFound.Mean:0.0} | {r.crossFound.Mean:0.0} | {r.extra.Mean:0.0} |");
        md.AppendLine();

        md.AppendLine("## Cross-file bugs that one worker can see whole, by split").AppendLine();
        foreach (var c in result.coLocation)
            md.AppendLine(Inv, $"- {c.agents} agent(s): {c.coLocatedCrossBugs.Count}/10 ({string.Join(", ", c.coLocatedCrossBugs)})");
        md.AppendLine();
        md.AppendLine("Every answer, merge and token count is in `runs.jsonl`. `nearMiss` in `results.json` lists findings at a bug's line that the keyword check did not credit, for review by hand.");

        File.WriteAllText(Path.Combine(outDir, "summary.md"), md.ToString());
    }
}

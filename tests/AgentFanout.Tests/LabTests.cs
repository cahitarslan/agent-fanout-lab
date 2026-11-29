using System.Text.Json;
using AgentFanout;

namespace AgentFanout.Tests;

public sealed class LabTests
{
    private static readonly string Root = FindRoot();

    private static Codebase LoadCode()
    {
        var bugs = JsonSerializer.Deserialize<List<PlantedBug>>(File.ReadAllText(Path.Combine(Root, "data", "bugs.json")), Orchestrator.Json)!;
        return Codebase.Load(Path.Combine(Root, "data", "codebase"), bugs);
    }

    [Theory]
    [InlineData(13, 1)]
    [InlineData(13, 3)]
    [InlineData(13, 5)]
    [InlineData(13, 10)]
    [InlineData(60, 10)]
    public void Partition_keeps_every_item_once_and_balances_sizes(int count, int k)
    {
        var items = Enumerable.Range(0, count).ToList();
        var chunks = Partition.Contiguous(items, k);

        Assert.Equal(k, chunks.Count);
        Assert.Equal(items, chunks.SelectMany(c => c));
        Assert.True(chunks.Max(c => c.Count) - chunks.Min(c => c.Count) <= 1);
    }

    [Fact]
    public void Models_never_see_bug_markers()
    {
        var code = LoadCode();
        var everything = string.Concat(code.Files.Select(Codebase.Render)) + code.ContractDigest();

        Assert.DoesNotContain("#BUG", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("#SEE", everything, StringComparison.Ordinal);
    }

    [Fact]
    public void Answer_key_has_ten_local_and_ten_cross_file_bugs()
    {
        var code = LoadCode();

        Assert.Equal(10, code.Bugs.Count(b => !b.IsCrossFile));
        Assert.Equal(10, code.Bugs.Count(b => b.IsCrossFile));
    }

    [Fact]
    public void One_agent_sees_every_cross_file_bug_whole()
    {
        Assert.Equal(10, Grading.CoLocatedCrossBugs(LoadCode(), 1).Count);
    }

    [Fact]
    public void Finding_counts_only_at_the_right_line_with_the_right_reason()
    {
        var code = LoadCode();
        var x1 = code.Bugs.Single(b => b.Id == "X1").Sites.First(s => s.File == "CheckoutService.cs");

        string Json(int line, string summary) =>
            JsonSerializer.Serialize(new Findings([new Finding("CheckoutService.cs", line, summary)]));

        Assert.Contains("X1", Grading.ScoreReview(code, Json(x1.Line, "Passes lira where the gateway expects minor units (kuruş).")).Found);
        Assert.DoesNotContain("X1", Grading.ScoreReview(code, Json(x1.Line + 10, "Passes lira where the gateway expects minor units.")).Found);
        Assert.DoesNotContain("X1", Grading.ScoreReview(code, Json(x1.Line, "Variable could be renamed.")).Found);
    }

    [Fact]
    public void Ticket_grader_gives_full_marks_to_the_truth()
    {
        var tickets = JsonSerializer.Deserialize<List<Ticket>>(File.ReadAllText(Path.Combine(Root, "data", "tickets.json")), Orchestrator.Json)!;
        var truth = JsonSerializer.Serialize(new TicketLabels(tickets.Select(t => new TicketLabel(t.Id, t.Category, t.AmountTry, t.Urgent)).ToList()));

        var score = Grading.ScoreTickets(tickets, truth);

        Assert.Equal(tickets.Count, score.AllOk);
    }

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "AgentFanout.slnx")))
                return dir.FullName;
        throw new DirectoryNotFoundException("AgentFanout.slnx not found.");
    }
}

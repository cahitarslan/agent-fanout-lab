using System.Globalization;
using System.Text.Json;
using AgentFanout;

var root = FindRepoRoot();
var bugs = JsonSerializer.Deserialize<List<PlantedBug>>(File.ReadAllText(Path.Combine(root, "data", "bugs.json")), Orchestrator.Json)!;
var code = Codebase.Load(Path.Combine(root, "data", "codebase"), bugs);
var tickets = JsonSerializer.Deserialize<List<Ticket>>(File.ReadAllText(Path.Combine(root, "data", "tickets.json")), Orchestrator.Json)!;
var log = new RunLog(Path.Combine(root, "results", "runs.jsonl"));

var command = args.FirstOrDefault() ?? "help";
var options = ParseOptions(args.Skip(1));

switch (command)
{
    case "check":
        Check();
        break;
    case "run":
        await RunAsync();
        break;
    case "report":
        Report.Write(log.ReadAll(), tickets, code, Path.Combine(root, "results"));
        Console.WriteLine(File.ReadAllText(Path.Combine(root, "results", "summary.md")));
        break;
    default:
        Console.WriteLine("""
            Usage:
              check                       validate data and answer key, no API calls
              run --task simple|review --models m1,m2 --agents 1,3,5,10 [--variants naive,contracts]
                  [--reps 3] [--effort medium] [--budget 3]
              report                      write results/summary.md and results/results.json
            """);
        break;
}

void Check()
{
    Console.WriteLine($"{tickets.Count} tickets, {code.Files.Count} files, {code.Files.Sum(f => f.Lines.Count)} lines, {code.Bugs.Count} planted bugs");
    foreach (var b in code.Bugs)
        Console.WriteLine($"  {b.Id,-4} {b.Kind,-6} {string.Join(", ", b.Sites.Select(s => $"{s.File}:{s.Line}"))}");

    Console.WriteLine($"Full listing: {code.Files.Sum(f => Codebase.Render(f).Length)} chars, contract digest: {code.ContractDigest().Length} chars");
    foreach (var k in new[] { 1, 3, 5, 10 })
        Console.WriteLine($"  {k,2} agents: cross-file bugs seen whole by one worker: {string.Join(", ", Grading.CoLocatedCrossBugs(code, k))}");

    // The grader must give full marks to a perfect answer and nothing to an empty one.
    var perfectTickets = JsonSerializer.Serialize(new TicketLabels(tickets.Select(t => new TicketLabel(t.Id, t.Category, t.AmountTry, t.Urgent)).ToList()));
    var ts = Grading.ScoreTickets(tickets, perfectTickets);
    var perfectReview = JsonSerializer.Serialize(new Findings(code.Bugs.Select(b => new Finding(b.Sites[0].File, b.Sites[0].Line, b.Title)).ToList()));
    var rs = Grading.ScoreReview(code, perfectReview);
    var empty = Grading.ScoreReview(code, """{"findings":[]}""");
    var ok = ts.AllOk == tickets.Count && rs.LocalFound == rs.LocalTotal && rs.CrossFound == rs.CrossTotal && empty.Found.Count == 0;
    Console.WriteLine($"Grader self-test: tickets {ts.AllOk}/{tickets.Count}, review {rs.LocalFound}/{rs.LocalTotal} local + {rs.CrossFound}/{rs.CrossTotal} cross, empty {empty.Found.Count}: {(ok ? "OK" : "FAILED")}");

    if (options.ContainsKey("digest"))
        Console.WriteLine(code.ContractDigest());
    if (!ok)
        Environment.Exit(1);
}

async Task RunAsync()
{
    var task = Require("task");
    var models = Require("models").Split(',');
    var agents = Require("agents").Split(',').Select(int.Parse).ToList();
    var variants = (options.GetValueOrDefault("variants") ?? "naive").Split(',');
    var reps = int.Parse(options.GetValueOrDefault("reps") ?? "3", CultureInfo.InvariantCulture);
    var effort = options.GetValueOrDefault("effort") ?? "medium";
    var budget = new BudgetGuard(decimal.Parse(options.GetValueOrDefault("budget") ?? "3", CultureInfo.InvariantCulture));
    budget.Add(log.ReadAll().Sum(r => r.CostUsd)); // the cap covers earlier sessions of the same experiment too

    var orchestrator = new Orchestrator(new AnthropicChatModel(budget, effort));
    var done = log.ReadAll().Select(r => r.RunId).ToHashSet(StringComparer.Ordinal);

    // Repetition is the outer loop, so a slow minute at the provider spreads over all configurations instead of hitting one.
    for (var rep = 1; rep <= reps; rep++)
    foreach (var model in models)
    foreach (var k in agents)
    foreach (var variant in k == 1 ? new[] { "single" } : variants)
    {
        var spec = new RunSpec(task, model, k, variant, rep);
        if (done.Contains(spec.RunId))
            continue;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var result = task switch
                {
                    "simple" => await orchestrator.RunSimpleAsync(spec, tickets, CancellationToken.None),
                    "review" => await orchestrator.RunReviewAsync(spec, code, CancellationToken.None),
                    _ => throw new ArgumentException($"Unknown task {task}."),
                };
                log.Append(result);
                Console.WriteLine($"{spec.RunId,-48} {result.WallMs / 1000.0,6:0.0}s {result.CostUsd,8:0.0000}$ calls={result.Calls.Count} total={budget.Spent:0.0000}$");
                break;
            }
            catch (BudgetExceededException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return;
            }
            catch (Exception ex) when (attempt < 2)
            {
                Console.Error.WriteLine($"{spec.RunId} failed ({ex.GetType().Name}: {ex.Message}), running it again.");
            }
        }
    }
}

string Require(string name) =>
    options.GetValueOrDefault(name) ?? throw new ArgumentException($"--{name} is required.");

static Dictionary<string, string?> ParseOptions(IEnumerable<string> args)
{
    var result = new Dictionary<string, string?>(StringComparer.Ordinal);
    string? key = null;
    foreach (var a in args)
    {
        if (a.StartsWith("--", StringComparison.Ordinal))
        {
            key = a[2..];
            result[key] = null;
        }
        else if (key is not null)
        {
            result[key] = a;
            key = null;
        }
    }
    return result;
}

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "AgentFanout.slnx")))
            return dir.FullName;
    throw new DirectoryNotFoundException("Run from inside the repository (AgentFanout.slnx not found).");
}

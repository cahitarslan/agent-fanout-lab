using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AgentFanout;

public sealed record Ticket(int Id, string Text, string Category, decimal? AmountTry, bool Urgent);

public sealed record TicketLabel(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("amount_try")] decimal? AmountTry,
    [property: JsonPropertyName("urgent")] bool Urgent);

public sealed record TicketLabels([property: JsonPropertyName("items")] List<TicketLabel> Items);

public sealed record Finding(
    [property: JsonPropertyName("file")] string File,
    [property: JsonPropertyName("line")] int Line,
    [property: JsonPropertyName("summary")] string Summary);

public sealed record Findings([property: JsonPropertyName("findings")] List<Finding> Items);

/// <summary>One configuration of the experiment: which task, which model, how many workers, how the work is split.</summary>
public sealed record RunSpec(string Task, string Model, int Agents, string Variant, int Rep)
{
    public string RunId => $"{Task}|{Model}|{Agents}|{Variant}|{Rep}";
}

public sealed record RunResult(
    string RunId, string Task, string Model, int Agents, string Variant, int Rep,
    DateTimeOffset StartedAt, long WallMs, long FanOutMs, long MergeMs,
    IReadOnlyList<ModelCall> Calls, IReadOnlyList<string> WorkerOutputs, string FinalOutput)
{
    public decimal CostUsd => Calls.Sum(c => c.CostUsd);
    public long InputTokens => Calls.Sum(c => c.InputTokens);
    public long OutputTokens => Calls.Sum(c => c.OutputTokens);
}

/// <summary>
/// Coordinator + workers. The coordinator splits the input, workers run truly in parallel,
/// then the coordinator merges. With one agent there is no split and no merge: one call does everything.
/// </summary>
public sealed class Orchestrator(IChatModel model)
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public async Task<RunResult> RunSimpleAsync(RunSpec spec, IReadOnlyList<Ticket> tickets, CancellationToken ct)
    {
        var started = DateTimeOffset.UtcNow;
        var wall = Stopwatch.StartNew();

        var chunks = Partition.Contiguous(tickets, spec.Agents);
        var replies = await Task.WhenAll(chunks.Select((chunk, i) => model.CompleteJsonAsync(new ModelRequest(
            Role: spec.Agents == 1 ? "single" : $"worker-{i + 1}",
            Model: spec.Model,
            System: Prompts.TicketSystem,
            User: Prompts.TicketUser(chunk),
            JsonSchema: Prompts.TicketSchema), ct)));
        var fanOut = wall.ElapsedMilliseconds;

        // Merging labels is a concatenation. A model call here would only add cost and latency,
        // so the coordinator for this task is plain code.
        var merged = new TicketLabels(replies
            .SelectMany(r => JsonSerializer.Deserialize<TicketLabels>(r.Json, Json)?.Items ?? [])
            .OrderBy(l => l.Id)
            .ToList());
        wall.Stop();

        return new RunResult(spec.RunId, spec.Task, spec.Model, spec.Agents, spec.Variant, spec.Rep, started,
            wall.ElapsedMilliseconds, fanOut, wall.ElapsedMilliseconds - fanOut,
            replies.Select(r => r.Call).ToList(), replies.Select(r => r.Json).ToList(),
            JsonSerializer.Serialize(merged));
    }

    public async Task<RunResult> RunReviewAsync(RunSpec spec, Codebase code, CancellationToken ct)
    {
        var started = DateTimeOffset.UtcNow;
        var wall = Stopwatch.StartNew();

        var digest = spec.Variant == "contracts" ? code.ContractDigest() : null;
        var chunks = Partition.Contiguous(code.Files, spec.Agents);
        var replies = await Task.WhenAll(chunks.Select((chunk, i) => model.CompleteJsonAsync(new ModelRequest(
            Role: spec.Agents == 1 ? "single" : $"worker-{i + 1}",
            Model: spec.Model,
            System: Prompts.ReviewSystem,
            User: Prompts.ReviewUser(chunk, digest, code.Files.Count),
            JsonSchema: Prompts.FindingsSchema), ct)));
        var fanOut = wall.ElapsedMilliseconds;

        var calls = replies.Select(r => r.Call).ToList();
        string final;
        if (replies.Length == 1)
        {
            final = replies[0].Json;
        }
        else
        {
            // Workers may report the same bug from both sides of a contract; the coordinator removes duplicates.
            var merge = await model.CompleteJsonAsync(new ModelRequest(
                Role: "coordinator",
                Model: spec.Model,
                System: Prompts.MergeSystem,
                User: Prompts.MergeUser(replies.Select(r => r.Json)),
                JsonSchema: Prompts.FindingsSchema), ct);
            calls.Add(merge.Call);
            final = merge.Json;
        }
        wall.Stop();

        return new RunResult(spec.RunId, spec.Task, spec.Model, spec.Agents, spec.Variant, spec.Rep, started,
            wall.ElapsedMilliseconds, fanOut, wall.ElapsedMilliseconds - fanOut,
            calls, replies.Select(r => r.Json).ToList(), final);
    }
}

public static class Prompts
{
    public const string TicketSystem = """
        You label customer support messages for a Turkish online shop. The messages are in Turkish.
        For every message return its id and three labels:

        category, exactly one of:
        - refund: the customer wants money back, a return or a cancellation with a refund
        - shipping: delivery, courier, tracking, address or package condition
        - payment: charges, declined cards, installments, invoices, discount codes, gift cards
        - account: login, password, e-mail or phone change, account security, closing the account
        - product: questions about a product, its features, stock, size, price or a defect when no refund is asked

        amount_try: the amount of money in Turkish lira written in the message, digits or words, as a number
        (1.249,90 TL is 1249.90; "iki yüz lira" is 200). null when the message has no amount. A message has at most one amount.

        urgent: true only when money was taken without a matching order, money was taken twice,
        or someone other than the customer accessed or changed the account. Otherwise false.

        Return one item for every message you receive, nothing else.
        """;

    public static string TicketUser(IEnumerable<Ticket> tickets)
    {
        var sb = new StringBuilder("Messages:\n");
        foreach (var t in tickets)
            sb.Append('#').Append(t.Id).Append(": ").AppendLine(t.Text);
        return sb.ToString();
    }

    public const string TicketSchema = """
        {
          "type": "object",
          "properties": {
            "items": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "id": { "type": "integer" },
                  "category": { "type": "string", "enum": ["refund", "shipping", "payment", "account", "product"] },
                  "amount_try": { "anyOf": [ { "type": "number" }, { "type": "null" } ] },
                  "urgent": { "type": "boolean" }
                },
                "required": ["id", "category", "amount_try", "urgent"],
                "additionalProperties": false
              }
            }
          },
          "required": ["items"],
          "additionalProperties": false
        }
        """;

    public const string ReviewSystem = """
        You are a senior engineer reviewing a C# payment module before release.
        Report real defects: wrong results, lost or wrong money, security holes, reliability problems.
        Do not report style, naming, missing tests or missing comments.
        For each defect give the file name, the line number as shown in the listing, and one sentence in English
        that says what is wrong and what it causes. Report each defect once, at the line where it should be fixed.
        """;

    public static string ReviewUser(IReadOnlyList<SourceFile> files, string? contractDigest, int totalFiles)
    {
        var sb = new StringBuilder();
        if (files.Count < totalFiles)
            sb.Append("The module has ").Append(totalFiles).Append(" files. You review ").Append(files.Count)
              .AppendLine(" of them; other reviewers cover the rest. Only report defects in your files.").AppendLine();

        if (contractDigest is not null)
            sb.AppendLine("Contracts of the whole module (public declarations, constants and doc comments, bodies omitted):")
              .AppendLine(contractDigest);

        sb.AppendLine("Files to review:").AppendLine();
        foreach (var f in files)
            sb.AppendLine(Codebase.Render(f));
        return sb.ToString();
    }

    public const string FindingsSchema = """
        {
          "type": "object",
          "properties": {
            "findings": {
              "type": "array",
              "items": {
                "type": "object",
                "properties": {
                  "file": { "type": "string" },
                  "line": { "type": "integer" },
                  "summary": { "type": "string" }
                },
                "required": ["file", "line", "summary"],
                "additionalProperties": false
              }
            }
          },
          "required": ["findings"],
          "additionalProperties": false
        }
        """;

    public const string MergeSystem = """
        You lead a code review. Several reviewers each checked part of a C# payment module and sent their findings.
        Merge them into one list for the release report. When two findings describe the same defect, keep one,
        at the line where it should be fixed. Keep every distinct finding with its file, line and summary.
        Do not add findings of your own.
        """;

    public static string MergeUser(IEnumerable<string> workerOutputs)
    {
        var sb = new StringBuilder();
        var i = 1;
        foreach (var output in workerOutputs)
            sb.Append("Reviewer ").Append(i++).AppendLine(":").AppendLine(output).AppendLine();
        return sb.ToString();
    }
}

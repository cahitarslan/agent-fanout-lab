using System.Diagnostics;
using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;

namespace AgentFanout;

/// <summary>One model call as it shows up in the results: who made it, what it cost, how long it took.</summary>
public sealed record ModelCall(string Role, string Model, long InputTokens, long OutputTokens, long LatencyMs, decimal CostUsd);

public sealed record ModelRequest(string Role, string Model, string System, string User, string JsonSchema, int MaxTokens = 16_000);

public sealed record ModelReply(string Json, ModelCall Call);

public interface IChatModel
{
    Task<ModelReply> CompleteJsonAsync(ModelRequest request, CancellationToken ct);
}

/// <summary>
/// Thin wrapper over the official Anthropic SDK. Every reply is constrained to a JSON schema,
/// so grading never depends on parsing free text. The SDK retries 429/5xx itself.
/// </summary>
public sealed class AnthropicChatModel(BudgetGuard budget, string effort) : IChatModel
{
    private readonly AnthropicClient _client = new(); // reads ANTHROPIC_API_KEY

    public async Task<ModelReply> CompleteJsonAsync(ModelRequest request, CancellationToken ct)
    {
        budget.EnsureNotExceeded();

        var sw = Stopwatch.StartNew();
        var response = await _client.Messages.Create(new MessageCreateParams
        {
            Model = request.Model,
            MaxTokens = request.MaxTokens,
            System = request.System,
            OutputConfig = new OutputConfig
            {
                Effort = ParseEffort(effort),
                Format = new JsonOutputFormat { Schema = ToSchema(request.JsonSchema) },
            },
            Messages = [new UserMessageParam { Content = request.User }],
        }, cancellationToken: ct);
        sw.Stop();

        if (response.StopReason == StopReason.Refusal)
            throw new InvalidOperationException($"{request.Role}: model {request.Model} refused the request.");
        if (response.StopReason == StopReason.MaxTokens)
            throw new InvalidOperationException($"{request.Role}: reply was cut at max_tokens.");

        var text = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text)).Trim();
        var cost = Pricing.Cost(request.Model, response.Usage.InputTokens, response.Usage.OutputTokens);
        budget.Add(cost);

        var call = new ModelCall(request.Role, request.Model, response.Usage.InputTokens, response.Usage.OutputTokens, sw.ElapsedMilliseconds, cost);
        return new ModelReply(text, call);
    }

    private static Effort ParseEffort(string value) => value switch
    {
        "low" => Effort.Low,
        "medium" => Effort.Medium,
        "high" => Effort.High,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Use low, medium or high."),
    };

    private static Dictionary<string, JsonElement> ToSchema(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
    }
}

/// <summary>List prices in USD per million tokens (input, output), Claude API, checked 29 Nov 2026.</summary>
public static class Pricing
{
    private static readonly Dictionary<string, (decimal In, decimal Out)> PerMillion = new(StringComparer.Ordinal)
    {
        ["claude-opus-5-5"] = (4.00m, 20.00m),
        ["claude-sonnet-5-5"] = (2.00m, 10.00m),
        ["claude-haiku-5-5"] = (0.10m, 0.50m),
    };

    public static decimal Cost(string model, long input, long output) =>
        PerMillion.TryGetValue(model, out var p)
            ? (input * p.In + output * p.Out) / 1_000_000m
            : throw new ArgumentException($"No price for model {model}. Add it to Pricing.", nameof(model));
}

/// <summary>
/// Hard spending cap for a whole experiment. Parallel agents can burn money fast,
/// so the cap is checked before every call and updated after it, from all threads.
/// </summary>
public sealed class BudgetGuard(decimal capUsd)
{
    private readonly Lock _gate = new();
    private decimal _spent;

    public decimal Spent { get { lock (_gate) return _spent; } }

    public void Add(decimal usd)
    {
        lock (_gate) _spent += usd;
    }

    public void EnsureNotExceeded()
    {
        var spent = Spent;
        if (spent >= capUsd)
            throw new BudgetExceededException($"Budget of {capUsd} USD reached ({spent:0.0000} USD spent). Raise --budget to continue.");
    }
}

public sealed class BudgetExceededException(string message) : Exception(message);

using Microsoft.Extensions.Logging;

namespace Shop.Payments;

/// <summary>Retries transient gateway failures with exponential backoff.</summary>
public sealed class RetryPolicy(ISettings settings, ILogger<RetryPolicy> log)
{
    private readonly int _maxAttempts = int.Parse(settings.Get(SettingKeys.GatewayMaxAttempts) ?? "3");

    private readonly TimeSpan _timeout =
        TimeSpan.FromSeconds(int.Parse(settings.Get("Payments:Gateway:TimeoutSeconds") ?? "30")); // #BUG:X2

    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        var delay = TimeSpan.FromMilliseconds(200);

        for (var attempt = 1; ; attempt++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(_timeout);

            try
            {
                return await action(timeout.Token);
            }
            catch (Exception ex) when (attempt <= _maxAttempts) // #BUG:X8 #BUG:L5
            {
                log.LogWarning(ex, "Gateway call failed on attempt {Attempt}, retrying in {Delay}", attempt, delay);
                await Task.Delay(delay, ct);
                delay *= 2;
            }
        }
    }
}

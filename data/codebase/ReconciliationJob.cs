using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace Shop.Payments;

/// <summary>Nightly job: asks the provider about orders that stayed pending for more than an hour.</summary>
public sealed class ReconciliationJob(IOrderRepository orders, ISettings settings, TimeProvider clock, ILogger<ReconciliationJob> log)
{
    private const int PageSize = 500; // #SEE:X10

    public async Task RunAsync(CancellationToken ct)
    {
        var before = clock.GetUtcNow().UtcDateTime.AddHours(-1);
        var baseUrl = settings.Get(SettingKeys.GatewayBaseUrl) ?? throw new InvalidOperationException("Gateway URL is not set.");
        var skip = 0;
        IReadOnlyList<Order> page;

        do
        {
            page = await orders.ListPendingAsync(before, skip, PageSize, ct); // #SEE:X10
            foreach (var order in page)
            {
                using var http = new HttpClient { BaseAddress = new Uri(baseUrl) }; // #BUG:L10
                var status = await http.GetFromJsonAsync<ProviderStatus>($"v1/orders/{order.Id}", ct);
                log.LogInformation("Order {OrderId} is {Status} at the provider", order.Id, status?.Code);
            }

            skip += page.Count;
        }
        while (page.Count == PageSize); // #BUG:X10
    }

    private sealed record ProviderStatus(int Code);
}

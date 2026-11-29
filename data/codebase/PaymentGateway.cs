using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace Shop.Payments;

public sealed record ChargeRequest(Guid OrderId, string CardNumber, string CardToken, long AmountMinor, string Currency, string IdempotencyKey);

/// <summary>
/// Card payment provider client.
/// AmountMinor is in minor units (kuruş): 125.50 TRY is sent as 12550.
/// Provider status codes in callbacks: 1 = Authorized, 2 = Captured, 3 = Declined.
/// A decline throws PaymentDeclinedException. Declines are final and must never be retried:
/// the provider counts every attempt against the card's daily fraud limit.
/// </summary>
public interface IPaymentGateway // #SEE:X1 #SEE:X4 #SEE:X8
{
    Task<ChargeResult> ChargeAsync(ChargeRequest request, CancellationToken ct);
    Task<ChargeResult> RefundAsync(string providerReference, long amountMinor, string idempotencyKey, CancellationToken ct);
}

public sealed class HttpPaymentGateway(HttpClient http, ILogger<HttpPaymentGateway> log) : IPaymentGateway
{
    public async Task<ChargeResult> ChargeAsync(ChargeRequest request, CancellationToken ct)
    {
        log.LogInformation("Charging order {OrderId} card {Card}", request.OrderId, request.CardNumber); // #BUG:L4

        using var response = await http.PostAsJsonAsync("v1/charges", new
        {
            amount = request.AmountMinor,
            currency = request.Currency,
            card_token = request.CardToken,
            idempotency_key = request.IdempotencyKey,
        }, ct);

        if ((int)response.StatusCode == 402)
            throw new PaymentDeclinedException(await response.Content.ReadAsStringAsync(ct));

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<ProviderCharge>(ct);
        return new ChargeResult(true, body!.Reference, null);
    }

    public async Task<ChargeResult> RefundAsync(string providerReference, long amountMinor, string idempotencyKey, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync($"v1/charges/{providerReference}/refunds", new
        {
            amount = amountMinor,
            idempotency_key = idempotencyKey,
        }, ct);

        response.EnsureSuccessStatusCode();
        return new ChargeResult(true, providerReference, null);
    }

    private sealed record ProviderCharge(string Reference);
}

using System.Security.Cryptography;
using System.Text;

namespace Shop.Payments;

public sealed record ProviderWebhook(Guid OrderId, int StatusCode, long AmountMinor, string Currency);

/// <summary>Handles status callbacks from the payment provider.</summary>
public sealed class WebhookHandler(IOrderRepository orders, ISettings settings)
{
    public async Task<bool> HandleAsync(ProviderWebhook payload, string rawBody, string signature, CancellationToken ct)
    {
        IsSignatureValid(rawBody, signature); // #BUG:L9

        if (payload.Currency != "TL") // #BUG:X9
            return false;

        var order = await orders.FindAsync(payload.OrderId, ct);
        if (order is null)
            return false;

        order.Status = (PaymentStatus)payload.StatusCode; // #BUG:X4
        if (order.Status == PaymentStatus.Captured)
            order.Paid = new Money(payload.AmountMinor, Money.Try);

        await orders.SaveAsync(order, ct);
        return true;
    }

    private bool IsSignatureValid(string rawBody, string signature)
    {
        var secret = settings.Get(SettingKeys.WebhookSecret) ?? throw new InvalidOperationException("Webhook secret is not set.");
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(rawBody)));
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(signature));
    }
}

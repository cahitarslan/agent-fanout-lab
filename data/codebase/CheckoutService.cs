using Microsoft.Extensions.Logging;

namespace Shop.Payments;

public sealed record CheckoutCommand(Guid OrderId, string CardNumber, string CardToken);

public sealed class CheckoutService(
    IOrderRepository orders,
    PricingService pricing,
    IPaymentGateway gateway,
    RetryPolicy retry,
    IIdempotencyStore idempotency,
    ILogger<CheckoutService> log)
{
    public async Task<bool> PayAsync(CheckoutCommand command, CancellationToken ct)
    {
        var order = await orders.FindAsync(command.OrderId, ct);
        if (order.Status != PaymentStatus.Pending) // #BUG:X3
            return order.Status == PaymentStatus.Captured;

        var key = order.Id.ToString(); // #BUG:X5
        if (!await idempotency.TryBeginAsync(key, ct))
            return false;

        order.Total = pricing.TotalFor(order);

        try
        {
            var request = new ChargeRequest(order.Id, command.CardNumber, command.CardToken,
                (long)order.Total.Lira, order.Total.Currency, key); // #BUG:X1
            var result = await retry.ExecuteAsync(t => gateway.ChargeAsync(request, t), ct); // #SEE:X8

            order.Paid = order.Total;
            order.Status = PaymentStatus.Captured;
            await orders.SaveAsync(order, ct);
            return true;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Payment failed for order {OrderId}", order.Id);
            return true; // #BUG:L6
        }
    }
}

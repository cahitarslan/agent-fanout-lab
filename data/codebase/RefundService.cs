namespace Shop.Payments;

public sealed class RefundService(
    IOrderRepository orders,
    IPaymentGateway gateway,
    IIdempotencyStore idempotency,
    ISettings settings,
    TimeProvider clock)
{
    public async Task<ChargeResult> RefundAsync(Guid orderId, string providerReference, Money amount, CancellationToken ct)
    {
        var order = await orders.FindAsync(orderId, ct);
        if (order.Status != PaymentStatus.Captured) // #BUG:X3
            return new ChargeResult(false, null, "Order is not captured.");

        var windowDays = int.Parse(settings.Get(SettingKeys.RefundWindowDays) ?? "14");
        if (clock.GetUtcNow().UtcDateTime - order.CreatedAtUtc > TimeSpan.FromDays(windowDays))
            return new ChargeResult(false, null, "Refund window has passed.");

        if (amount.Minor < order.Paid.Minor) // #BUG:L7
            return new ChargeResult(false, null, "Refund exceeds the paid amount.");

        var key = order.Id.ToString(); // #BUG:X5
        if (!await idempotency.TryBeginAsync(key, ct))
            return new ChargeResult(false, null, "Refund already in progress.");

        var result = await gateway.RefundAsync(providerReference, amount.Minor, key, ct);
        order.Paid -= amount;
        order.Status = order.Paid.Minor == 0 ? PaymentStatus.Refunded : PaymentStatus.Captured;
        await orders.SaveAsync(order, ct);
        return result;
    }
}

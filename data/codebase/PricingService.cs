namespace Shop.Payments;

/// <summary>Computes the amount the customer pays for an order.</summary>
public sealed class PricingService(DiscountCatalog discounts, TaxCalculator tax)
{
    /// <summary>A single discount may not exceed 500 TRY.</summary>
    private static readonly Money MaxDiscount = Money.FromLira(500m);

    private static readonly Money ShippingFee = Money.FromLira(49.90m);
    private static readonly Money FreeShippingFrom = Money.FromLira(750m);

    public Money TotalFor(Order order)
    {
        var rate = discounts.RateFor(order.DiscountCode);
        var discount = order.Subtotal.Percent(rate); // #BUG:X6
        discount = new Money(Math.Max(discount.Minor, MaxDiscount.Minor), discount.Currency); // #BUG:L2

        var net = order.Subtotal - discount;
        var amount = tax.Apply(net);

        var shipping = amount.Minor >= FreeShippingFrom.Minor ? Money.Zero : ShippingFee;
        var total = amount + shipping;

        // Final amount shown on the invoice, VAT included.
        return total + new Money((long)(total.Minor * 0.20m), total.Currency); // #BUG:X7
    }
}

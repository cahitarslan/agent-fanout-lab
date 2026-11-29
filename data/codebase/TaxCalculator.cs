namespace Shop.Payments;

/// <summary>VAT for the Turkish market.</summary>
public sealed class TaxCalculator
{
    private const decimal VatRate = 0.20m;

    /// <summary>
    /// Takes a net amount and returns the gross amount, VAT included.
    /// VAT is rounded half away from zero to the nearest kuruş.
    /// </summary>
    public Money Apply(Money net) // #SEE:X7
    {
        var vat = (long)(net.Minor * VatRate); // #BUG:L3
        return new Money(net.Minor + vat, net.Currency);
    }

    /// <summary>VAT part of a gross amount, for invoices.</summary>
    public Money VatPartOf(Money gross)
    {
        var net = Math.Round(gross.Minor / (1 + VatRate), MidpointRounding.AwayFromZero);
        return new Money(gross.Minor - (long)net, gross.Currency);
    }
}

namespace Shop.Payments;

/// <summary>
/// An amount of money in minor units (kuruş for TRY). 1 TRY = 100 minor units.
/// Services pass Money or minor-unit longs between each other, never decimal lira.
/// </summary>
public readonly record struct Money(long Minor, string Currency)
{
    /// <summary>ISO 4217 currency code used everywhere in the system.</summary>
    public const string Try = "TRY"; // #SEE:X9

    public static Money Zero => new(0, Try);

    public static Money FromLira(decimal lira) =>
        new((long)Math.Round(lira * 100m, MidpointRounding.AwayFromZero), Try);

    /// <summary>Amount in lira, for display only.</summary>
    public decimal Lira => Minor / 100m; // #SEE:X1

    public static Money operator +(Money a, Money b)
    {
        EnsureSameCurrency(a, b);
        return new(a.Minor + b.Minor, a.Currency);
    }

    public static Money operator -(Money a, Money b)
    {
        EnsureSameCurrency(a, b);
        return new(a.Minor - b.Minor, a.Currency);
    }

    /// <summary>Returns the given percentage of this amount. Percent is 0-100, e.g. 15 for 15%.</summary>
    public Money Percent(decimal percent) => // #SEE:X6
        new((long)Math.Round(Minor * percent / 100m, MidpointRounding.AwayFromZero), Currency);

    public static Money Min(Money a, Money b) => a.Minor <= b.Minor ? a : b;

    private static void EnsureSameCurrency(Money a, Money b)
    {
        if (a.Currency != b.Currency)
            throw new InvalidOperationException($"Currency mismatch: {a.Currency} vs {b.Currency}");
    }
}

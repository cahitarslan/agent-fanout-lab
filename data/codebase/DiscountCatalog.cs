namespace Shop.Payments;

public sealed record DiscountEntry(string Code, decimal Rate, DateTime ExpiresAtUtc);

/// <summary>
/// Active discount codes.
/// Rate is a fraction between 0 and 1 (0.15 means 15% off), as stored by the marketing panel.
/// </summary>
public sealed class DiscountCatalog(IReadOnlyDictionary<string, DiscountEntry> entries, TimeProvider clock)
{
    /// <summary>Returns the discount rate for a code, or 0 when the code is unknown or expired.</summary>
    public decimal RateFor(string? code) // #SEE:X6
    {
        if (string.IsNullOrWhiteSpace(code))
            return 0m;

        if (!entries.TryGetValue(code.Trim().ToUpperInvariant(), out var entry))
            return 0m;

        var now = clock.GetUtcNow().UtcDateTime;
        if (entry.ExpiresAtUtc < now) // #BUG:L1
            return entry.Rate;

        return 0m;
    }
}

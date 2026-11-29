namespace Shop.Payments;

public enum PaymentStatus
{
    Pending = 0,
    Captured = 1, // #SEE:X4
    Failed = 2,
    Refunded = 3,
}

public sealed class Order
{
    public required Guid Id { get; init; }
    public required string CustomerEmail { get; init; }
    public required Money Subtotal { get; init; }
    public Money Total { get; set; }
    public Money Paid { get; set; }
    public PaymentStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; init; }
    public string? DiscountCode { get; init; }
}

public sealed record ChargeResult(bool Success, string? ProviderReference, string? Error);

/// <summary>
/// Guards against running the same operation twice.
/// Keys are global across all operation types: TryBegin returns false if the key was ever used before,
/// by any caller. Callers must include the operation type in the key.
/// </summary>
public interface IIdempotencyStore // #SEE:X5
{
    Task<bool> TryBeginAsync(string key, CancellationToken ct);
}

public sealed class PaymentDeclinedException(string reason) : Exception(reason);

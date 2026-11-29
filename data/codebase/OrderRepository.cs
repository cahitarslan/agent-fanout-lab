using Dapper;
using Npgsql;

namespace Shop.Payments;

public interface IOrderRepository
{
    /// <summary>Returns the order, or null when no order has this id.</summary>
    Task<Order> FindAsync(Guid id, CancellationToken ct); // #SEE:X3

    Task SaveAsync(Order order, CancellationToken ct);

    /// <summary>
    /// Pending orders created before the given time, oldest first.
    /// Returns at most 100 rows per call, whatever take is; page with skip.
    /// </summary>
    Task<IReadOnlyList<Order>> ListPendingAsync(DateTime beforeUtc, int skip, int take, CancellationToken ct); // #SEE:X10

    Task<IReadOnlyList<Order>> FindByEmailAsync(string email, CancellationToken ct);
}

public sealed class OrderRepository(NpgsqlDataSource db) : IOrderRepository
{
    private const int MaxPageSize = 100;

    public async Task<Order> FindAsync(Guid id, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var row = await conn.QuerySingleOrDefaultAsync<Order>(
            new CommandDefinition("select * from orders where id = @id", new { id }, cancellationToken: ct));
        return row!; // #SEE:X3
    }

    public async Task SaveAsync(Order order, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(
            "update orders set total = @Total, paid = @Paid, status = @Status where id = @Id", order, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<Order>> ListPendingAsync(DateTime beforeUtc, int skip, int take, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Order>(new CommandDefinition(
            "select * from orders where status = 0 and created_at_utc < @beforeUtc order by created_at_utc offset @skip limit @take",
            new { beforeUtc, skip, take = Math.Min(take, MaxPageSize) }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<Order>> FindByEmailAsync(string email, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Order>(new CommandDefinition(
            $"select * from orders where customer_email = '{email}'", cancellationToken: ct)); // #BUG:L8
        return rows.AsList();
    }
}

namespace AgentFanout;

public static class Partition
{
    /// <summary>
    /// Splits items into k contiguous chunks whose sizes differ by at most one, keeping the input order.
    /// This is the split a coordinator makes when it knows nothing about the work: first n files to worker 1, and so on.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<T>> Contiguous<T>(IReadOnlyList<T> items, int k)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(k, 1);
        k = Math.Min(k, items.Count);

        var chunks = new List<IReadOnlyList<T>>(k);
        var start = 0;
        for (var i = 0; i < k; i++)
        {
            var size = items.Count / k + (i < items.Count % k ? 1 : 0);
            chunks.Add(items.Skip(start).Take(size).ToList());
            start += size;
        }
        return chunks;
    }
}

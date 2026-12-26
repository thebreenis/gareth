namespace Gareth.Domain.Inventories;

public sealed class Balances(IEnumerable<Balance> balances, int limit)
{
    public const int ItemLimit = 99_999;

    public const int PointLimit = 999_999_999;

    public const long LucrePointId = 401010001;

    private readonly Dictionary<long, int> _quantities = balances.ToDictionary(balance => balance.MasterId, balance => balance.Quantity);

    public IReadOnlyList<Balance> All =>
        [.. _quantities.Where(entry => entry.Value > 0).Select(entry => new Balance(entry.Key, entry.Value))];

    public Balance Of(long masterId) => new(masterId, _quantities.GetValueOrDefault(masterId));

    internal void Set(long masterId, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quantity, limit);

        if (quantity == 0)
        {
            _quantities.Remove(masterId);
        }
        else
        {
            _quantities[masterId] = quantity;
        }
    }

    internal IReadOnlyList<Balance> Receive(IEnumerable<Balance> received)
    {
        var totals = TotalsOf(received);
        foreach (var (masterId, quantity) in totals)
        {
            _quantities[masterId] = (int)Math.Min(limit, Of(masterId).Quantity + quantity);
        }

        return [.. totals.Keys.Select(Of)];
    }

    internal IReadOnlyList<Balance> Use(IEnumerable<Balance> used)
    {
        var totals = TotalsOf(used);
        foreach (var (masterId, quantity) in totals)
        {
            _quantities[masterId] = (int)Math.Max(0, Of(masterId).Quantity - quantity);
        }

        return [.. totals.Keys.Select(Of)];
    }

    internal bool Covers(IEnumerable<Balance> spent) => Covers(TotalsOf(spent));

    internal bool TrySpend(IEnumerable<Balance> spent)
    {
        var totals = TotalsOf(spent);
        if (!Covers(totals))
        {
            return false;
        }

        foreach (var (masterId, quantity) in totals)
        {
            _quantities[masterId] = (int)(Of(masterId).Quantity - quantity);
        }

        return true;
    }

    private bool Covers(Dictionary<long, long> totals) => totals.All(total => total.Value <= Of(total.Key).Quantity);

    private static Dictionary<long, long> TotalsOf(IEnumerable<Balance> balances) =>
        balances
            .Where(balance => balance.Quantity > 0)
            .GroupBy(balance => balance.MasterId)
            .ToDictionary(group => group.Key, group => group.Sum(balance => (long)balance.Quantity));
}

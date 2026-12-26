namespace Gareth.Application.Operations;

public sealed record AccountBalanceUpdate(AccountBalanceOverview Balance, bool Stale, bool Changed);

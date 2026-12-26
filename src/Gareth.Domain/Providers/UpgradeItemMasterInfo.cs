using Gareth.Domain.SharedKernel;

namespace Gareth.Domain.Providers;

public sealed record UpgradeItemMasterInfo(
    long MasterItemId,
    string Name,
    string Category,
    int MaxLimit,
    ReleaseWindow Release);

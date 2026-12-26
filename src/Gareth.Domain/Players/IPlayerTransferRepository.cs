using Gareth.Domain.SharedKernel;

namespace Gareth.Domain.Players;

public interface IPlayerTransferRepository
{
    Task<PlayerTransferSnapshot?> ExportAsync(AccountNumber number);

    Task<PlayerTransferImportResult?> ImportAsync(AccountNumber target, string playerJson, string? playerName, long expectedVersion);
}

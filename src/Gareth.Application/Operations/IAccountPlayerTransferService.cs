using Gareth.Domain.Players;
using Gareth.Shared;

namespace Gareth.Application.Operations;

public interface IAccountPlayerTransferService
{
    Task<PlayerTransferPackage?> ExportAsync(UserId userId);

    Task<AccountPlayerImportSummary?> ImportAsync(UserId targetUserId, AccountPlayerImportRequest request);
}

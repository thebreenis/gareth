using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using Gareth.Domain.Players;
using Gareth.Domain.SharedKernel;
using Gareth.Shared;

namespace Gareth.Application.Operations;

internal sealed class AccountPlayerTransferService(IPlayerTransferRepository transfers) : IAccountPlayerTransferService
{
    public const int CurrentFormatVersion = 1;
    public const int MaxPlayerJsonBytes = 20 * 1024 * 1024;

    public async Task<PlayerTransferPackage?> ExportAsync(UserId userId)
    {
        if (await transfers.ExportAsync(userId.AccountNumber) is not { } snapshot)
        {
            return null;
        }

        if (Encoding.UTF8.GetByteCount(snapshot.PlayerJson) > MaxPlayerJsonBytes)
        {
            throw Invalid("The player's save is too large for a transfer file.");
        }

        using var document = JsonDocument.Parse(snapshot.PlayerJson);
        var player = document.RootElement.Clone();
        return new PlayerTransferPackage(CurrentFormatVersion, userId.Value, snapshot.Name, player)
        {
            Sha256 = ChecksumOf(player),
        };
    }

    public async Task<AccountPlayerImportSummary?> ImportAsync(UserId targetUserId, AccountPlayerImportRequest request)
    {
        var package = request.Package;
        if (request.ExpectedTargetVersion < 0 || package is null ||
            package.FormatVersion != CurrentFormatVersion || UserId.From(package.SourceUserId) is null ||
            package.Player.ValueKind != JsonValueKind.Object)
        {
            throw Invalid("Expected a Gareth player transfer file with format version 1 and a nonnegative target version.");
        }

        var playerJson = package.Player.GetRawText();
        if (Encoding.UTF8.GetByteCount(playerJson) > MaxPlayerJsonBytes)
        {
            throw Invalid("The player's save is too large for a transfer file.");
        }

        if (!string.Equals(package.Sha256, ChecksumOf(package.Player), StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid("The transfer file's player checksum does not match its contents.");
        }

        var imported = await transfers.ImportAsync(
            targetUserId.AccountNumber, playerJson, package.PlayerName, request.ExpectedTargetVersion);
        return imported is null
            ? null
            : new AccountPlayerImportSummary(targetUserId.Value, imported.Name, imported.Version);
    }

    private static GameException Invalid(string details) => new(GameErrorType.AccountTransferInvalid, details);

    private static string ChecksumOf(JsonElement player) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(player)));
}

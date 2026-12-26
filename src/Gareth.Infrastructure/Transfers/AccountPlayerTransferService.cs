using System.Text.Json;
using System.Text.Json.Serialization;
using Gareth.Domain.Players;
using Gareth.Domain.SharedKernel;
using Gareth.Infrastructure.Providers.Database;
using Gareth.Infrastructure.Providers.Database.DataModels;

namespace Gareth.Infrastructure.Transfers;

internal sealed class AccountPlayerTransferService(IGameDatabaseProvider database) : IPlayerTransferRepository
{
    private static readonly JsonSerializerOptions PlayerJsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
    };

    public async Task<PlayerTransferSnapshot?> ExportAsync(AccountNumber accountNumber)
    {
        var number = accountNumber.Value;
        if (await database.GetAccountByNumberAsync(number) is null ||
            await database.GetPlayerByNumberAsync(number) is not { } player)
        {
            return null;
        }

        var portable = Portable(player);
        return new PlayerTransferSnapshot(player.Name, JsonSerializer.Serialize(portable, PlayerJsonOptions));
    }

    public async Task<PlayerTransferImportResult?> ImportAsync(
        AccountNumber targetNumber, string playerJson, string? playerName, long expectedVersion)
    {
        var imported = Parse(playerJson, playerName);
        var number = targetNumber.Value;
        if (await database.GetAccountByNumberAsync(number) is null ||
            await database.GetPlayerByNumberAsync(number) is not { } target)
        {
            return null;
        }

        if (target.Version != expectedVersion)
        {
            throw new GameException(GameErrorType.AccountTransferChanged);
        }

        var replacement = Portable(imported) with
        {
            Number = number,
            Version = target.Version + 1,
        };
        if (await database.ReplacePlayerIfVersionAsync(replacement, target.Version) != PlayerSave.Saved)
        {
            throw new GameException(GameErrorType.AccountTransferChanged);
        }

        return new PlayerTransferImportResult(
            string.IsNullOrWhiteSpace(replacement.Name) ? null : replacement.Name, replacement.Version);
    }

    private static PlayerDataModel Parse(string playerJson, string? playerName)
    {
        PlayerDataModel imported;
        try
        {
            imported = JsonSerializer.Deserialize<PlayerDataModel>(playerJson, PlayerJsonOptions)
                ?? throw Invalid("The transfer file has no player save.");
        }
        catch (JsonException exception)
        {
            throw Invalid($"The player save does not match this version of Gareth: {exception.Message}");
        }

        if (imported.Number != 0 || imported.Version != 0 ||
            !string.Equals(imported.Name, playerName, StringComparison.Ordinal))
        {
            throw Invalid("The transfer file's player identity does not match its header.");
        }

        return imported;
    }

    private static PlayerDataModel Portable(PlayerDataModel player) => player with
    {
        Number = 0,
        Version = 0,
        InvitedBy = 0,
        HelperUses = [],
        QuestBattle = null,
        LastPaidQuestDrops = null,
        Rankings = [.. player.Rankings.Select(ranking => ranking with { ReportedUserIds = [] })],
    };

    private static GameException Invalid(string details) => new(GameErrorType.AccountTransferInvalid, details);
}

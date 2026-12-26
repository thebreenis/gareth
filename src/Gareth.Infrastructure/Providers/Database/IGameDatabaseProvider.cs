using Gareth.Infrastructure.Providers.Database.DataModels;

namespace Gareth.Infrastructure.Providers.Database;

internal interface IGameDatabaseProvider
{
    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task<long> NextAccountNumberAsync();

    Task SetAccountNumberFloorAsync(long number);

    Task InsertAccountAsync(AccountDataModel account);

    Task MoveAccountAsync(long from, AccountDataModel account);

    Task<AccountDataModel?> GetAccountByUuidAsync(string uuid);

    Task<AccountDataModel?> GetAccountByNumberAsync(long number);

    Task<List<AccountDataModel>> ListAccountsAsync();

    Task<int> CountAccountsAsync();

    Task ReplaceAccountAsync(AccountDataModel account);

    Task<DataTransferDataModel?> GetDataTransferByNumberAsync(long number);

    Task<DataTransferDataModel?> GetDataTransferByCodeAsync(string code);

    Task<DataTransferDataModel?> GetDataTransferByTokenAsync(string token);

    Task SaveDataTransferAsync(DataTransferDataModel transfer);

    Task DeleteDataTransferAsync(long number);

    Task<bool> InsertPlayerIfAbsentAsync(PlayerDataModel player);

    Task<PlayerSave> UpdatePlayerAsync(PlayerDataModel player);

    Task<PlayerSave> ReplacePlayerIfVersionAsync(PlayerDataModel player, long expectedVersion);

    Task<PlayerDataModel?> GetPlayerByNumberAsync(long number);

    Task<List<PlayerDataModel>> ListPlayerNamesAsync();

    Task<List<PlayerDataModel>> ListRankedPlayersAsync(long masterEventId);

    Task<List<PlayerDataModel>> ListInviteesAsync(long inviter);

    Task<List<PlayerDataModel>> ListPlayerCardsAsync(IReadOnlyCollection<long> numbers);

    Task<List<PlayerDataModel>> ListSuggestedPlayerCardsAsync(IReadOnlyCollection<long> excluded, int? nearRank, int limit);

    Task<List<PlayerDataModel>> ListFriendHelpersAsync(IReadOnlyCollection<long> numbers);

    Task<PlayerDataModel?> GetHelperUsesAsync(long number);

    Task<List<FriendshipDataModel>> ListFriendshipsAsync(long number);

    Task<bool> InsertFriendshipAsync(FriendshipDataModel friendship);

    Task<bool> ApproveFriendshipAsync(string id, long approvedAt);

    Task<bool> DeleteFriendshipAsync(string id);

    Task DeleteFriendshipsOfAsync(long number);

    Task<bool> InsertCoopRoomAsync(CoopRoomDataModel room);

    Task<CoopRoomDataModel?> GetCoopRoomAsync(string id);

    Task<CoopRoomDataModel?> GetCoopRoomByNumberAsync(int number);

    Task<List<CoopRoomDataModel>> ListOpenCoopRoomsAsync(long? masterQuestChapterId, long checkedInSince, int limit);

    Task ReplaceCoopRoomAsync(CoopRoomDataModel room);

    Task CloseCoopRoomsHostedByAsync(long host);

    Task DeleteCoopRoomsCheckedInBeforeAsync(long checkedInBefore);

    Task<CalendarDataModel?> GetCalendarAsync();

    Task SaveCalendarAsync(CalendarDataModel calendar);
}

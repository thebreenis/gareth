using System.ComponentModel;

namespace Gareth.Domain.SharedKernel;

public enum GameErrorType
{
    [Description("The device public key is missing. Initialize must send the device's RSA public key as the token.")]
    DevicePublicKeyMissing,

    [Description("The device public key cannot be read. It must be an RSA public key in PEM form.")]
    DevicePublicKeyInvalid,

    [Description("The request is not signed with the device key of the account it names.")]
    SignatureInvalid,

    [Description("The request is too old, or its clock is wrong. Go back to the title screen to set the game's clock again.")]
    RequestExpired,

    [Description("The request was already received. Each request is accepted once.")]
    RequestRepeated,

    [Description("The game's date has changed. Go back to the title screen to take the new date.")]
    GameDateChanged,

    [Description("The game date must be a date in the last hundred years, and not in the future.")]
    GameDateOutOfRange,

    [Description("The request does not name an account. The OAuth header must carry xoauth_requestor_id.")]
    RequestorMissing,

    [Description("No account matches the supplied identity.")]
    AccountNotFound,

    [Description("The supplied x_uid is invalid. It must be a decimal account id.")]
    XUidInvalid,

    [Description("The supplied x_uid belongs to another account than the one that signed the request.")]
    XUidNotOwned,

    [Description("The supplied player id is invalid. It must be a decimal user id.")]
    PlayerIdInvalid,

    [Description("No player has the supplied user id. A device enrolls its player with client/id first.")]
    PlayerNotFound,

    [Description("No MasterLottery row matches the supplied lottery id.")]
    LotteryNotFound,

    [Description("The import must name an account number, a uuid and the device's public key.")]
    ImportInvalid,

    [Description("The lottery has reached its draw limit for this player.")]
    LotteryLimitReached,

    [Description("The tutorial lottery cannot grant this character: it is not in the tutorial pool, or a different character was already confirmed.")]
    TutorialLotteryInvalid,

    [Description("The player does not have this character.")]
    CharacterNotFound,

    [Description("The player does not have this piece of equipment.")]
    EquipmentNotFound,

    [Description("This piece of equipment is already at its highest level.")]
    EquipmentLevelAtMaximum,

    [Description("This piece of equipment cannot be reset.")]
    EquipmentResetUnavailable,

    [Description("The piece of equipment is locked. Unlock it before selling it.")]
    EquipmentLocked,

    [Description("A character wears this piece of equipment. Take it off before selling it.")]
    EquipmentWorn,

    [Description("An upgrade needs upgrade stones, and at least one of each kind it names.")]
    UpgradeStonesInvalid,

    [Description("The player does not have enough of these items.")]
    ItemsInsufficient,

    [Description("This item cannot be sold.")]
    ItemNotSellable,

    [Description("The player does not have enough lucre.")]
    LucreInsufficient,

    [Description("The player does not have enough stamina.")]
    StaminaInsufficient,

    [Description("Stamina cannot be refilled this way now.")]
    StaminaRecoveryInvalid,

    [Description("The player does not have enough gems.")]
    GemsInsufficient,

    [Description("This panel is not on the character's mana board.")]
    ManaBoardPanelInvalid,

    [Description("The character cannot unlock this panel yet. It needs a higher level or rarity, or the panel before it.")]
    ManaBoardPanelUnavailable,

    [Description("The player does not have enough of these points.")]
    PointsInsufficient,

    [Description("This exchange is not valid.")]
    ExchangeInvalid,

    [Description("This exchange is sold out.")]
    ExchangeLimitReached,

    [Description("This exchange is not open yet.")]
    ExchangeLocked,

    [Description("This server cannot give this reward yet.")]
    RewardNotSupported,

    [Description("This box cannot be extended.")]
    PossessionExtendInvalid,

    [Description("This box cannot be extended any further.")]
    PossessionExtendLimitReached,

    [Description("This gift cannot be received.")]
    GiftNotFound,

    [Description("These items cannot be used on this character.")]
    CharacterRefineInvalid,

    [Description("This character cannot take any more of this serum.")]
    CharacterStatusLimitReached,

    [Description("This character cannot use this weapon.")]
    CharacterWeaponInvalid,

    [Description("The player has no battle in progress.")]
    QuestNotInProgress,

    [Description("This battle cannot be continued any more.")]
    QuestContinueUnavailable,

    [Description("The character is locked. Unlock it first.")]
    CharacterLocked,

    [Description("The character is in a party. Take it out of every party first.")]
    CharacterInParty,

    [Description("This character cannot be sold or used up.")]
    CharacterNotRemovable,

    [Description("These characters cannot be used this way.")]
    CharacterMaterialsInvalid,

    [Description("This character is already at its highest limit break.")]
    CharacterLimitBreakAtMaximum,

    [Description("This character cannot be evolved now.")]
    CharacterEvolveUnavailable,

    [Description("This character cannot be awakened now.")]
    CharacterAwakeUnavailable,

    [Description("Too many characters were chosen at once.")]
    CharacterSelectionTooLarge,

    [Description("The player does not have this memory gem.")]
    MemoryGemNotFound,

    [Description("This memory gem is already at its highest level.")]
    MemoryGemLevelAtMaximum,

    [Description("A refine needs memory gem exp items, and at least one of each kind it names.")]
    MemoryGemExpItemsInvalid,

    [Description("This memory gem cannot be limit broken with these memory gems.")]
    MemoryGemMaterialsInvalid,

    [Description("This memory gem is already at its highest limit break.")]
    MemoryGemLimitBreakAtMaximum,

    [Description("The memory gem is locked. Unlock it first.")]
    MemoryGemLocked,

    [Description("A character wears this memory gem. Take it off first.")]
    MemoryGemWorn,

    [Description("Too many memory gems were chosen at once.")]
    MemoryGemSelectionTooLarge,

    [Description("This bingo sheet does not exist.")]
    BingoSheetNotFound,

    [Description("The server does not have the game data for this. Data built by an older version of Gareth has to be updated.")]
    MasterDataMissing,

    [Description("The player was changed by another request. Try again.")]
    PlayerChangedConcurrently,

    [Description("An account balance must be a whole number from zero to 999,999,999.")]
    AccountBalanceInvalid,

    [Description("This account balance changed since it was displayed. Reload the account and try again.")]
    AccountBalanceChanged,

    [Description("This player transfer file is invalid or incompatible with this version of Gareth.")]
    AccountTransferInvalid,

    [Description("This player's save changed since the import was prepared. Reload the account and try again.")]
    AccountTransferChanged,

    [Description("This party does not exist.")]
    PartyNotFound,

    [Description("This abyss does not exist or is not open.")]
    AbyssNotFound,

    [Description("No tries are left for this abyss today.")]
    AbyssNoChallengeLeft,

    [Description("No more tries can be bought for this abyss today.")]
    AbyssRecoveryLimit,

    [Description("No tries are left for this quest until it resets.")]
    EpisodeNoTriesLeft,

    [Description("This event does not exist.")]
    EventNotFound,

    [Description("This event is not open.")]
    EventClosed,

    [Description("No whole number of weeks back opens this event today. It has not started yet, or it lasts less than a week and today's weekday is not in it.")]
    EventCannotOpen,

    [Description("This player was already reported in this event.")]
    RankingReportRepeated,

    [Description("No player has this user id.")]
    ProfileNotFound,

    [Description("This serial code does not exist. Gareth has no serial codes.")]
    SerialCodeNotFound,

    [Description("Tries for this quest cannot be bought. No quest in the game data sells them.")]
    EpisodeTriesNotForSale,

    [Description("This quest cannot be unlocked with items. No quest in the game data is unlocked this way.")]
    EpisodeUnlockUnavailable,

    [Description("The transfer password is empty.")]
    TransferPasswordInvalid,

    [Description("This account has no transfer code. Issue one before setting its password.")]
    TransferCodeNotIssued,

    [Description("No account has this transfer code.")]
    TransferCodeNotFound,

    [Description("This transfer code has no password yet. Set one on the old device first.")]
    TransferPasswordMissing,

    [Description("The transfer password does not match.")]
    TransferPasswordWrong,

    [Description("This transfer code is locked after too many wrong passwords. Issue a new code on the old device.")]
    TransferLocked,

    [Description("No data transfer to this player has been verified recently.")]
    TransferNotVerified,

    [Description("The transfer token does not match a verified transfer code.")]
    TransferTokenInvalid,

    [Description("The transfer was verified too long ago. Enter the code again.")]
    TransferExpired,

    [Description("No other player has this user id, or they are not a friend.")]
    FriendPlayerNotFound,

    [Description("No friend application with this id is waiting for this player.")]
    FriendApplicationNotFound,

    [Description("These players are already friends, or an application between them is waiting.")]
    FriendApplicationDuplicated,

    [Description("This player has as many friends as their rank allows.")]
    FriendListFull,

    [Description("This player has sent as many friend applications as can wait at once.")]
    FriendApplicationsFull,

    [Description("The other player has as many friend applications to answer as can wait at once.")]
    FriendTargetApplicationsFull,

    [Description("The other player has as many friends as their rank allows.")]
    FriendTargetListFull,

    [Description("The usage log page is invalid. The offset must be 0 or more and the limit 1 or more.")]
    PaymentHistoryPageInvalid,

    [Description("Co-op is off on this server, or this quest can't be played in co-op.")]
    CoopUnavailable,

    [Description("No open co-op room has this number.")]
    CoopRoomNotFound,

    [Description("This co-op room has already started its battle.")]
    CoopRoomNotOpen,

    [Description("The host removed this player from the co-op room.")]
    CoopRoomKicked,

    [Description("This co-op room no longer exists.")]
    CoopRoomGone,

    [Description("This co-op room is full.")]
    CoopRoomFull,

    [Description("This co-op room is only for players who have cleared its quest.")]
    CoopRoomNeedsClear,

    [Description("Only the host can change a co-op room.")]
    CoopRoomNotHost,

    [Description("No invite campaign is open, or the player started playing before it began.")]
    InviteClosed,

    [Description("No player has this invite code.")]
    InviteCodeNotFound,

    [Description("A player can't enter their own invite code.")]
    InviteOwnCode,

    [Description("The player has already entered an invite code.")]
    InviteAlreadyEntered,

    [Description("This harvest trader-point item is not in the game's catalog.")]
    TraderPointItemNotFound,

    [Description("Trader points must be a whole number within this harvest's limit.")]
    TraderPointBalanceInvalid,

    [Description("This upgrade item is not in the editable item catalog.")]
    UpgradeItemNotFound,

    [Description("The upgrade item balance must be a whole number within this item's stack limit.")]
    UpgradeItemBalanceInvalid,

    [Description("The notice is invalid.")]
    NoticeInvalid,
}

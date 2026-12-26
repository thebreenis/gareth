using Gareth.Application.Abysses;
using Gareth.Application.Calendars;
using Gareth.Application.Characters;
using Gareth.Application.Coop;
using Gareth.Application.Equipments;
using Gareth.Application.Exchanges;
using Gareth.Application.Friends;
using Gareth.Application.Gifts;
using Gareth.Application.Identity;
using Gareth.Application.Inventories;
using Gareth.Application.Invites;
using Gareth.Application.LoginBonuses;
using Gareth.Application.Lotteries;
using Gareth.Application.ManaBoards;
using Gareth.Application.MemoryGems;
using Gareth.Application.Missions;
using Gareth.Application.Notices;
using Gareth.Application.Operations;
using Gareth.Application.Parties;
using Gareth.Application.Players;
using Gareth.Application.Quests;
using Gareth.Application.Rankings;
using Gareth.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Gareth.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services
            .AddDomain()
            .AddTransient<IIdentityService, IdentityService>()
            .AddTransient<IDataTransferService, DataTransferService>()
            .AddTransient<ICalendarService, CalendarService>()
            .AddTransient<IPlayerChanges, PlayerChanges>()
            .AddTransient<IPlayerService, PlayerService>()
            .AddTransient<IQuestService, QuestService>()
            .AddTransient<IEquipmentService, EquipmentService>()
            .AddTransient<IMemoryGemService, MemoryGemService>()
            .AddTransient<IItemService, ItemService>()
            .AddTransient<IManaBoardService, ManaBoardService>()
            .AddTransient<ILotteryService, LotteryService>()
            .AddTransient<IExchangeService, ExchangeService>()
            .AddTransient<IGiftService, GiftService>()
            .AddTransient<ICharacterService, CharacterService>()
            .AddTransient<ILoginBonusService, LoginBonusService>()
            .AddTransient<IMissionService, MissionService>()
            .AddTransient<IPartyService, PartyService>()
            .AddTransient<IFriendService, FriendService>()
            .AddTransient<ICoopService, CoopService>()
            .AddTransient<IAbyssService, AbyssService>()
            .AddTransient<IRankingService, RankingService>()
            .AddTransient<IInviteService, InviteService>()
            .AddTransient<IAccountOverviewService, AccountOverviewService>()
            .AddTransient<IAccountBalanceService, AccountBalanceService>()
            .AddTransient<IAccountPlayerTransferService, AccountPlayerTransferService>()
            .AddTransient<IRequestLogService, RequestLogService>()
            .AddTransient<INoticeService, NoticeService>();
}

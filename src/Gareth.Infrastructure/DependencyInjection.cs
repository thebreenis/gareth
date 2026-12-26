using Gareth.Domain.Coop;
using Gareth.Domain.Friends;
using Gareth.Domain.Identity;
using Gareth.Domain.Operations;
using Gareth.Domain.Players;
using Gareth.Domain.Notices;
using Gareth.Domain.Providers;
using Gareth.Infrastructure.Calendars;
using Gareth.Infrastructure.Providers.Cdn;
using Gareth.Infrastructure.Providers.Database;
using Gareth.Infrastructure.Providers.MasterData;
using Gareth.Infrastructure.Providers.Random;
using Gareth.Infrastructure.Providers.ReceivedRequests;
using Gareth.Infrastructure.Providers.RequestLog;
using Gareth.Infrastructure.Providers.Signing;
using Gareth.Infrastructure.Notices;
using Gareth.Infrastructure.Repositories;
using Gareth.Infrastructure.Settings;
using Gareth.Infrastructure.Transfers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Gareth.Infrastructure;

public static class DependencyInjection
{
    public const int RequestLogCapacity = 500;

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services
            .AddSettings<DatabaseOptions, DatabaseOptionsValidator>(DatabaseOptions.Section)
            .AddSettings<MasterDataOptions, MasterDataOptionsValidator>(MasterDataOptions.Section)
            .AddSettings<SigningOptions, SigningOptionsValidator>(SigningOptions.Section);

        services
            .AddTransient<IDeviceAccountRepository, DeviceAccountRepository>()
            .AddTransient<IDataTransferRepository, DataTransferRepository>()
            .AddTransient<IFriendshipRepository, FriendshipRepository>()
            .AddTransient<ICoopRoomRepository, CoopRoomRepository>()
            .AddTransient<IPlayerRepository, PlayerRepository>()
            .AddTransient<IRequestLogRepository, RequestLogRepository>();

        services.AddTransient<IPlayerTransferRepository, AccountPlayerTransferService>();

        services.AddSingleton<IGameDatabaseProvider>(provider => new MongoGameDatabaseProvider(
            provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));
        services.AddSingleton<INoticeRepository>(provider => new MongoNoticeStore(
            provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));
        services.AddHostedService<DatabaseInitializer>();

        services.AddSingleton(provider => new MongoReceivedRequestProvider(
            provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));
        services.AddSingleton<IReceivedRequestProvider>(provider => provider.GetRequiredService<MongoReceivedRequestProvider>());
        services.AddHostedService<ReceivedRequestsInitializer>();
        services.AddSingleton<IRandomProvider, RandomProvider>();
        services.AddSingleton<ICdnFileProvider, CdnFileProvider>();
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<MasterDataOptions>>().Value;
            return new MasterDataCache(options with
            {
                Directory = ContentPaths.Resolve(provider.GetRequiredService<IHostEnvironment>(), options.Directory),
            });
        });
        services.AddSingleton<ServerCalendarProvider>();
        services.AddSingleton<IServerCalendarProvider>(provider => provider.GetRequiredService<ServerCalendarProvider>());
        services.AddHostedService<ServerCalendarLoader>();
        services.AddTransient(provider => provider.GetRequiredService<MasterDataCache>()
            .For(provider.GetRequiredService<IServerCalendarProvider>().Calendar.Current));
        services.AddHostedService<MasterDataLoader>();

        services.AddSingleton<IRequestLogProvider>(_ => new InMemoryRequestLogProvider(RequestLogCapacity));

        services.AddSingleton<IResponseSigningProvider>(provider => RsaResponseSigningProvider.FromPemFile(
            ContentPaths.Resolve(
                provider.GetRequiredService<IHostEnvironment>(),
                provider.GetRequiredService<IOptions<SigningOptions>>().Value.PrivateKeyPath)));
        services.AddHostedService<ResponseSigningKeyLoader>();

        return services;
    }
}

using Euterpe.Core.Audio.Codecs;
using Euterpe.Core.Http;
using Euterpe.Core.Http.Handlers;
using Euterpe.Core.Http.Listeners;
using Euterpe.Core.Http.Resilience;
using NLog.Extensions.Logging;
using Refit;
using SoundFlow.Abstracts;
using SoundFlow.Backends.MiniAudio;

namespace Euterpe.Core.Extensions;

public static class CoreServiceExtensions
{
    extension(IServiceCollection services)
    {
        public void RegisterLogger()
        {
            var liveLogTarget = new LiveLogTarget();
            var configuration = AppLoggingConfiguration.Create(liveLogTarget);

            services.AddSingleton(liveLogTarget);
            services.AddLogging(x =>
            {
                x.ClearProviders();
                x.SetMinimumLevel(AppLoggingConfiguration.MinimumMicrosoftLogLevel);
                x.AddNLog(configuration);
            });
        }

        public void RegisterHttpClients()
        {
            services.AddTransient<XRequestIdHandler>();
            services.AddTransient<AuthHeaderHandler>();
            services.AddTransient<LoggingHandler>();
            services.AddTransient<ServerErrorHandler>();
            services.AddTransient<TokenQueryHandler>();

            services.AddSingleton<ServerErrorNotifier>();

            services.AddSingleton<Func<DownloadService>>(sp =>
            {
                var handler = sp.GetRequiredService<TokenQueryHandler>();
                handler.InnerHandler = HappyEyeballs.CreateHandler();

                return () => new DownloadService(new DownloadConfiguration
                {
                    ChunkCount = 8,
                    MaxTryAgainOnFailure = 4,
                    ParallelDownload = true,
                    BlockTimeout = 3000,
                    CustomHttpMessageHandlerFactory = () => handler
                });
            });

            services.ConfigureHttpClientDefaults(builder =>
            {
                builder.UseSocketsHttpHandler(static (handler, _) => handler.ConnectCallback = HappyEyeballs.ConnectAsync);
                builder.AddHttpMessageHandler<LoggingHandler>();
                builder.AddHttpMessageHandler<ServerErrorHandler>();
            });
            services.AddHttpClient();
            services.AddHttpClient<EuterpeDownloadClient>().AddHttpMessageHandler<TokenQueryHandler>();

            services.AddEuterpeRefitClient<IEuterpeAccountClient>(nameof(EuterpeApi.Account), EuterpeApi.Account.BasePath, true)
                .AddStandardResilienceHandler(HttpResiliencePolicies.ConfigureApi);
            services.AddEuterpeRefitClient<IEuterpeAuthClient>(nameof(EuterpeApi.Auth), EuterpeApi.Auth.BasePath)
                .AddStandardResilienceHandler(HttpResiliencePolicies.ConfigureApi);
            services.AddEuterpeRefitClient<IEuterpeChartClient>(nameof(EuterpeApi.Charts), EuterpeApi.Charts.BasePath, true)
                .AddStandardResilienceHandler(HttpResiliencePolicies.ConfigureApi);
            services.AddEuterpeRefitClient<IEuterpeCreditsClient>(nameof(EuterpeApi.Public), EuterpeApi.Public.BasePath)
                .AddStandardResilienceHandler(HttpResiliencePolicies.ConfigureApi);
            services.AddEuterpeRefitClient<IEuterpeDistributionClient>(nameof(EuterpeApi.Distribution), EuterpeApi.Distribution.BasePath, true)
                .AddStandardResilienceHandler(HttpResiliencePolicies.ConfigureApi);
            services.AddEuterpeRefitClient<IEuterpeLogClient>(nameof(EuterpeApi.Logs), EuterpeApi.Logs.BasePath, true);
            services.AddEuterpeRefitClient<IEuterpeModClient>(nameof(EuterpeApi.Mods), EuterpeApi.Mods.BasePath, true)
                .AddStandardResilienceHandler(HttpResiliencePolicies.ConfigureApi);
            services.AddEuterpeRefitClient<IEuterpeTelemetryClient>(nameof(EuterpeApi.Telemetry), EuterpeApi.Telemetry.BasePath);

            services.AddRefitGeneratedClient<IEuterpeHealthClient>(new RefitSettings { HttpMessageHandlerFactory = HappyEyeballs.CreateHandler })
                .ConfigureHttpClient(c => c.BaseAddress = new Uri(EuterpeWeb.BaseUrl))
                .AddStandardResilienceHandler(HttpResiliencePolicies.ConfigureHealthCheck);
        }
    }

    extension(ContainerBuilder builder)
    {
        public void RegisterAppCoreServices()
        {
            builder.RegisterType<AuthState>().SingleInstance();
            builder.RegisterType<PlaybackState>().SingleInstance();
            builder.RegisterType<Config>().PropertiesAutowired().SingleInstance();

            builder.RegisterType<MuseDashConfig>().AsSelf().SingleInstance();
            builder.RegisterType<MuseDash2Config>().AsSelf().SingleInstance();

            builder.Register<AudioEngine>(_ =>
            {
                var engine = new MiniAudioEngine();
                engine.RegisterCodecFactory(new VorbisCodecFactory());
                return engine;
            }).SingleInstance();

            builder.RegisterType<AppDownloadManager>().As<IAppDownloadManager>().SingleInstance();
            builder.RegisterType<AppLocalService>().As<IAppLocalService>().SingleInstance();
            builder.RegisterType<AppSettingService>().As<IAppSettingService>().SingleInstance();
            builder.RegisterType<ArchiveService>().As<IArchiveService>().SingleInstance();
            builder.RegisterType<AudioPlayerService>().As<IAudioPlayerService>().SingleInstance();
            builder.RegisterType<AuthService>().As<IAuthService>().SingleInstance();
            builder.RegisterType<CrashLogUploadService>().As<ICrashLogUploadService>().SingleInstance();
            builder.RegisterType<FileSystemService>().As<IFileSystemService>().SingleInstance();
            builder.RegisterType<ImageCacheService>().As<IRemoteImageLoader>().SingleInstance();
            builder.RegisterType<JsonSerializationService>().As<IJsonSerializationService>().SingleInstance();
            builder.RegisterType<MessagePackSerializationService>().As<IMessagePackSerializationService>().SingleInstance();
            builder.RegisterType<LoopbackCallbackListener>().As<ILoopbackCallbackListener>().InstancePerDependency().ExternallyOwned();
            builder.RegisterType<TelemetryService>().As<ITelemetryService>().SingleInstance();
            builder.RegisterType<VdfSerializationService>().As<IVdfSerializationService>().SingleInstance();
        }

        public void RegisterPerGameCoreServices(GameId activeGame)
        {
            switch (activeGame)
            {
                case GameId.MuseDash2:
                    builder.Register<GameConfig>(static ctx => ctx.Resolve<MuseDash2Config>()).InstancePerLifetimeScope();
                    break;
                case GameId.MuseDash:
                    builder.Register<GameConfig>(static ctx => ctx.Resolve<MuseDashConfig>()).InstancePerLifetimeScope();
                    break;
            }

            builder.RegisterType<SetupState>().AsSelf().InstancePerLifetimeScope();

            builder.RegisterType<ChartLocalService>().As<IChartLocalService>().InstancePerLifetimeScope();
            builder.RegisterType<ChartManageService>().As<IChartManageService>().InstancePerLifetimeScope();
            builder.RegisterType<DependencyAcquireService>().As<IDependencyAcquireService>().InstancePerLifetimeScope();
            builder.RegisterType<GameDownloadManager>().As<IGameDownloadManager>().InstancePerLifetimeScope();
            builder.RegisterType<GameLaunchService>().As<IGameLaunchService>().InstancePerLifetimeScope();
            builder.RegisterType<GameLocalService>().As<IGameLocalService>().InstancePerLifetimeScope();
            builder.RegisterType<GamePathService>().As<IGamePathService>().InstancePerLifetimeScope();
            builder.RegisterType<GameSettingService>().As<IGameSettingService>().InstancePerLifetimeScope();
            builder.RegisterType<ModLocalService>().As<IModLocalService>().InstancePerLifetimeScope();
            builder.RegisterType<ModManageService>().As<IModManageService>().InstancePerLifetimeScope();
            builder.RegisterType<GameShareService>().As<IGameShareService>().InstancePerLifetimeScope();

            // Setup Steps
            builder.RegisterType<ChartingToolStep>().As<ISetupStep>().InstancePerLifetimeScope();
            builder.RegisterType<DotNetRuntimeStep>().As<ISetupStep>().InstancePerLifetimeScope();
            builder.RegisterType<DotNetSdkStep>().As<ISetupStep>().InstancePerLifetimeScope();
            builder.RegisterType<EnvVariableStep>().As<ISetupStep>().InstancePerLifetimeScope();
            builder.RegisterType<EssentialModsStep>().As<ISetupStep>().InstancePerLifetimeScope();
            builder.RegisterType<MelonLoaderStep>().As<ISetupStep>().InstancePerLifetimeScope();
            builder.RegisterType<ModTemplateStep>().As<ISetupStep>().InstancePerLifetimeScope();
            builder.RegisterType<UninstallConflictsStep>().As<ISetupStep>().InstancePerLifetimeScope();
        }
    }
}

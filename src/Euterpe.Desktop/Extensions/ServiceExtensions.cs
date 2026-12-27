using Velopack.Sources;

namespace Euterpe.Extensions;

public static partial class ServiceExtensions
{
    extension(ContainerBuilder builder)
    {
        public void RegisterDesktopServices()
        {
            builder.RegisterType<AppLifetimeService>().As<IAppLifetimeService>().SingleInstance();
            builder.RegisterType<DialogService>().As<IDialogService>().SingleInstance();
            builder.RegisterType<FileSystemPickerService>().As<IFileSystemPickerService>().SingleInstance();
            builder.RegisterType<MessageBoxService>().As<IMessageBoxService>().SingleInstance();
            builder.RegisterType<NotificationService>().As<INotificationService>().As<INotificationServiceWiring>().SingleInstance();
            builder.RegisterType<ResourceService>().As<IResourceService>().SingleInstance();
            builder.RegisterType<UpdateService>().As<IUpdateService>().SingleInstance();
            builder.RegisterType<VelopackFileDownloader>().As<IFileDownloader>().SingleInstance();
            builder.RegisterType<TopLevelProxy>().SingleInstance();
        }

        public void RegisterInternalServices()
        {
            // Self Services
            builder.RegisterType<AppInitializer>().SingleInstance();
            builder.RegisterType<SystemActivationService>().SingleInstance();
            builder.RegisterType<GameSwitcher>().SingleInstance();
            builder.RegisterType<LocalizationService>().SingleInstance();
            builder.RegisterType<NavigationService>().SingleInstance();
            builder.RegisterType<UpdateDialogService>().SingleInstance();

            builder.RegisterType<UpdateDialogViewModel>().InstancePerDependency();

            // Auto Activate Services
            builder.RegisterType<LiveLogService>().SingleInstance().AutoActivate();
        }

        public void RegisterPerGameAppServices()
        {
            builder.RegisterType<ProgressDialogService>().InstancePerLifetimeScope();
            builder.RegisterType<SetupDialogService>().InstancePerLifetimeScope();
            builder.RegisterType<ShareImportDialogService>().InstancePerLifetimeScope();
        }
    }
}

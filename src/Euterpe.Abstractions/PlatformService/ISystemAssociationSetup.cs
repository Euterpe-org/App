namespace Euterpe.Abstractions;

[PlatformService(ServiceRegistrationLifetime.AppSingleton)]
public interface ISystemAssociationSetup
{
    /// <summary>
    ///     Fixed deep link scheme shared by all platforms.
    /// </summary>
    const string DeepLinkScheme = "euterpe";

    /// <summary>
    ///     Register the deep link scheme for the current platform.
    /// </summary>
    /// <param name="processPath"></param>
    Task RegisterAsync(string processPath);
}

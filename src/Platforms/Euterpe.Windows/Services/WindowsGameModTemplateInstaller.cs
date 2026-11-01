using CliWrap;

namespace Euterpe.Windows;

[SupportedOSPlatform(nameof(OSPlatform.Windows))]
internal sealed class WindowsGameModTemplateInstaller : IGameModTemplateInstaller
{
    public async Task<bool> CheckInstalledAsync()
    {
        try
        {
            var result = await Cli.Wrap("dotnet")
                .WithArguments(["new", "list", GameInfo.ModTemplateShortName])
                .WithValidation(CommandResultValidation.None)
                .ExecuteAsync()
                .ConfigureAwait(false);

            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to check Mod Template installation");
            return false;
        }
    }

    public async Task InstallAsync()
    {
        await Cli.Wrap("dotnet")
            .WithArguments(["new", "install", GameInfo.ModTemplatePackageName])
            .ExecuteAsync()
            .ConfigureAwait(false);

        Logger.LogInformation("Mod Template installed successfully");
    }

    public async Task UninstallAsync()
    {
        await Cli.Wrap("dotnet")
            .WithArguments(["new", "uninstall", GameInfo.ModTemplatePackageName])
            .ExecuteAsync()
            .ConfigureAwait(false);

        Logger.LogInformation("Mod Template uninstalled successfully");
    }

    #region Injections

    public required GameInfo GameInfo { get; init; }
    public required ILogger<WindowsGameModTemplateInstaller> Logger { get; init; }

    #endregion Injections
}

using CliWrap;
using CliWrap.Buffered;

namespace Euterpe.Linux;

[SupportedOSPlatform(nameof(OSPlatform.Linux))]
internal sealed class LinuxSystemAssociationSetup : ISystemAssociationSetup
{
    private const string AppId = "com.euterpe-org.Euterpe";
    private const string DeepLinkDesktopFileName = $"{AppId}.desktop";
    private const string IconAssetName = "Icon.png";
    private const string IconHicolorSize = "256x256";

    public async Task RegisterAsync(string processPath)
    {
        try
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var applicationsPath = Path.Combine(localAppData, "applications");
            var desktopFilePath = Path.Combine(applicationsPath, DeepLinkDesktopFileName);
            Directory.CreateDirectory(applicationsPath);

            await ExtractIconAsync(localAppData).ConfigureAwait(false);

            var content =
                $"""
                 [Desktop Entry]
                 Type=Application
                 Name={AppName}
                 Exec="{processPath.EscapeDesktopExecArgument()}" %u
                 Icon={AppId}
                 MimeType=x-scheme-handler/{ISystemAssociationSetup.DeepLinkScheme};
                 StartupWMClass={AppName}
                 Terminal=false
                 """;

            await File.WriteAllTextAsync(desktopFilePath, content).ConfigureAwait(false);

            var result = await Cli.Wrap("xdg-mime")
                .WithArguments(["default", DeepLinkDesktopFileName, $"x-scheme-handler/{ISystemAssociationSetup.DeepLinkScheme}"])
                .WithValidation(CommandResultValidation.None)
                .ExecuteBufferedAsync()
                .ConfigureAwait(false);

            if (result.ExitCode is not 0)
            {
                Logger.LogWarning("xdg-mime exited with code {ExitCode}: {StandardError}", result.ExitCode, result.StandardError);
                return;
            }

            Logger.LogInformation("Registered deep link protocol on Linux with process path: {ProcessPath}", processPath);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to register deep link protocol on Linux");
        }
    }

    private async Task ExtractIconAsync(string localAppData)
    {
        var iconDir = Path.Combine(localAppData, "icons", "hicolor", IconHicolorSize, "apps");
        var iconPath = Path.Combine(iconDir, $"{AppId}.png");

        Directory.CreateDirectory(iconDir);

        var stream = ResourceService.GetAssetAsStream(IconAssetName);
        await using (stream.ConfigureAwait(false))
        {
            var destination = new FileStream(iconPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await using (destination.ConfigureAwait(false))
            {
                await stream.CopyToAsync(destination).ConfigureAwait(false);
            }
        }

        Logger.LogInformation("Extracted application icon to {IconPath}", iconPath);
    }

    #region Injections

    public required ILogger<LinuxSystemAssociationSetup> Logger { get; init; }
    public required IResourceService ResourceService { get; init; }

    #endregion Injections
}

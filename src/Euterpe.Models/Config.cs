using System.Diagnostics.CodeAnalysis;

namespace Euterpe.Models;

public sealed partial class Config : ObservableObject
{
    // File Management Settings
    [AllowNull]
    [ObservableProperty]
    public partial string SteamFolder { get; set; } = string.Empty;

    [AllowNull]
    [ObservableProperty]
    public partial string SteamExecPath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CacheFolder { get; set; } = Path.Combine(AppDataFolder, "Cache");

    // Per Game Settings
    [ObservableProperty]
    public partial GameId ActiveGame { get; set; } = GameId.MuseDash;

    [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    public GameConfig MuseDash { get; } = new(GameInfo.MuseDash);

    [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    public GameConfig MuseDash2 { get; } = new(GameInfo.MuseDash2);

    [JsonIgnore]
    public IReadOnlyList<GameConfig> Games => field ??= [MuseDash, MuseDash2];

    public GameConfig GetGame(GameId id) => Games.Single(game => game.Info.Id == id);

    // Appearance Settings
    public string LanguageCode { get; set; } = string.Empty;

    public string Theme { get; set; } = "Dark";

    // Experience Settings
    [ObservableProperty]
    public partial bool ShowConsole { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowStartScreen { get; set; } = true;

    [ObservableProperty]
    public partial bool AlwaysShowScrollBar { get; set; } = true;

    [ObservableProperty]
    public partial bool MinimizeToTrayOnClose { get; set; }

    // Download Settings
    [ObservableProperty]
    public partial UpdateChannel UpdateChannel { get; set; } = UpdateChannel.Stable;

    // Advanced Settings
    [ObservableProperty]
    public partial bool IgnoreException { get; set; }
}

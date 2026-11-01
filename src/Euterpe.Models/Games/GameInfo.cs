namespace Euterpe.Models.Games;

public sealed partial record GameInfo(
    GameId Id,
    string DisplayName,
    string SteamAppId,
    string ExecutableName,
    string GameFolderName,
    string GameDataFolderName,
    string ModTemplatePackageName,
    string ModTemplateShortName,
    string PathEnvironmentVariableName,
    IReadOnlyDictionary<WizardIdentity, SetupOptionKinds> WizardPresets);

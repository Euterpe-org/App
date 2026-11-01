namespace Euterpe.Models.Games;

public sealed partial record GameInfo
{
    public static GameInfo MuseDash { get; } = new(
        GameId.MuseDash,
        "Muse Dash",
        "774171",
        "MuseDash.exe",
        "Muse Dash",
        "MuseDash_Data",
        "MuseDash.Mod.Template",
        "musedashmod",
        "MD_DIRECTORY",
        new Dictionary<WizardIdentity, SetupOptionKinds>
        {
            [WizardIdentity.Player] = SetupOptionKinds.None,
            [WizardIdentity.Charter] = SetupOptionKinds.ChartingTool,
            [WizardIdentity.Modder] = SetupOptionKinds.DotNetSdk | SetupOptionKinds.ModTemplate | SetupOptionKinds.EnvVariable
        });
}

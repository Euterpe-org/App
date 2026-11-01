namespace Euterpe.Models.Games;

public sealed partial record GameInfo
{
    public static GameInfo MuseDash2 { get; } = new(
        GameId.MuseDash2,
        "Muse Dash 2",
        "0",
        "MuseDash2.exe",
        "Muse Dash 2",
        "MuseDash2_Data",
        "MuseDash2.Mod.Template",
        "musedash2mod",
        "MD2_DIRECTORY",
        new Dictionary<WizardIdentity, SetupOptionKinds>
        {
            [WizardIdentity.Player] = SetupOptionKinds.None,
            [WizardIdentity.Charter] = SetupOptionKinds.ChartingTool,
            [WizardIdentity.Modder] = SetupOptionKinds.DotNetSdk | SetupOptionKinds.ModTemplate | SetupOptionKinds.EnvVariable
        });
}

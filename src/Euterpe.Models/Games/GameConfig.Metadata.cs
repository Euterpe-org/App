namespace Euterpe.Models.Games;

public sealed partial class GameConfig(GameInfo info)
{
    [JsonIgnore]
    public GameInfo Info { get; } = info;

    [JsonIgnore]
    public IReadOnlyList<SetupOption> SetupOptions { get; } = CreateOptions(info.WizardPresets[WizardIdentity.Player]);

    private static IReadOnlyList<SetupOption> CreateOptions(SetupOptionKinds preset)
    {
        SetupOption[] options =
        [
            new(SetupOptionKinds.MelonLoader, Setup_Task_MelonLoader, Setup_Task_MelonLoader_Description) { IsRequired = true },
            new(SetupOptionKinds.DotNetRuntime, Setup_Task_DotNetRuntime, Setup_Task_DotNetRuntime_Description) { IsRequired = true },
            new(SetupOptionKinds.EssentialMods, Setup_Task_EssentialMods, Setup_Task_EssentialMods_Description) { IsRequired = true },
            new(SetupOptionKinds.UninstallConflicts, Setup_Task_UninstallConflicts, Setup_Task_UninstallConflicts_Description) { IsRequired = true },
            new(SetupOptionKinds.ChartingTool, Setup_Task_ChartingTool, Setup_Task_ChartingTool_Description),
            new(SetupOptionKinds.DotNetSdk, Setup_Task_DotNetSdk, Setup_Task_DotNetSdk_Description),
            new(SetupOptionKinds.ModTemplate, Setup_Task_ModTemplate, Setup_Task_ModTemplate_Description),
            new(SetupOptionKinds.EnvVariable, Setup_Task_EnvVariable, Setup_Task_EnvVariable_Description)
        ];

        foreach (var option in options)
        {
            option.ApplyPreset(preset);
        }

        return options;
    }
}

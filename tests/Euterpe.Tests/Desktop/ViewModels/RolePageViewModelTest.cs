using Euterpe.Features.Wizard;
using Microsoft.Extensions.Logging.Abstractions;

namespace Euterpe.Tests.Desktop.ViewModels;

[Category("RolePageViewModelTests")]
[TestSubject(typeof(RolePageViewModel))]
public sealed class RolePageViewModelTest
{
    private const SetupOptionKinds Required =
        SetupOptionKinds.MelonLoader | SetupOptionKinds.DotNetRuntime | SetupOptionKinds.EssentialMods | SetupOptionKinds.UninstallConflicts;

    [Test]
    public async Task SelectedRole_DefaultOptions_SelectsPlayerAndRequiredSteps()
    {
        var vm = NewViewModel();

        using var _ = Assert.Multiple();
        await Assert.That(vm.SelectedRole.Identity).IsEqualTo(WizardIdentity.Player);
        await Assert.That(SelectedKinds(vm)).IsEqualTo(Required);
    }

    [Test]
    public async Task SetSelectedRole_ToModder_SelectsDevelopmentToolsAndRequiredSteps()
    {
        var vm = NewViewModel();

        vm.SelectedRole = RolePageViewModel.Roles.First(r => r.Identity is WizardIdentity.Modder);

        const SetupOptionKinds tools = SetupOptionKinds.DotNetSdk | SetupOptionKinds.ModTemplate | SetupOptionKinds.EnvVariable;
        await Assert.That(SelectedKinds(vm)).IsEqualTo(Required | tools);
    }

    [Test]
    public async Task SelectedRole_GameSpecificPresets_AppliesPlayerAndTracksChanges()
    {
        var game = GameInfo.MuseDash with
        {
            WizardPresets = new Dictionary<WizardIdentity, SetupOptionKinds>
            {
                [WizardIdentity.Player] = SetupOptionKinds.EnvVariable,
                [WizardIdentity.Charter] = SetupOptionKinds.DotNetSdk,
                [WizardIdentity.Modder] = SetupOptionKinds.ModTemplate
            }
        };
        var vm = NewViewModel(game);

        await Assert.That(vm.SelectedRole.Identity).IsEqualTo(WizardIdentity.Player);
        await Assert.That(SelectedKinds(vm)).IsEqualTo(Required | SetupOptionKinds.EnvVariable);

        vm.SelectedRole = RolePageViewModel.Roles.First(r => r.Identity is WizardIdentity.Charter);
        await Assert.That(SelectedKinds(vm)).IsEqualTo(Required | SetupOptionKinds.DotNetSdk);
        await Assert.That(vm.SelectedRole.Identity).IsEqualTo(WizardIdentity.Charter);

        vm.Options.Single(option => option.Kinds is SetupOptionKinds.ChartingTool).IsSelected = true;
        await Assert.That(vm.SelectedRole.Identity).IsEqualTo(WizardIdentity.Custom);
    }

    [Test]
    public async Task SetSelectedRole_ToCustom_DoesNotChangeOptions()
    {
        var vm = NewViewModel();
        var before = SelectedKinds(vm);

        vm.SelectedRole = RolePageViewModel.Roles.First(r => r.Identity is WizardIdentity.Custom);

        await Assert.That(SelectedKinds(vm)).IsEqualTo(before);
    }

    private static SetupOptionKinds SelectedKinds(RolePageViewModel vm) =>
        vm.Options.Where(static option => option.IsSelected)
            .Aggregate(SetupOptionKinds.None, static (mask, option) => mask | option.Kinds);

    private static RolePageViewModel NewViewModel(GameInfo? game = null) => new()
    {
        Launcher = IPlatformLauncher.Mock(),
        Logger = NullLogger<RolePageViewModel>.Instance,
        State = null!,
        GameConfig = new GameConfig(game ?? GameInfo.MuseDash)
    };
}

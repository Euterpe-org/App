namespace Euterpe.Features.Charting;

[Route("/charting/toolkit", DisplayName = nameof(Panel_Charting_CharterToolkit), Order = 1)]
public sealed partial class CharterToolkitPanelViewModel : ViewModelBase
{
    protected override async Task OnInitializeAsync()
    {
        await base.OnInitializeAsync().ConfigureAwait(false);

        Logger.LogInformation("{ViewModel} Initialized", nameof(CharterToolkitPanelViewModel));
    }

    #region Injections

    public required ILogger<CharterToolkitPanelViewModel> Logger { get; init; }

    #endregion Injections
}

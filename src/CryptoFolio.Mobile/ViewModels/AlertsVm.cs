using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.ViewModels;

/// <summary>Onglet « Alertes » : interrupteur général, nouvelle alerte, liste (logique partagée avec Windows dans AlertsBoard).</summary>
public sealed partial class AlertsVm(AppState state) : PageVm(state)
{
    public AlertsBoard Board { get; } = new(state.Service, state.Currency);
    public string Explanation => AlertsBoard.Explanation;
    public string SwitchExplanation => AlertsBoard.SwitchExplanation;

    public override void Rebuild() => Board.Rebuild();

    [RelayCommand]
    private async Task PickAssetAsync()
    {
        var symbols = Board.Assets.Select(a => a.ToString()).ToArray();
        if (symbols.Length == 0) return;
        var choice = await Ui.Top.DisplayActionSheetAsync(Loc.T("Crypto à surveiller"), Loc.T("Annuler"), null, symbols);
        var i = Array.IndexOf(symbols, choice);
        if (i >= 0) Board.SelectedAsset = Board.Assets[i];
    }
}

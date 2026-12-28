using CryptoFolio.Core.Localization;
using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class MarketView : ContentView
{
    private readonly MarketVm _vm;

    public MarketView(MarketVm vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = vm.Board;
        // Écran déplié en paysage : classement sur deux colonnes.
        void Apply() => ((GridItemsLayout)List.ItemsLayout).Span = vm.State.IsTwoPane ? 2 : 1;
        vm.State.LayoutChanged += (_, _) => Apply();
        Apply();
        // Test sur PC : CF_OPEN_SHEET=ETH ouvre la fiche de cette crypto dès que le classement est chargé.
        if (Environment.GetEnvironmentVariable("CF_OPEN_SHEET") is { Length: > 0 } sym)
            vm.Board.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(CryptoFolio.App.Services.MarketBoard.Rows) && vm.Board.Rows.FirstOrDefault(r => r.Symbol == sym) is { } row)
                {
                    Environment.SetEnvironmentVariable("CF_OPEN_SHEET", null);
                    sym = "";
                    vm.Board.OpenCommand.Execute(row);
                }
            };
        vm.Board.SheetOpened += async sheet =>
        {
            if (Window is null) return; // vue remplacée (changement de thème) : elle n'est plus affichée
            await Services.Ui.Nav.PushModalAsync(new CoinSheetPage(sheet));
        };
    }

    private async void OnFilterClicked(object? sender, EventArgs e)
    {
        var options = CryptoFolio.App.Services.MarketBoard.FilterOptions.Select(Loc.T).ToArray();
        var choice = await Services.Ui.Top.DisplayActionSheetAsync(Loc.T("Afficher"), Loc.T("Annuler"), null, options);
        var i = Array.IndexOf(options, choice);
        if (i >= 0) _vm.Board.FilterIndex = i;
    }

    private async void OnSortClicked(object? sender, EventArgs e)
    {
        var options = CryptoFolio.App.Services.MarketBoard.SortOptions.Select(Loc.T).ToArray();
        var choice = await Services.Ui.Top.DisplayActionSheetAsync(Loc.T("Trier par"), Loc.T("Annuler"), null, options);
        var i = Array.IndexOf(options, choice);
        if (i >= 0) _vm.Board.SortIndex = i;
    }

    /// <summary>Appelé à chaque affichage de l'onglet : charge les données si besoin.</summary>
    public void Shown() => _ = _vm.Board.EnsureLoadedAsync();
}

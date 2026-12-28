using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class PortfolioView : ContentView
{
    private readonly PortfolioVm _vm;

    public PortfolioView(PortfolioVm vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = vm;
        vm.State.LayoutChanged += (_, _) => ApplyLayout();
        ApplyLayout();
        vm.Rebuild();
    }

    /// <summary>Déplié : liste + détail côte à côte. Plié : liste seule, le détail s'ouvre en plein écran.</summary>
    private void ApplyLayout()
    {
        var wide = _vm.State.IsTwoPane;
        Panes.ColumnDefinitions[1].Width = wide ? new GridLength(1.1, GridUnitType.Star) : new GridLength(0);
        DetailPane.IsVisible = wide;
        if (wide && _vm.Selected is null) _vm.Selected = _vm.Rows.FirstOrDefault();
    }

    private async void OnItemTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not PositionItem item) return;
        _vm.Selected = item;
        if (!_vm.State.IsTwoPane) await Ui.Nav.PushModalAsync(new PositionDetailPage(_vm));
    }
}

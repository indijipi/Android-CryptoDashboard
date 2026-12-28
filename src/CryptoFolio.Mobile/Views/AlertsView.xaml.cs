using CryptoFolio.App.Services;
using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class AlertsView : ContentView
{
    public AlertsView(AlertsVm vm)
    {
        InitializeComponent();
        BindingContext = vm;
        vm.Rebuild();
    }

    /// <summary>Interrupteur d'une alerte : n'agit que sur un vrai changement (pas lors de l'affichage de la liste).</summary>
    private void OnRowToggled(object? sender, ToggledEventArgs e)
    {
        if (sender is Switch { BindingContext: AlertRow row } && row.IsOn != e.Value && row.Toggle.CanExecute(null))
            row.Toggle.Execute(null);
    }
}

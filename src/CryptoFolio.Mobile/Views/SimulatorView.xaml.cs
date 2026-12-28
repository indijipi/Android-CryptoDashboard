using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class SimulatorView : ContentView
{
    public SimulatorView(SimulatorVm vm)
    {
        InitializeComponent();
        BindingContext = vm;
        vm.Rebuild();
    }
}

using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class SettingsView : ContentView
{
    public SettingsView(SettingsVm vm)
    {
        InitializeComponent();
        BindingContext = vm;
        vm.State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(vm.State.HasApiKey) or nameof(vm.State.AutoRefreshMinutes)) vm.Rebuild();
        };
        vm.State.AutoBackup.StateChanged += () => MainThread.BeginInvokeOnMainThread(() => _ = vm.LoadBackupAsync());
        vm.Rebuild();
        _ = vm.LoadBackupAsync();
    }
}

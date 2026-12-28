using System.Windows;
using System.Windows.Controls;
using CryptoFolio.App.ViewModels;

namespace CryptoFolio.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    // Un PasswordBox ne se lie pas en MVVM (volontairement) : on passe la valeur au ViewModel au clic.
    private async void SaveKey_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm) return;
        await vm.SaveApiKeyAsync(ApiKeyBox.Password);
        if (vm.HasApiKey) ApiKeyBox.Clear();
    }
}

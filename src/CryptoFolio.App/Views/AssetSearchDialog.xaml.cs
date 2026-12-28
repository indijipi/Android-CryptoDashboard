using System.Windows.Input;
using CryptoFolio.App.ViewModels;
using Wpf.Ui.Controls;

namespace CryptoFolio.App.Views;

public partial class AssetSearchDialog : FluentWindow
{
    public AssetSearchDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => QueryBox.Focus();
    }

    private void Results_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is AssetSearchViewModel { Selected: not null } vm) vm.AddCommand.Execute(null);
    }
}

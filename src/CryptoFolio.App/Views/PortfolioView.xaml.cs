using System.Windows.Controls;
using System.Windows.Input;
using CryptoFolio.App.ViewModels;

namespace CryptoFolio.App.Views;

public partial class PortfolioView : UserControl
{
    public PortfolioView() => InitializeComponent();

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PortfolioViewModel vm && Grid.SelectedItem is PositionRow row)
            vm.EditAssetCommand.Execute(row);
    }
}

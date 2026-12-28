using System.Windows.Controls;
using System.Windows.Input;
using CryptoFolio.App.ViewModels;

namespace CryptoFolio.App.Views;

public partial class TransactionsView : UserControl
{
    public TransactionsView() => InitializeComponent();

    private TransactionsViewModel? Vm => DataContext as TransactionsViewModel;

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grid.SelectedItem is TxRow row) Vm?.EditCommand.Execute(row);
    }

    private void Grid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Grid.SelectedItem is not TxRow row || Vm is null) return;
        if (e.Key == Key.Enter) { Vm.EditCommand.Execute(row); e.Handled = true; }
        else if (e.Key == Key.Delete) { Vm.DeleteCommand.Execute(row); e.Handled = true; }
    }
}

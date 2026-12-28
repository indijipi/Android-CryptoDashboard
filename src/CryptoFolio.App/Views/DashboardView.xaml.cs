using System.Windows;
using System.Windows.Controls;
using CryptoFolio.App.ViewModels;

namespace CryptoFolio.App.Views;

public partial class DashboardView : UserControl
{
    public DashboardView() => InitializeComponent();

    private void Range_Checked(object sender, RoutedEventArgs e)
    {
        if (DataContext is DashboardViewModel vm && sender is FrameworkElement { Tag: string tag }
            && Enum.TryParse<DashboardViewModel.HistoryRange>(tag, out var range))
            vm.Range = range;
    }
}

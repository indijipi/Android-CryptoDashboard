using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CryptoFolio.App.Services;
using CryptoFolio.App.ViewModels;

namespace CryptoFolio.App.Views;

public partial class MarketView : UserControl
{
    public MarketView() => InitializeComponent();

    /// <summary>Clic sur une ligne du classement ou des plus fortes hausses/baisses : fiche de la crypto.</summary>
    private void OnRowClick(object sender, MouseButtonEventArgs e)
    {
        var el = e.OriginalSource as DependencyObject;
        // Un texte (Run) n'est pas un élément visuel : on remonte alors par l'arbre logique.
        while (el is not null && el is not DataGridRow && !(el is FrameworkElement { Tag: "coin" }))
            el = el is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(el) : LogicalTreeHelper.GetParent(el);
        if ((el as FrameworkElement)?.DataContext is MarketRow row && DataContext is MarketViewModel vm)
            new CoinSheetWindow(vm.Board.OpenSheet(row)).Show();
    }
}
using System.ComponentModel;
using CryptoFolio.App.Controls;
using CryptoFolio.App.Services;
using Wpf.Ui.Controls;

namespace CryptoFolio.App.Views;

/// <summary>Fiche d'informations d'une crypto (onglet Marché).</summary>
public partial class CoinSheetWindow : FluentWindow
{
    private readonly CoinSheet _sheet;

    public CoinSheetWindow(CoinSheet sheet)
    {
        InitializeComponent();
        _sheet = sheet;
        DataContext = sheet;
        Owner = System.Windows.Application.Current.MainWindow;
        // WPF-UI impose son propre fond aux fenêtres : on remet celui du thème une fois la fenêtre chargée.
        Loaded += (_, _) => Background = ThemeManager.BrushOf(Themes.Current.Bg);
        sheet.PropertyChanged += OnSheetChanged;
        Closed += (_, _) => sheet.PropertyChanged -= OnSheetChanged;
        UpdateChart();
    }

    private void OnSheetChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CoinSheet.Chart)) UpdateChart();
    }

    private void UpdateChart() => Chart.Points = _sheet.Chart.Select(p => new ChartPoint(p.Time, p.Price)).ToList();
}

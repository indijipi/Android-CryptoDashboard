using System.ComponentModel;
using CryptoFolio.App.Services;
using CryptoFolio.Mobile.Controls;

namespace CryptoFolio.Mobile.Views;

/// <summary>Fiche d'informations d'une crypto (onglet Marché).</summary>
public partial class CoinSheetPage : ContentPage
{
    private readonly CoinSheet _sheet;

    public CoinSheetPage(CoinSheet sheet)
    {
        InitializeComponent();
        _sheet = sheet;
        BindingContext = sheet;
        sheet.PropertyChanged += OnSheetChanged;
        Disappearing += (_, _) => sheet.PropertyChanged -= OnSheetChanged;
        UpdateChart();
    }

    private void OnSheetChanged(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CoinSheet.Chart)) UpdateChart();
    }

    private void UpdateChart() => Chart.Points = _sheet.Chart.Select(p => new ChartPoint(p.Time, p.Price)).ToList();

    private async void OnBack(object? sender, EventArgs e) => await Navigation.PopModalAsync();
}

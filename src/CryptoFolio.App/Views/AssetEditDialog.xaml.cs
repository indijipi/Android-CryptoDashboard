using System.Windows;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using Wpf.Ui.Controls;

namespace CryptoFolio.App.Views;

/// <summary>Prix cible, note et (pour un token non listé) cours manuel d'un actif.</summary>
public partial class AssetEditDialog : FluentWindow
{
    private readonly DisplayCurrency _currency;
    private readonly bool _manual;

    public AssetEditDialog(Asset asset, DisplayCurrency currency)
    {
        InitializeComponent();
        Owner = Application.Current.MainWindow;
        _currency = currency;
        _manual = !asset.IsTracked;

        Title = Bar.Title = $"{asset.Symbol} — {asset.Name}";
        Info.Text = _manual
            ? Loc.T("Token saisi manuellement : son cours n'est pas mis à jour par CoinMarketCap.")
            : Loc.F("CoinMarketCap #{0} · cours actuel {1}", asset.CmcRank, currency.Price(asset.PriceUsd));
        TargetLabel.Text = Loc.F("Prix cible ({0})", currency.Symbol);
        TargetBox.Text = asset.TargetPriceUsd is { } t ? Fmt.Price(currency.Convert(t)) : "";
        NotesBox.Text = asset.Notes ?? "";
        if (_manual)
        {
            ManualPanel.Visibility = Visibility.Visible;
            PriceLabel.Text = Loc.F("Cours actuel ({0})", currency.Symbol);
            PriceBox.Text = asset.PriceUsd is { } p ? Fmt.Price(currency.Convert(p)) : "";
        }
        Loaded += (_, _) => TargetBox.Focus();
    }

    public decimal? TargetPriceUsd { get; private set; }
    public decimal? ManualPriceUsd { get; private set; }
    public string? Notes => NotesBox.Text;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        TargetPriceUsd = null;
        ManualPriceUsd = null;
        if (!string.IsNullOrWhiteSpace(TargetBox.Text))
        {
            if (!Fmt.TryParseDecimal(TargetBox.Text, out var t) || t < 0) { ErrorText.Text = Loc.T("Prix cible invalide."); return; }
            TargetPriceUsd = _currency.ToUsd(t);
        }
        if (_manual && !string.IsNullOrWhiteSpace(PriceBox.Text))
        {
            if (!Fmt.TryParseDecimal(PriceBox.Text, out var p) || p < 0) { ErrorText.Text = Loc.T("Cours invalide."); return; }
            ManualPriceUsd = _currency.ToUsd(p);
        }
        DialogResult = true;
    }
}

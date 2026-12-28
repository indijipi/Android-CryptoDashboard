using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.Services;

/// <summary>Ligne de la liste des alertes de prix.</summary>
public sealed record AlertRow(int Id, string Title, string Sub, bool Triggered, bool IsOn, string ToggleText, IRelayCommand Toggle, IRelayCommand Delete);

/// <summary>Alertes de prix (« BTC au-dessus de 120 000 $ ») : interrupteur général, liste et ajout. Partagé PC / mobile.</summary>
public sealed partial class AlertsBoard : ObservableObject
{
    private readonly PortfolioService _service;
    private readonly DisplayCurrency _currency;
    private bool _loading;

    public AlertsBoard(PortfolioService service, DisplayCurrency currency)
    {
        _service = service;
        _currency = currency;
        Rebuild();
    }

    /// <summary>Explication des alertes, dans la langue de l'interface.</summary>
    public static string Explanation => Loc.T(ExplanationFr);

    private const string ExplanationFr =
        "Vous êtes prévenu par une notification quand un cours franchit le seuil choisi. Les paliers de vente du simulateur " +
        "déclenchent aussi une notification quand ils sont atteints. Les cours sont vérifiés à chaque mise à jour.";

    /// <summary>Explication de l'interrupteur général.</summary>
    public static string SwitchExplanation => Loc.T(
        "Coupez les alertes pour économiser la batterie : plus aucune vérification en arrière-plan ni notification. Vos alertes sont conservées.");

    public IReadOnlyList<string> Directions { get; } = [Loc.T("au-dessus de"), Loc.T("en dessous de")];

    /// <summary>Nombre de notifications : une seule fois, 3 fois, indéfiniment (valeurs <see cref="RepeatValues"/>).</summary>
    public IReadOnlyList<string> RepeatOptions { get; } = [Loc.T("Une seule fois"), Loc.T("3 fois"), Loc.T("Indéfiniment")];
    private static readonly int[] RepeatValues = [1, 3, 0];

    [ObservableProperty] private IReadOnlyList<Asset> _assets = [];
    [ObservableProperty] private Asset? _selectedAsset;
    [ObservableProperty] private int _directionIndex;
    [ObservableProperty] private int _repeatIndex;
    [ObservableProperty] private string _price = "";
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private string _currentPrice = "";
    [ObservableProperty] private IReadOnlyList<AlertRow> _rows = [];
    [ObservableProperty] private bool _isEmpty = true;
    [ObservableProperty] private bool _alertsEnabled = true;
    [ObservableProperty] private string _statusText = "";

    /// <summary>L'interrupteur général a changé (le mobile démarre ou arrête la vérification en arrière-plan).</summary>
    public static event Action<bool>? AlertsEnabledChanged;

    public string PriceLabel => Loc.F("Prix ({0})", _currency.Symbol);

    public void Rebuild()
    {
        _loading = true;
        AlertsEnabled = _service.AlertsEnabled;
        _loading = false;
        var keep = SelectedAsset?.Id;
        Assets = _service.Assets.Where(a => a.PriceUsd is > 0).OrderBy(a => a.Symbol).ToList();
        SelectedAsset = Assets.FirstOrDefault(a => a.Id == keep) ?? Assets.FirstOrDefault(a => a.Symbol == "BTC") ?? Assets.FirstOrDefault();
        Rows = _service.PriceAlerts.Select(a =>
        {
            var sym = a.Asset?.Symbol ?? "?";
            var title = Loc.F(a.Above ? "{0} au-dessus de {1}" : "{0} en dessous de {1}", sym, _currency.Money(a.PriceUsd, a.PriceUsd >= 100 ? 0 : 4));
            var now = a.Asset?.PriceUsd is { } p ? Loc.F("cours actuel {0}", _currency.Money(p, p >= 100 ? 0 : 4)) : "";
            var repeat = a.Repeat switch
            {
                1 => Loc.T("Une seule fois"),
                0 => Loc.F("Indéfiniment · {0} envoyée(s)", a.TriggerCount),
                _ => Loc.F("{0} fois · {1} envoyée(s)", a.Repeat, a.TriggerCount),
            };
            var state = !a.Enabled
                ? a.TriggeredUtc is { } t ? Loc.F("✓ Atteinte le {0}", t.ToLocalTime().ToString(Loc.T("dd/MM/yyyy 'à' HH:mm"), Fmt.Culture)) : Loc.T("Désactivée")
                : a.TriggeredUtc is { } t2 ? Loc.F("Dernière notification le {0}", t2.ToLocalTime().ToString(Loc.T("dd/MM/yyyy 'à' HH:mm"), Fmt.Culture)) : Loc.T("En attente");
            var sub = string.Join(" · ", new[] { state, repeat, now }.Where(s => s.Length > 0));
            return new AlertRow(a.Id, title, sub, a.TriggeredUtc is not null, a.Enabled,
                a.Enabled ? Loc.T("Désactiver") : Loc.T("Réactiver"),
                new AsyncRelayCommand(() => _service.SetPriceAlertEnabledAsync(a.Id, !a.Enabled)),
                new AsyncRelayCommand(() => _service.DeletePriceAlertAsync(a.Id)));
        }).ToList();
        IsEmpty = Rows.Count == 0;
        var active = _service.PriceAlerts.Count(a => a.Enabled);
        var tiers = _service.SellTargets.Values.Sum(l => l.Count);
        StatusText = AlertsEnabled
            ? Loc.F("{0} alerte(s) active(s) · {1} palier(s) de vente surveillé(s)", active, tiers)
            : Loc.T("Alertes coupées : aucune notification.");
        OnPropertyChanged(nameof(PriceLabel));
        UpdateCurrent();
    }

    partial void OnSelectedAssetChanged(Asset? value) => UpdateCurrent();

    partial void OnAlertsEnabledChanged(bool value)
    {
        if (_loading || value == _service.AlertsEnabled) return;
        _ = SetEnabledAsync(value);
    }

    private async Task SetEnabledAsync(bool value)
    {
        await _service.SetAlertsEnabledAsync(value);
        AlertsEnabledChanged?.Invoke(value);
        Rebuild();
    }

    private void UpdateCurrent() =>
        CurrentPrice = SelectedAsset?.PriceUsd is { } p ? Loc.F("Cours actuel : {0}", _currency.Money(p, p >= 100 ? 2 : 6)) : "";

    [RelayCommand]
    private async Task AddAsync()
    {
        Error = "";
        if (SelectedAsset is null) { Error = Loc.T("Choisissez une crypto."); return; }
        if (!Fmt.TryParseDecimal(Price, out var v) || v <= 0) { Error = Loc.T("Indiquez un prix positif."); return; }
        var usd = _currency.ToUsd(v);
        var above = DirectionIndex == 0;
        if (SelectedAsset.PriceUsd is { } cur && (above ? cur >= usd : cur <= usd))
        {
            Error = above ? Loc.T("Le cours est déjà au-dessus de ce prix.") : Loc.T("Le cours est déjà en dessous de ce prix.");
            return;
        }
        try
        {
            var repeat = RepeatValues[Math.Clamp(RepeatIndex, 0, RepeatValues.Length - 1)];
            await _service.SavePriceAlertAsync(new PriceAlert { AssetId = SelectedAsset.Id, Above = above, PriceUsd = usd, Repeat = repeat });
            Price = "";
        }
        catch (Exception ex) { Error = ex.Message; }
    }
}

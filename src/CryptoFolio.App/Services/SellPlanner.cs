using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.Services;

/// <summary>Palier en cours de saisie (prix dans la devise d'affichage, pourcentage des unités détenues).</summary>
public sealed partial class TierEdit : ObservableObject
{
    private readonly Action<TierEdit> _remove;
    private readonly Action _changed;

    public TierEdit(string price, string percent, Action<TierEdit> remove, Action changed)
    {
        _price = price;
        _percent = percent;
        _remove = remove;
        _changed = changed;
        RemoveCommand = new RelayCommand(() => _remove(this));
    }

    [ObservableProperty] private string _price;
    [ObservableProperty] private string _percent;
    [ObservableProperty] private string _label = "";

    public IRelayCommand RemoveCommand { get; }

    partial void OnPriceChanged(string value) => _changed();
    partial void OnPercentChanged(string value) => _changed();
}

/// <summary>Ligne de résultat d'un palier. Tone : signe pour la couleur (positif / négatif / neutre).</summary>
public sealed record SellStepRow(string Index, string Price, string Distance, double DistanceTone, string Percent, string Units,
    string Proceeds, string Gain, double GainTone, string Cumulative, bool Reached)
{
    public string Status => Reached ? Loc.T("✓ atteint") : "";
}

/// <summary>Synthèse des paliers d'une crypto.</summary>
public sealed record SellOverviewRow(int AssetId, string Symbol, string Tiers, string Sold, string Proceeds, string Gain, double GainTone, string Next);

/// <summary>
/// Objectifs de vente par paliers, partagé par les applications Windows et Android :
/// choix d'une crypto, saisie des paliers (prix + % des unités), calcul en direct et enregistrement.
/// </summary>
public sealed partial class SellPlanner : ObservableObject
{
    private readonly PortfolioService _service;
    private readonly DisplayCurrency _cur;
    private bool _loading;

    public SellPlanner(PortfolioService service, DisplayCurrency currency)
    {
        _service = service;
        _cur = currency;
        AddTierCommand = new RelayCommand(AddTier);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        ResetCommand = new RelayCommand(() => LoadTiers());
        Tiers.CollectionChanged += (_, _) => Recompute();
    }

    public ObservableCollection<TierEdit> Tiers { get; } = [];
    public IRelayCommand AddTierCommand { get; }
    public IAsyncRelayCommand SaveCommand { get; }
    public IRelayCommand ResetCommand { get; }

    [ObservableProperty] private IReadOnlyList<Position> _positions = [];
    [ObservableProperty] private IReadOnlyList<string> _positionLabels = [];
    [ObservableProperty] private Position? _selected;
    [ObservableProperty] private IReadOnlyList<SellStepRow> _steps = [];
    [ObservableProperty] private IReadOnlyList<SellOverviewRow> _overview = [];
    [ObservableProperty] private string _positionInfo = "";
    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private string _overviewSummary = "";
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private bool _hasSteps;
    [ObservableProperty] private int _selectedIndex = -1;

    public string CurrencySymbol => _cur.Symbol;

    /// <summary>À appeler quand les données ou la devise changent.</summary>
    public void Refresh()
    {
        var keep = Selected?.Asset.Id;
        _loading = true;
        Positions = _service.Result.Open.OrderByDescending(p => p.ValueUsd).ToList();
        PositionLabels = Positions.Select(p => p.Asset.Name.Length > 0 && p.Asset.Name != p.Asset.Symbol ? $"{p.Asset.Symbol} — {p.Asset.Name}" : p.Asset.Symbol).ToList();
        var sel = Positions.FirstOrDefault(p => p.Asset.Id == keep) ?? Positions.FirstOrDefault();
        Selected = sel;
        SelectedIndex = sel is null ? -1 : Positions.ToList().IndexOf(sel);
        _loading = false;
        OnPropertyChanged(nameof(CurrencySymbol));
        if (!IsDirty || sel?.Asset.Id != keep) LoadTiers();
        else Recompute();
        BuildOverview();
    }

    partial void OnSelectedChanged(Position? value)
    {
        HasSelection = value is not null;
        if (_loading) return;
        SelectedIndex = value is null ? -1 : Positions.ToList().IndexOf(value);
        LoadTiers();
    }

    partial void OnSelectedIndexChanged(int value)
    {
        if (_loading || value < 0 || value >= Positions.Count || Positions[value] == Selected) return;
        Selected = Positions[value];
    }

    private void LoadTiers()
    {
        _loading = true;
        Tiers.Clear();
        if (Selected is { } p)
            foreach (var t in _service.SellTargetsOf(p.Asset.Id))
                Tiers.Add(NewTier(Fmt.Price(_cur.Convert(t.PriceUsd)), t.Percent.ToString("0.##", Fmt.Culture)));
        _loading = false;
        IsDirty = false;
        Message = "";
        Recompute();
    }

    private TierEdit NewTier(string price, string pct) => new(price, pct, t => Tiers.Remove(t), () =>
    {
        if (_loading) return;
        IsDirty = true;
        Message = "";
        Recompute();
    });

    private void AddTier()
    {
        if (Selected is not { } p) return;
        var parsed = Parse(out _);
        var basePrice = parsed.Count > 0 ? parsed.Max(t => t.PriceUsd) : p.PriceUsd > 0 ? p.PriceUsd : p.AvgPriceUsd;
        var used = parsed.Sum(t => t.Percent);
        var pct = Math.Clamp(100 - used, 0, 25);
        if (pct <= 0) pct = 10;
        var price = basePrice > 0 ? basePrice * 1.5m : 0;
        Tiers.Add(NewTier(price > 0 ? Fmt.Price(_cur.Convert(price)) : "", pct.ToString("0.##", Fmt.Culture)));
        IsDirty = true;
        Message = "";
    }

    /// <summary>Paliers saisis valides (prix convertis en USD). Les erreurs de saisie sont renvoyées.</summary>
    private List<(decimal PriceUsd, decimal Percent)> Parse(out string error)
    {
        error = "";
        var list = new List<(decimal, decimal)>();
        for (var i = 0; i < Tiers.Count; i++)
        {
            var t = Tiers[i];
            t.Label = Loc.F("Palier {0}", i + 1);
            var priceOk = Fmt.TryParseDecimal(t.Price, out var price) && price > 0;
            var pctOk = Fmt.TryParseDecimal(t.Percent?.Replace("%", ""), out var pct) && pct > 0 && pct <= 100;
            if (!priceOk || !pctOk)
            {
                if (error.Length == 0)
                    error = Loc.F(!priceOk ? "Palier {0} : prix de vente invalide." : "Palier {0} : pourcentage invalide (entre 0 et 100).", i + 1);
                continue;
            }
            list.Add((_cur.ToUsd(price), pct));
        }
        return list;
    }

    private void Recompute()
    {
        var parsed = Parse(out var error);
        Error = error;
        if (Selected is not { } p)
        {
            Steps = [];
            HasSteps = false;
            PositionInfo = Positions.Count == 0 ? Loc.T("Aucune position ouverte.") : "";
            Summary = "";
            return;
        }
        PositionInfo = Loc.F("{0} {1} · prix moyen {2} · cours {3}", Fmt.Qty(p.Units), p.Asset.Symbol, _cur.Price(p.AvgPriceUsd), _cur.Price(p.PriceUsd));
        var plan = PortfolioCalculator.PlanSales(p, parsed);
        var i = 0;
        Steps = plan.Steps.Select(s => new SellStepRow(
            (++i).ToString(Fmt.Culture), _cur.Price(s.PriceUsd),
            s.DistancePct is { } d ? Fmt.Pct(d) : "—", s.DistancePct ?? 0,
            s.Percent.ToString("0.##", Fmt.Culture) + Fmt.PercentSign,
            Fmt.Qty(Math.Round(s.Units, 8)),
            _cur.Money(s.ProceedsUsd), _cur.SignedMoney(s.GainUsd), (double)s.GainUsd,
            _cur.Money(s.CumulativeProceedsUsd), s.Reached)).ToList();
        HasSteps = Steps.Count > 0;
        if (plan.Steps.Count == 0)
        {
            Summary = Loc.T("Ajoutez un ou plusieurs paliers : à chaque prix, la part des unités détenues aujourd'hui que vous comptez vendre.");
            return;
        }
        var over = plan.OverAllocated ? Loc.F(" ⚠ Total demandé {0:0.##} % : ramené à 100 %.", plan.RequestedPercent) : "";
        var rest = plan.RemainingUnits > PortfolioCalculator.Dust
            ? Loc.F(" Il vous restera {0} {1} (≈ {2} au dernier palier).", Fmt.Qty(Math.Round(plan.RemainingUnits, 8)), p.Asset.Symbol, _cur.Money(plan.RemainingValueUsd))
            : Loc.T(" Toute la position est vendue.");
        Summary = Loc.F("Vendu : {0:0.##} % ({1} {2}) · encaissé {3} · plus-value {4}.", plan.SoldPercent, Fmt.Qty(Math.Round(plan.SoldUnits, 8)), p.Asset.Symbol,
                      _cur.Money(plan.ProceedsUsd), _cur.SignedMoney(plan.GainUsd)) + rest + over;
    }

    private async Task SaveAsync()
    {
        if (Selected is not { } p) return;
        var parsed = Parse(out var error);
        if (error.Length > 0) { Error = error; return; }
        var total = parsed.Sum(t => t.Percent);
        if (total > 100) { Error = Loc.F("Le total des paliers fait {0:0.##} % : il ne peut pas dépasser 100 %.", total); return; }
        try
        {
            await _service.SaveSellTargetsAsync(p.Asset.Id, parsed);
            IsDirty = false;
            Refresh();
            Message = parsed.Count == 0 ? Loc.T("Paliers supprimés.") : Loc.T("✓ Paliers enregistrés.");
        }
        catch (Exception ex)
        {
            Error = ex.Message;
        }
    }

    private void BuildOverview()
    {
        var rows = new List<SellOverviewRow>();
        decimal proceeds = 0, gain = 0;
        foreach (var p in _service.Result.Open)
        {
            var targets = _service.SellTargetsOf(p.Asset.Id);
            if (targets.Count == 0) continue;
            var plan = _service.PlanFor(p);
            proceeds += plan.ProceedsUsd;
            gain += plan.GainUsd;
            var next = plan.Steps.FirstOrDefault(s => !s.Reached);
            rows.Add(new SellOverviewRow(p.Asset.Id, p.Asset.Symbol,
                targets.Count == 1 ? Loc.T("1 palier") : Loc.F("{0} paliers", targets.Count),
                plan.SoldPercent.ToString("0.##", Fmt.Culture) + Fmt.PercentSign,
                _cur.Money(plan.ProceedsUsd), _cur.SignedMoney(plan.GainUsd), (double)plan.GainUsd,
                next is null ? Loc.T("tous atteints") : $"{_cur.Price(next.PriceUsd)} ({Fmt.Pct(next.DistancePct)})"));
        }
        Overview = rows.OrderByDescending(r => r.Symbol == Selected?.Asset.Symbol).ThenBy(r => r.Symbol).ToList();
        OverviewSummary = rows.Count == 0
            ? Loc.T("Aucun palier enregistré pour l'instant.")
            : Loc.F("Si tous les paliers sont atteints : {0} encaissés, plus-value {1}.", _cur.Money(proceeds), _cur.SignedMoney(gain));
    }

    /// <summary>Sélectionne une crypto depuis la synthèse.</summary>
    public void SelectAsset(int assetId)
    {
        if (Positions.FirstOrDefault(p => p.Asset.Id == assetId) is { } p) Selected = p;
    }
}

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.Services;

/// <summary>Ligne libellé / valeur de la fiche. Tone : signe pour la couleur (0 = neutre).</summary>
public sealed record SheetLine(string Label, string Value, double Tone = 0);

/// <summary>Lien externe de la fiche (site officiel, explorateur…).</summary>
public sealed record SheetLink(string Label, string Url, IRelayCommand Open);

/// <summary>
/// Fiche d'informations d'une crypto de l'onglet Marché (partagée par les applications Windows et Android) :
/// cours et variations, capitalisation, offre en circulation, records, votre position, description, liens
/// et historique des prix (1 an, données CoinGecko). Avec CoinMarketCap (offre gratuite), pas d'historique ni de records.
/// </summary>
public sealed partial class CoinSheet : ObservableObject
{
    /// <summary>Ouvre une adresse web dans le navigateur (fourni par chaque application).</summary>
    public static Action<string>? OpenUrl { get; set; }

    private readonly MarketRow _row;
    private readonly MarketCoin? _coin;
    private readonly string _source;
    private readonly string _currency;
    private readonly PublicMarketClient _gecko;
    private readonly PortfolioService _service;
    private readonly DisplayCurrency _display;
    private CoinDetails? _details;

    public CoinSheet(MarketRow row, MarketCoin? coin, string source, string currency, PublicMarketClient gecko, PortfolioService service, DisplayCurrency display)
    {
        _row = row;
        _coin = coin;
        _source = source;
        _currency = currency;
        _gecko = gecko;
        _service = service;
        _display = display;
        Sym = currency == "eur" ? "€" : "$";
        RangeCommand = new RelayCommand<string>(d => { if (int.TryParse(d, out var days)) RangeDays = days; });
        Build();
    }

    public string Sym { get; }
    public string Name => _row.Name;
    public string Symbol => _row.Symbol;
    public string? ImageUrl => _row.ImageUrl;
    public string RankText => _row.Rank == "—" ? "" : Loc.F("Rang n° {0}", _row.Rank);
    public string Price => _row.Price;
    public string Change24h => Loc.F("{0} sur 24 h", _row.Change24h);
    public double Change24hValue => _row.Change24hValue;
    public string SourceText => Loc.F("Source : {0}", _source) + (_source == "CoinMarketCap" ? Loc.T(" (offre gratuite : pas d'historique des prix)") : "");
    public IRelayCommand<string> RangeCommand { get; }

    [ObservableProperty] private bool _isLoading = true;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private IReadOnlyList<SheetLine> _changes = [];
    [ObservableProperty] private IReadOnlyList<SheetLine> _stats = [];
    [ObservableProperty] private IReadOnlyList<SheetLink> _links = [];
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private string _categories = "";
    [ObservableProperty] private string _holding = "";
    [ObservableProperty] private IReadOnlyList<(DateTime Time, double Price)> _chart = [];
    [ObservableProperty] private bool _hasChart;
    [ObservableProperty] private int _rangeDays = 90;
    [ObservableProperty] private string _chartTitle = "";

    partial void OnRangeDaysChanged(int value) => BuildChart();

    public async Task LoadAsync()
    {
        try
        {
            if (_source == "CoinMarketCap" && int.TryParse(_row.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var cmcId))
                _details = await _service.Market.GetInfoAsync(cmcId, _coin);
            else
                _details = await _gecko.GetDetailsAsync(_row.Id, _currency);
        }
        catch (Exception ex)
        {
            Error = Loc.F("Informations détaillées indisponibles : {0}", ex.Message);
        }
        finally
        {
            IsLoading = false;
            Build();
        }
    }

    private void Build()
    {
        var d = _details;
        var c = _coin;
        var ch = new List<SheetLine>
        {
            new("1 h", _row.Change1h, _row.Change1hValue),
            new(Loc.T("24 h"), _row.Change24h, _row.Change24hValue),
            new(Loc.T("7 jours"), _row.Change7d, _row.Change7dValue),
        };
        var c30 = d?.Change30d ?? c?.Change30d;
        if (c30 is not null) ch.Add(new(Loc.T("30 jours"), Fmt.RawPct(c30), c30.Value));
        if (c?.Change90d is { } c90) ch.Add(new(Loc.T("90 jours"), Fmt.RawPct(c90), c90));
        if (d?.Change1y is { } c1y) ch.Add(new(Loc.T("1 an"), Fmt.RawPct(c1y), c1y));
        Changes = ch;

        var st = new List<SheetLine>
        {
            new(Loc.T("Capitalisation"), MarketBoard.Compact(c?.MarketCap, Sym)),
            new(Loc.T("Volume 24 h"), MarketBoard.Compact(c?.Volume24h, Sym)),
        };
        if ((d?.FullyDilutedValuation ?? c?.FullyDilutedValuation) is { } fdv) st.Add(new(Loc.T("Valorisation totale (diluée)"), MarketBoard.Compact(fdv, Sym)));
        if (_row.Range24h != "—") st.Add(new(Loc.T("Plus bas / haut 24 h"), _row.Range24h));
        var circ = d?.CirculatingSupply ?? c?.CirculatingSupply;
        var max = d?.MaxSupply ?? c?.MaxSupply;
        var total = d?.TotalSupply ?? c?.TotalSupply;
        if (circ is { } cs)
            st.Add(new(Loc.T("En circulation"), Supply(cs) + (max is > 0 ? Loc.F(" ({0:P0} du maximum)", (double)(cs / max.Value)) : "")));
        if (total is { } ts && ts != circ) st.Add(new(Loc.T("Offre totale"), Supply(ts)));
        st.Add(new(Loc.T("Offre maximale"), max is { } ms && ms > 0 ? Supply(ms) : Loc.T("illimitée / non définie")));
        if (d?.Ath is { } ath)
            st.Add(new(Loc.T("Record historique"), Fmt.WithSymbol(ath, Sym, Fmt.Price) + (d.AthDate is { } ad ? Loc.F(" le {0:dd/MM/yyyy}", ad.ToLocalTime()) : ""), 0));
        if (d?.AthChangePct is { } dist) st.Add(new(Loc.T("Écart avec le record"), Fmt.RawPct(dist), dist));
        if (d?.Atl is { } atl)
            st.Add(new(Loc.T("Plus bas historique"), Fmt.WithSymbol(atl, Sym, Fmt.Price) + (d.AtlDate is { } ld ? Loc.F(" le {0:dd/MM/yyyy}", ld.ToLocalTime()) : "")));
        if (d?.Since is { } since) st.Add(new(Loc.T("Lancement"), since.ToString("MMMM yyyy", Fmt.Culture)));
        Stats = st;

        Description = d?.Description ?? (IsLoading ? Loc.T("Chargement…") : Loc.T("Pas de description disponible."));
        Categories = d is null || d.Categories.Count == 0 ? "" : string.Join(" · ", d.Categories);
        Links = d is null ? [] : d.Links.Select(l => new SheetLink(l.Label, l.Url, new RelayCommand(() => OpenUrl?.Invoke(l.Url)))).ToList();

        var pos = _service.Result.Open.FirstOrDefault(p => string.Equals(p.Asset.Symbol, _row.Symbol, StringComparison.OrdinalIgnoreCase));
        Holding = pos is null ? "" :
            Loc.F("Vous détenez {0} {1} · valeur {2} · prix moyen {3} · plus/moins-value {4} ({5})", Fmt.Qty(pos.Units), pos.Asset.Symbol,
                _display.Money(pos.ValueUsd), _display.Price(pos.AvgPriceUsd), _display.SignedMoney(pos.UnrealizedPnlUsd), Fmt.Pct(pos.UnrealizedPct));
        BuildChart();
    }

    private void BuildChart()
    {
        var all = _details?.History ?? [];
        var from = DateTime.UtcNow.AddDays(-RangeDays);
        Chart = all.Where(p => p.Time >= from).ToList();
        HasChart = Chart.Count >= 2;
        ChartTitle = Loc.T(RangeDays switch { 30 => "Cours sur 30 jours", 90 => "Cours sur 3 mois", _ => "Cours sur 1 an" });
    }

    private string Supply(decimal v)
    {
        var a = Math.Abs(v);
        var s = a >= 1_000_000_000m ? (v / 1_000_000_000m).ToString("N2", Fmt.Culture) + (Loc.IsEnglish ? " B" : " Md")
              : a >= 1_000_000m ? (v / 1_000_000m).ToString("N2", Fmt.Culture) + " M"
              : v.ToString("N0", Fmt.Culture);
        return s + " " + _row.Symbol;
    }
}

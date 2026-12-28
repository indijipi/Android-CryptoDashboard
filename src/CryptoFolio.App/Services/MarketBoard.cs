using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.Services;

/// <summary>Indicateur du bandeau « Marché ». Tone : signe pour la couleur.</summary>
public sealed record MarketKpi(string Title, string Value, string Sub, double Tone);

/// <summary>Ligne du classement.</summary>
public sealed record MarketRow(
    string Id, string Rank, string Symbol, string Name, string? ImageUrl, string Price,
    string Change1h, double Change1hValue, string Change24h, double Change24hValue, string Change7d, double Change7dValue,
    string MarketCap, string Volume, string Range24h, string Ath, bool IsHeld, IReadOnlyList<double> Spark)
{
    public string HeldText => IsHeld ? Loc.T("détenue") : "";
}

/// <summary>
/// Onglet « Marché » partagé par les applications Windows et Android : classement des 100 premières cryptos,
/// vue globale et indice Fear &amp; Greed. Source : CoinMarketCap si une clé API est enregistrée, sinon données
/// publiques CoinGecko (pas de clé nécessaire). Si CoinMarketCap ne répond pas, CoinGecko prend le relais.
/// </summary>
public sealed partial class MarketBoard : ObservableObject
{
    private readonly PublicMarketClient _client;
    private readonly PortfolioService _service;
    private readonly DisplayCurrency _currency;
    private MarketSnapshot? _data;
    private MarketSnapshot? _cmcCache;
    private bool _loadRunning;
    private Dictionary<string, MarketCoin> _coins = [];

    private static readonly string[] SortOptionsFr = ["Capitalisation", "Hausse 24 h", "Baisse 24 h", "Hausse 7 j", "Baisse 7 j", "Volume 24 h"];
    private static readonly string[] FilterOptionsFr = ["Top 100", "Mes cryptos"];

    /// <summary>Tris proposés, dans la langue de l'interface (même ordre que <see cref="SortIndex"/>).</summary>
    public static string[] SortOptions => [.. SortOptionsFr.Select(Loc.T)];
    /// <summary>Filtres proposés, dans la langue de l'interface (même ordre que <see cref="FilterIndex"/>).</summary>
    public static string[] FilterOptions => [.. FilterOptionsFr.Select(Loc.T)];

    public MarketBoard(PublicMarketClient client, PortfolioService service, DisplayCurrency currency)
    {
        _client = client;
        _service = service;
        _currency = currency;
        RefreshCommand = new AsyncRelayCommand(() => LoadAsync(force: true));
        OpenCommand = new RelayCommand<MarketRow>(row => { if (row is not null) SheetOpened?.Invoke(OpenSheet(row)); });
        currency.Changed += (_, _) => { if (_data is not null && _data.Currency != CurrencyCode) _ = LoadAsync(force: false); };
        service.Changed += (_, _) => Build();
    }

    public IAsyncRelayCommand RefreshCommand { get; }
    /// <summary>Ouvre la fiche d'une crypto (Android : touche sur une ligne). L'écran affiche la fiche reçue par <see cref="SheetOpened"/>.</summary>
    public IRelayCommand<MarketRow> OpenCommand { get; }
    public event Action<CoinSheet>? SheetOpened;
    public IReadOnlyList<string> Sorts => SortOptions;
    public IReadOnlyList<string> Filters => FilterOptions;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private string _updated = "";
    [ObservableProperty] private IReadOnlyList<MarketKpi> _kpis = [];
    [ObservableProperty] private IReadOnlyList<MarketRow> _rows = [];
    [ObservableProperty] private IReadOnlyList<MarketRow> _gainers = [];
    [ObservableProperty] private IReadOnlyList<MarketRow> _losers = [];
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private int _sortIndex;
    [ObservableProperty] private int _filterIndex;
    [ObservableProperty] private string _footer = "";

    partial void OnSearchChanged(string value) => Build();
    partial void OnSortIndexChanged(int value) { OnPropertyChanged(nameof(SortLabel)); Build(); }
    partial void OnFilterIndexChanged(int value) { OnPropertyChanged(nameof(FilterLabel)); Build(); }

    public string SortLabel => Loc.F("Tri : {0}", Loc.T(SortOptionsFr[Math.Clamp(SortIndex, 0, SortOptionsFr.Length - 1)])) + " ▾";
    public string FilterLabel => Loc.T(FilterOptionsFr[Math.Clamp(FilterIndex, 0, FilterOptionsFr.Length - 1)]) + " ▾";

    private string CurrencyCode => _currency.IsEur ? "eur" : "usd";

    /// <summary>Vrai si une clé CoinMarketCap est enregistrée : l'onglet utilise alors CoinMarketCap.</summary>
    public bool UseCmc => !string.IsNullOrWhiteSpace(_service.Market.ApiKey);
    private string WantedSource => UseCmc ? "CoinMarketCap" : "CoinGecko";
    private string Sym => _data?.Currency == "eur" ? "€" : "$";

    /// <summary>Premier affichage de l'onglet : charge les données si elles sont absentes ou anciennes.</summary>
    public Task EnsureLoadedAsync() =>
        _data is null || _data.Currency != CurrencyCode || _data.Source != WantedSource || DateTime.UtcNow - _data.FetchedUtc > TimeSpan.FromMinutes(5)
            ? LoadAsync(force: false) : Task.CompletedTask;

    public async Task LoadAsync(bool force)
    {
        // Garde distincte de IsLoading : sur Android, « tirer pour actualiser » met IsLoading à vrai avant l'appel.
        if (_loadRunning) return;
        _loadRunning = true;
        IsLoading = true;
        Error = "";
        try
        {
            if (UseCmc)
            {
                try { _data = await GetCmcAsync(force); }
                catch (Exception ex)
                {
                    // Clé invalide, crédits épuisés, pas de réponse… : on bascule sur les données publiques.
                    _data = await _client.GetAsync(CurrencyCode, 100, force);
                    Error = Loc.F("CoinMarketCap indisponible ({0}) : données CoinGecko affichées.", ex.Message.TrimEnd('.'));
                }
            }
            else _data = await _client.GetAsync(CurrencyCode, 100, force);
            _coins = _data.Coins.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            Build();
        }
        catch (MarketDataException ex) { Error = ex.Message; }
        catch (Exception ex) { Error = Loc.F("Données de marché indisponibles : {0}", ex.Message); }
        finally { _loadRunning = false; IsLoading = false; }
    }

    /// <summary>
    /// Données CoinMarketCap (offre gratuite) : classement (1 crédit), vue globale (1 crédit), Fear &amp; Greed (1 crédit).
    /// Gardées 5 minutes (60 s après un « Actualiser ») pour économiser les crédits.
    /// </summary>
    private async Task<MarketSnapshot> GetCmcAsync(bool force)
    {
        var cur = CurrencyCode;
        if (_cmcCache is { } c && c.Currency == cur
            && (DateTime.UtcNow - c.FetchedUtc < PublicMarketClient.MinInterval || !force && DateTime.UtcNow - c.FetchedUtc < TimeSpan.FromMinutes(5)))
            return c;
        var cmc = _service.Market;
        var coins = await cmc.GetListingsAsync(cur, 100);
        MarketGlobal? global = null;
        FearGreed? fng = null;
        try { global = await cmc.GetGlobalMetricsAsync(cur); } catch { /* secondaire */ }
        try { fng = await cmc.GetFearGreedAsync(); } catch { /* secondaire */ }
        return _cmcCache = new MarketSnapshot(coins, global, fng, cur, DateTime.UtcNow, "CoinMarketCap");
    }

    /// <summary>Fiche d'informations de la crypto choisie (chargée en arrière-plan).</summary>
    public CoinSheet OpenSheet(MarketRow row)
    {
        var coin = _coins.GetValueOrDefault(row.Id);
        var sheet = new CoinSheet(row, coin, _data?.Source ?? "CoinGecko", _data?.Currency ?? CurrencyCode, _client, _service, _currency);
        _ = sheet.LoadAsync();
        return sheet;
    }

    private void Build()
    {
        if (_data is not { } d) return;
        var sym = Sym;
        Updated = Loc.F("Données {0} · {1}", d.Source, Fmt.Ago(d.FetchedUtc));

        var kpis = new List<MarketKpi>();
        if (d.Global is { } g)
        {
            kpis.Add(new(Loc.T("Capitalisation totale"), Compact(g.TotalMarketCap, sym), Loc.F("{0} sur 24 h", Fmt.RawPct(g.MarketCapChange24h)), g.MarketCapChange24h ?? 0));
            kpis.Add(new(Loc.T("Volume 24 h"), Compact(g.TotalVolume, sym), g.ActiveCoins is { } n ? Loc.F("{0:N0} cryptos suivies", n) : "", 0));
            kpis.Add(new(Loc.T("Dominance BTC"), g.BtcDominance is { } b ? b.ToString("N1", Fmt.Culture) + Fmt.PercentSign : "—",
                g.EthDominance is { } e ? "ETH " + e.ToString("N1", Fmt.Culture) + Fmt.PercentSign : "", 0));
        }
        if (d.FearGreed is { } f)
            kpis.Add(new("Fear & Greed", f.Value.ToString(Fmt.Culture) + " / 100", f.Classification, f.Value >= 56 ? 1 : f.Value <= 44 ? -1 : 0));
        var btc = d.Coins.FirstOrDefault(c => c.Id is "bitcoin" or "1"); // identifiant CoinGecko ou CoinMarketCap
        if (btc is not null)
            kpis.Add(new("Bitcoin", Price(btc.Price, sym), Loc.F("{0} sur 24 h", Fmt.RawPct(btc.Change24h)), btc.Change24h ?? 0));
        Kpis = kpis;

        var held = _service.Result.Open.Select(p => p.Asset.Symbol.ToUpperInvariant()).ToHashSet();
        var all = d.Coins.Select(c => ToRow(c, sym, held.Contains(c.Symbol))).ToList();
        var byId = d.Coins.Zip(all).ToList();

        Gainers = byId.Where(x => x.First.Change24h is not null).OrderByDescending(x => x.First.Change24h).Take(5).Select(x => x.Second).ToList();
        Losers = byId.Where(x => x.First.Change24h is not null).OrderBy(x => x.First.Change24h).Take(5).Select(x => x.Second).ToList();

        IEnumerable<(MarketCoin c, MarketRow r)> q = byId;
        if (FilterIndex == 1) q = q.Where(x => x.r.IsHeld);
        var s = Search.Trim();
        if (s.Length > 0)
            q = q.Where(x => x.c.Symbol.Contains(s, StringComparison.OrdinalIgnoreCase) || x.c.Name.Contains(s, StringComparison.OrdinalIgnoreCase));
        q = SortIndex switch
        {
            1 => q.OrderByDescending(x => x.c.Change24h ?? double.MinValue),
            2 => q.OrderBy(x => x.c.Change24h ?? double.MaxValue),
            3 => q.OrderByDescending(x => x.c.Change7d ?? double.MinValue),
            4 => q.OrderBy(x => x.c.Change7d ?? double.MaxValue),
            5 => q.OrderByDescending(x => x.c.Volume24h ?? 0),
            _ => q.OrderBy(x => x.c.Rank ?? int.MaxValue),
        };
        Rows = q.Select(x => x.r).ToList();
        var heldCount = all.Count(r => r.IsHeld);
        Footer = Loc.F("{0} cryptos affichées · {1} de vos cryptos sont dans le top 100", Rows.Count, heldCount) +
                 (heldCount < held.Count ? Loc.F(" ({0} hors classement)", held.Count - heldCount) : "");
    }

    private static MarketRow ToRow(MarketCoin c, string sym, bool held)
    {
        var range = c.Low24h is { } lo && c.High24h is { } hi
            ? Loc.IsEnglish ? $"{Fmt.WithSymbol(lo, sym, Fmt.Price)} – {Fmt.WithSymbol(hi, sym, Fmt.Price)}" : $"{Fmt.Price(lo)} – {Fmt.Price(hi)} {sym}"
            : "—";
        var ath = c.Ath is { } a ? $"{Fmt.WithSymbol(a, sym, Fmt.Price)} ({Fmt.RawPct(c.AthChangePct)})" : "—";
        return new MarketRow(c.Id, c.Rank?.ToString(Fmt.Culture) ?? "—", c.Symbol, c.Name, c.ImageUrl, Price(c.Price, sym),
            Fmt.RawPct(c.Change1h), c.Change1h ?? 0, Fmt.RawPct(c.Change24h), c.Change24h ?? 0, Fmt.RawPct(c.Change7d), c.Change7d ?? 0,
            Compact(c.MarketCap, sym), Compact(c.Volume24h, sym), range, ath, held, Downsample(c.Sparkline7d, 42));
    }

    private static string Price(decimal? v, string sym) => v is { } p ? Fmt.WithSymbol(p, sym, Fmt.Price) : "—";

    /// <summary>Montant abrégé : « 1 974 Md € », « 28,9 Md $ », « 512 M $ » (anglais : « €1,974B », « $28.9B », « $512M »).</summary>
    public static string Compact(decimal? v, string sym)
    {
        if (v is not { } x) return "—";
        var a = Math.Abs(x);
        var (n, format, unit) = a switch
        {
            >= 100_000_000_000m => (x / 1_000_000_000m, "N0", Loc.IsEnglish ? "B" : "Md"),
            >= 1_000_000_000m => (x / 1_000_000_000m, "N1", Loc.IsEnglish ? "B" : "Md"),
            >= 1_000_000m => (x / 1_000_000m, "N1", "M"),
            _ => (x, "N0", ""),
        };
        if (Loc.IsEnglish) return Fmt.WithSymbol(n, sym, y => y.ToString(format, Fmt.Culture)) + unit;
        return n.ToString(format, Fmt.Culture) + (unit.Length > 0 ? " " + unit : "") + " " + sym;
    }

    /// <summary>Réduit la courbe 7 jours (≈ 168 points horaires) pour un mini-graphique léger.</summary>
    private static IReadOnlyList<double> Downsample(IReadOnlyList<double> src, int n)
    {
        if (src.Count <= n) return src;
        var r = new double[n];
        for (var i = 0; i < n; i++) r[i] = src[(int)Math.Round(i * (src.Count - 1) / (double)(n - 1))];
        return r;
    }
}

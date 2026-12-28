using System.Globalization;
using System.Text.Json;
using CryptoFolio.Core.Localization;

namespace CryptoFolio.Core.Market;

/// <summary>Une crypto du classement par capitalisation (données publiques CoinGecko).</summary>
public sealed record MarketCoin(
    string Id, string Symbol, string Name, int? Rank, string? ImageUrl,
    decimal? Price, decimal? MarketCap, decimal? Volume24h,
    double? Change1h, double? Change24h, double? Change7d,
    decimal? High24h, decimal? Low24h, decimal? Ath, double? AthChangePct,
    IReadOnlyList<double> Sparkline7d)
{
    public double? Change30d { get; init; }
    public double? Change90d { get; init; }
    public decimal? CirculatingSupply { get; init; }
    public decimal? TotalSupply { get; init; }
    public decimal? MaxSupply { get; init; }
    public decimal? FullyDilutedValuation { get; init; }
}

/// <summary>Vue d'ensemble du marché.</summary>
public sealed record MarketGlobal(decimal? TotalMarketCap, decimal? TotalVolume, double? MarketCapChange24h,
    double? BtcDominance, double? EthDominance, int? ActiveCoins);

/// <summary>Indice « Fear &amp; Greed » (0 = peur extrême, 100 = avidité extrême).</summary>
public sealed record FearGreed(int Value, string Classification);

public sealed record MarketSnapshot(IReadOnlyList<MarketCoin> Coins, MarketGlobal? Global, FearGreed? FearGreed, string Currency, DateTime FetchedUtc,
    string Source = "CoinGecko");

/// <summary>Fiche d'informations d'une crypto (description, liens, records, offre en circulation, historique).</summary>
public sealed record CoinDetails(
    string? Description, IReadOnlyList<(string Label, string Url)> Links, IReadOnlyList<string> Categories,
    decimal? Ath, DateTime? AthDate, double? AthChangePct, decimal? Atl, DateTime? AtlDate,
    double? Change30d, double? Change1y, decimal? CirculatingSupply, decimal? TotalSupply, decimal? MaxSupply, decimal? FullyDilutedValuation,
    DateTime? Since, IReadOnlyList<(DateTime Time, double Price)> History);

public sealed class MarketDataException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Données de marché publiques, sans clé API ni compte : classement CoinGecko (cours, variations 1 h / 24 h / 7 j,
/// capitalisation, volume, mini-graphique 7 jours), vue globale du marché et indice Fear &amp; Greed (alternative.me).
/// Aucune donnée personnelle n'est envoyée. L'accès gratuit est limité à quelques appels par minute :
/// les résultats sont gardés en cache 60 secondes.
/// </summary>
public sealed class PublicMarketClient(HttpClient http)
{
    private const string CoinGecko = "https://api.coingecko.com/api/v3/";
    private const string FearGreedUrl = "https://api.alternative.me/fng/?limit=1";
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(60);

    private MarketSnapshot? _cache;

    public MarketSnapshot? Last => _cache;

    /// <summary>Classement (jusqu'à 250 cryptos) dans la devise demandée (« usd » ou « eur »).</summary>
    public async Task<MarketSnapshot> GetAsync(string currency, int count = 100, bool force = false, CancellationToken ct = default)
    {
        currency = currency.ToLowerInvariant();
        if (_cache is { } c && c.Currency == currency && c.Coins.Count >= count && (DateTime.UtcNow - c.FetchedUtc < MinInterval || !force && DateTime.UtcNow - c.FetchedUtc < TimeSpan.FromMinutes(5)))
            return c;

        var coinsTask = GetCoinsAsync(currency, count, ct);
        var globalTask = Safe(() => GetGlobalAsync(currency, ct));
        var fngTask = Safe(() => GetFearGreedAsync(ct));
        var coins = await coinsTask;
        var snapshot = new MarketSnapshot(coins, await globalTask, await fngTask, currency, DateTime.UtcNow);
        _cache = snapshot;
        return snapshot;
    }

    private static async Task<T?> Safe<T>(Func<Task<T>> f) where T : class
    {
        try { return await f(); }
        catch { return null; } // données secondaires : leur absence ne bloque pas l'écran
    }

    /// <summary>Nombre de nouveaux essais après un refus « trop de demandes » (429) de l'accès gratuit.</summary>
    public int RateLimitRetries { get; set; } = 2;

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.UserAgent.ParseAdd("CryptoFolio/1.5");
            req.Headers.Accept.ParseAdd("application/json");
            HttpResponseMessage resp;
            try { resp = await http.SendAsync(req, ct); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                throw new MarketDataException(Loc.T("Pas de connexion au service de données de marché."), ex);
            }
            if ((int)resp.StatusCode == 429 && attempt < RateLimitRetries)
            {
                // Accès gratuit limité à quelques appels par minute : on patiente puis on réessaie.
                var wait = resp.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(attempt == 0 ? 15 : 30);
                resp.Dispose();
                await Task.Delay(wait > TimeSpan.FromSeconds(60) ? TimeSpan.FromSeconds(60) : wait, ct);
                continue;
            }
            return await ReadJsonAsync(resp, ct);
        }
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        using (resp)
        {
            if ((int)resp.StatusCode == 429)
                throw new MarketDataException(Loc.T("Trop de demandes au service gratuit de données de marché : réessayez dans une minute."));
            if (!resp.IsSuccessStatusCode)
                throw new MarketDataException(Loc.F("Le service de données de marché a répondu {0}.", (int)resp.StatusCode));
            var stream = await resp.Content.ReadAsStreamAsync(ct);
            return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        }
    }

    public async Task<IReadOnlyList<MarketCoin>> GetCoinsAsync(string currency, int count, CancellationToken ct = default)
    {
        count = Math.Clamp(count, 1, 250);
        var url = $"{CoinGecko}coins/markets?vs_currency={currency}&order=market_cap_desc&per_page={count}&page=1" +
                  "&sparkline=true&price_change_percentage=1h,24h,7d,30d";
        using var doc = await GetJsonAsync(url, ct);
        return ParseCoins(doc.RootElement);
    }

    /// <summary>Cours en USD d'une liste de cryptos désignées par leur identifiant CoinGecko (250 par appel au plus).</summary>
    public async Task<IReadOnlyList<MarketCoin>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        var all = new List<MarketCoin>();
        foreach (var chunk in ids.Where(i => !string.IsNullOrWhiteSpace(i)).Distinct().Chunk(200))
        {
            var url = $"{CoinGecko}coins/markets?vs_currency=usd&ids={Uri.EscapeDataString(string.Join(',', chunk))}&per_page=250&page=1" +
                      "&sparkline=false&price_change_percentage=24h,7d";
            using var doc = await GetJsonAsync(url, ct);
            all.AddRange(ParseCoins(doc.RootElement));
        }
        return all;
    }

    /// <summary>Toutes les cryptos CoinGecko qui portent l'un de ces symboles (pour retrouver l'identifiant d'un actif).</summary>
    public async Task<IReadOnlyList<MarketCoin>> GetBySymbolsAsync(IEnumerable<string> symbols, CancellationToken ct = default)
    {
        var all = new List<MarketCoin>();
        foreach (var chunk in symbols.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim().ToLowerInvariant()).Distinct().Chunk(50))
        {
            var url = $"{CoinGecko}coins/markets?vs_currency=usd&symbols={Uri.EscapeDataString(string.Join(',', chunk))}&include_tokens=all" +
                      "&per_page=250&page=1&sparkline=false&price_change_percentage=24h,7d";
            using var doc = await GetJsonAsync(url, ct);
            all.AddRange(ParseCoins(doc.RootElement));
        }
        return all;
    }

    /// <summary>
    /// Choisit la crypto CoinGecko correspondant à un actif : même symbole, nom identique de préférence,
    /// sinon la plus grosse capitalisation (évite les copies et jetons homonymes).
    /// </summary>
    public static MarketCoin? PickMatch(string symbol, string? name, IEnumerable<MarketCoin> candidates)
    {
        var same = candidates.Where(c => string.Equals(c.Symbol, symbol.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (same.Count == 0) return null;
        static string Norm(string? s) => new string((s ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        var byName = same.Where(c => Norm(c.Name) == Norm(name) && Norm(name).Length > 0).ToList();
        var pool = byName.Count > 0 ? byName : same;
        return pool.OrderBy(c => c.Rank ?? int.MaxValue).ThenByDescending(c => c.MarketCap ?? 0).First();
    }

    /// <summary>Historique quotidien du cours en USD (365 jours au plus avec l'accès gratuit).</summary>
    public async Task<IReadOnlyList<(DateTime Time, double Price)>> GetUsdHistoryAsync(string id, int days, CancellationToken ct = default)
    {
        using var doc = await GetJsonAsync($"{CoinGecko}coins/{Uri.EscapeDataString(id)}/market_chart?vs_currency=usd&days={Math.Clamp(days, 1, 365)}&interval=daily", ct);
        return ParseChart(doc.RootElement);
    }

    /// <summary>Recherche d'une crypto par nom ou symbole.</summary>
    public async Task<IReadOnlyList<CoinInfo>> SearchAsync(string query, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        using var doc = await GetJsonAsync($"{CoinGecko}search?query={Uri.EscapeDataString(query.Trim())}", ct);
        return ParseSearch(doc.RootElement);
    }

    public static IReadOnlyList<CoinInfo> ParseSearch(JsonElement root)
    {
        if (!root.TryGetProperty("coins", out var coins) || coins.ValueKind != JsonValueKind.Array) return [];
        return coins.EnumerateArray()
            .Select(c => new CoinInfo(0, Str(c, "name") ?? "", (Str(c, "symbol") ?? "").ToUpperInvariant(), Int(c, "market_cap_rank"))
            {
                GeckoId = Str(c, "id"),
                ImageUrl = Str(c, "large") ?? Str(c, "thumb"),
            })
            .Where(c => !string.IsNullOrEmpty(c.GeckoId))
            .OrderBy(c => c.Rank ?? int.MaxValue)
            .Take(30)
            .ToList();
    }

    /// <summary>Identifiants CoinGecko du bitcoin et de l'EURC (stablecoin euro : son cours en USD donne le taux EUR/USD).</summary>
    public const string BitcoinId = "bitcoin", EurcId = "euro-coin";

    /// <summary>Cours du bitcoin en USD et en EUR : leur rapport donne le taux EUR/USD.</summary>
    public async Task<(decimal? BtcUsd, decimal? EurUsd)> GetBtcAndEurAsync(CancellationToken ct = default)
    {
        using var doc = await GetJsonAsync($"{CoinGecko}simple/price?ids=bitcoin&vs_currencies=usd,eur", ct);
        return ParseBtcAndEur(doc.RootElement);
    }

    public static (decimal? BtcUsd, decimal? EurUsd) ParseBtcAndEur(JsonElement root)
    {
        if (!root.TryGetProperty("bitcoin", out var b) || b.ValueKind != JsonValueKind.Object) return (null, null);
        var usd = Dec(b, "usd");
        var eur = Dec(b, "eur");
        return (usd, usd is > 0 && eur is > 0 ? Math.Round(usd.Value / eur.Value, 6) : null);
    }

    public static IReadOnlyList<MarketCoin> ParseCoins(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array) throw new MarketDataException(Loc.T("Réponse inattendue du service de données de marché."));
        var list = new List<MarketCoin>();
        foreach (var e in root.EnumerateArray())
        {
            var spark = new List<double>();
            if (e.TryGetProperty("sparkline_in_7d", out var s) && s.ValueKind == JsonValueKind.Object
                && s.TryGetProperty("price", out var prices) && prices.ValueKind == JsonValueKind.Array)
                foreach (var p in prices.EnumerateArray())
                    if (p.ValueKind == JsonValueKind.Number) spark.Add(p.GetDouble());
            list.Add(new MarketCoin(
                Str(e, "id") ?? "", (Str(e, "symbol") ?? "").ToUpperInvariant(), Str(e, "name") ?? "",
                Int(e, "market_cap_rank"), Str(e, "image"),
                Dec(e, "current_price"), Dec(e, "market_cap"), Dec(e, "total_volume"),
                Dbl(e, "price_change_percentage_1h_in_currency"),
                Dbl(e, "price_change_percentage_24h_in_currency") ?? Dbl(e, "price_change_percentage_24h"),
                Dbl(e, "price_change_percentage_7d_in_currency"),
                Dec(e, "high_24h"), Dec(e, "low_24h"), Dec(e, "ath"), Dbl(e, "ath_change_percentage"),
                spark)
            {
                Change30d = Dbl(e, "price_change_percentage_30d_in_currency"),
                CirculatingSupply = Dec(e, "circulating_supply"),
                TotalSupply = Dec(e, "total_supply"),
                MaxSupply = Dec(e, "max_supply"),
                FullyDilutedValuation = Dec(e, "fully_diluted_valuation"),
            });
        }
        return list;
    }

    public async Task<MarketGlobal> GetGlobalAsync(string currency, CancellationToken ct = default)
    {
        using var doc = await GetJsonAsync(CoinGecko + "global", ct);
        return ParseGlobal(doc.RootElement, currency);
    }

    public static MarketGlobal ParseGlobal(JsonElement root, string currency)
    {
        var d = root.TryGetProperty("data", out var data) ? data : root;
        decimal? ByCur(string prop) => d.TryGetProperty(prop, out var o) && o.ValueKind == JsonValueKind.Object ? Dec(o, currency) : null;
        double? Pct(string sym) => d.TryGetProperty("market_cap_percentage", out var o) && o.ValueKind == JsonValueKind.Object ? Dbl(o, sym) : null;
        return new MarketGlobal(ByCur("total_market_cap"), ByCur("total_volume"), Dbl(d, "market_cap_change_percentage_24h_usd"),
            Pct("btc"), Pct("eth"), Int(d, "active_cryptocurrencies"));
    }

    /// <summary>Fiche CoinGecko : description (en français si disponible), liens, records, offre, historique 1 an.</summary>
    private readonly Dictionary<string, (DateTime At, CoinDetails Details)> _details = [];

    public async Task<CoinDetails> GetDetailsAsync(string id, string currency, CancellationToken ct = default)
    {
        currency = currency.ToLowerInvariant();
        var key = id + "|" + currency;
        // Fiches gardées 10 minutes : l'accès gratuit est limité à quelques demandes par minute.
        if (_details.TryGetValue(key, out var cached) && DateTime.UtcNow - cached.At < TimeSpan.FromMinutes(10) && cached.Details.History.Count > 0)
            return cached.Details;
        var safeId = Uri.EscapeDataString(id);
        using var doc = await GetJsonAsync($"{CoinGecko}coins/{safeId}?localization=true&tickers=false&market_data=true&community_data=false&developer_data=false&sparkline=false", ct);
        IReadOnlyList<(DateTime, double)> history = [];
        try
        {
            using var chart = await GetJsonAsync($"{CoinGecko}coins/{safeId}/market_chart?vs_currency={currency}&days=365", ct);
            history = ParseChart(chart.RootElement);
        }
        catch (MarketDataException) { /* fiche affichée sans graphique */ }
        var details = ParseDetails(doc.RootElement, currency, history);
        _details[key] = (DateTime.UtcNow, details);
        return details;
    }

    public static CoinDetails ParseDetails(JsonElement r, string currency, IReadOnlyList<(DateTime, double)> history)
    {
        string? desc = null;
        if (r.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.Object)
            desc = (Loc.IsEnglish ? new[] { Str(d, "en"), Str(d, "fr") } : new[] { Str(d, "fr"), Str(d, "en") }).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
        var links = new List<(string, string)>();
        if (r.TryGetProperty("links", out var l) && l.ValueKind == JsonValueKind.Object)
        {
            void AddFirst(string prop, string label)
            {
                if (l.TryGetProperty(prop, out var a) && a.ValueKind == JsonValueKind.Array)
                    foreach (var u in a.EnumerateArray())
                        if (u.ValueKind == JsonValueKind.String && u.GetString() is { Length: > 0 } s) { links.Add((label, s)); break; }
            }
            AddFirst("homepage", Loc.T("Site officiel"));
            if (Str(l, "whitepaper") is { Length: > 0 } wp) links.Add((Loc.T("Livre blanc"), wp));
            AddFirst("blockchain_site", Loc.T("Explorateur"));
            if (Str(l, "twitter_screen_name") is { Length: > 0 } tw) links.Add(("X (Twitter)", "https://x.com/" + tw));
            if (Str(l, "subreddit_url") is { Length: > 0 } rd && rd.Contains("reddit.com/r/")) links.Add(("Reddit", rd));
            if (l.TryGetProperty("repos_url", out var repos) && repos.ValueKind == JsonValueKind.Object) AddRepo(repos, links);
        }
        if (Str(r, "id") is { Length: > 0 } cid) links.Add((Loc.T("Page CoinGecko"), (Loc.IsEnglish ? "https://www.coingecko.com/en/coins/" : "https://www.coingecko.com/fr/pi%C3%A8ces/") + cid));
        var cats = r.TryGetProperty("categories", out var c) && c.ValueKind == JsonValueKind.Array
            ? c.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).Where(s => s.Length > 0).Take(6).ToList()
            : [];
        var m = r.TryGetProperty("market_data", out var md) && md.ValueKind == JsonValueKind.Object ? md : default;
        decimal? ByCur(string p) => m.ValueKind == JsonValueKind.Object && m.TryGetProperty(p, out var o) && o.ValueKind == JsonValueKind.Object ? Dec(o, currency) : null;
        double? PctCur(string p) => m.ValueKind == JsonValueKind.Object && m.TryGetProperty(p, out var o) && o.ValueKind == JsonValueKind.Object ? Dbl(o, currency) : null;
        DateTime? DateCur(string p) => m.ValueKind == JsonValueKind.Object && m.TryGetProperty(p, out var o) && o.ValueKind == JsonValueKind.Object
            && Str(o, currency) is { } s && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var dt) ? dt : null;
        decimal? Plain(string p) => m.ValueKind == JsonValueKind.Object ? Dec(m, p) : null;
        DateTime? since = Str(r, "genesis_date") is { } g && DateTime.TryParse(g, CultureInfo.InvariantCulture, DateTimeStyles.None, out var gd) ? gd : null;
        return new CoinDetails(CleanHtml(desc), links, cats,
            ByCur("ath"), DateCur("ath_date"), PctCur("ath_change_percentage"), ByCur("atl"), DateCur("atl_date"),
            PctCur("price_change_percentage_30d_in_currency"), PctCur("price_change_percentage_1y_in_currency"),
            Plain("circulating_supply"), Plain("total_supply"), Plain("max_supply"), ByCur("fully_diluted_valuation"),
            since, history);
    }

    private static void AddRepo(JsonElement repos, List<(string, string)> links)
    {
        if (repos.TryGetProperty("github", out var gh) && gh.ValueKind == JsonValueKind.Array)
            foreach (var u in gh.EnumerateArray())
                if (u.ValueKind == JsonValueKind.String && u.GetString() is { Length: > 0 } s) { links.Add((Loc.T("Code source"), s)); return; }
    }

    public static IReadOnlyList<(DateTime, double)> ParseChart(JsonElement r)
    {
        var list = new List<(DateTime, double)>();
        if (!r.TryGetProperty("prices", out var p) || p.ValueKind != JsonValueKind.Array) return list;
        foreach (var pt in p.EnumerateArray())
            if (pt.ValueKind == JsonValueKind.Array && pt.GetArrayLength() >= 2 && pt[0].ValueKind == JsonValueKind.Number && pt[1].ValueKind == JsonValueKind.Number)
                list.Add((DateTimeOffset.FromUnixTimeMilliseconds((long)pt[0].GetDouble()).UtcDateTime, pt[1].GetDouble()));
        return list;
    }

    /// <summary>Retire les balises HTML (liens) des descriptions et limite la longueur.</summary>
    public static string? CleanHtml(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = System.Text.RegularExpressions.Regex.Replace(s, "<[^>]+>", "");
        t = System.Net.WebUtility.HtmlDecode(t).Replace("\r\n", "\n").Trim();
        t = System.Text.RegularExpressions.Regex.Replace(t, "\n{3,}", "\n\n");
        return t.Length > 2500 ? t[..2500].TrimEnd() + "…" : t;
    }

    public async Task<FearGreed> GetFearGreedAsync(CancellationToken ct = default)
    {
        using var doc = await GetJsonAsync(FearGreedUrl, ct);
        var first = doc.RootElement.GetProperty("data")[0];
        var value = int.Parse(Str(first, "value") ?? "0", CultureInfo.InvariantCulture);
        return new FearGreed(value, TranslateFearGreed(value));
    }

    /// <summary>Libellé de l'indice dans la langue de l'interface.</summary>
    public static string TranslateFearGreed(int v) => v switch
    {
        <= 24 => Loc.T("Peur extrême"),
        <= 44 => Loc.T("Peur"),
        <= 55 => Loc.T("Neutre"),
        <= 75 => Loc.T("Avidité"),
        _ => Loc.T("Avidité extrême"),
    };

    private static string? Str(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int? Int(JsonElement e, string p) =>
        e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;

    private static double? Dbl(JsonElement e, string p) =>
        e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static decimal? Dec(JsonElement e, string p)
    {
        if (!e.TryGetProperty(p, out var v) || v.ValueKind != JsonValueKind.Number) return null;
        if (v.TryGetDecimal(out var d)) return d;
        var x = v.GetDouble();
        return double.IsFinite(x) && Math.Abs(x) < 7.9e27 ? (decimal)x : null;
    }
}

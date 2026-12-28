using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using CryptoFolio.Core.Localization;

namespace CryptoFolio.Core.Market;

public sealed record CoinQuote(int Id, string Name, string Symbol, int? Rank, decimal PriceUsd, double? Change24h, double? Change7d, DateTime? LastUpdatedUtc);

/// <summary>Résultat de recherche : <see cref="Id"/> est l'identifiant CoinMarketCap (0 pour un résultat CoinGecko, voir <see cref="GeckoId"/>).</summary>
public sealed record CoinInfo(int Id, string Name, string Symbol, int? Rank)
{
    public string? GeckoId { get; init; }
    public string? ImageUrl { get; init; }
}

public sealed class CoinMarketCapException(string message) : Exception(message);

/// <summary>Client minimal de l'API CoinMarketCap (offre gratuite « Basic » suffisante).</summary>
public sealed class CoinMarketCapClient
{
    public const string BaseUrl = "https://pro-api.coinmarketcap.com/";

    /// <summary>Identifiant CoinMarketCap de l'EURC, utilisé comme taux EUR/USD (comme dans l'Excel).</summary>
    public const int EurcId = 20641;
    public const int BtcId = 1;

    private readonly HttpClient _http;
    private IReadOnlyList<CoinInfo>? _mapCache;

    public CoinMarketCapClient(HttpClient http)
    {
        _http = http;
        _http.BaseAddress ??= new Uri(BaseUrl);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public string? ApiKey { get; set; }

    /// <summary>Cours actuels pour une liste d'identifiants CoinMarketCap (1 crédit par tranche de 100 ids).</summary>
    public async Task<IReadOnlyList<CoinQuote>> GetQuotesAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var list = ids.Distinct().ToList();
        var result = new List<CoinQuote>();
        foreach (var chunk in list.Chunk(100))
        {
            using var doc = await GetAsync($"v1/cryptocurrency/quotes/latest?convert=USD&id={string.Join(',', chunk)}", ct);
            result.AddRange(ParseQuotes(doc.RootElement));
        }
        return result;
    }

    /// <summary>Recherche un token par symbole ou par nom (la liste CoinMarketCap est chargée une fois par session).</summary>
    public async Task<IReadOnlyList<CoinInfo>> SearchAsync(string query, CancellationToken ct = default)
    {
        query = query.Trim();
        if (query.Length == 0) return [];
        if (_mapCache is null)
        {
            using var doc = await GetAsync("v1/cryptocurrency/map?listing_status=active&sort=cmc_rank&limit=5000", ct);
            _mapCache = ParseMap(doc.RootElement);
        }
        return _mapCache
            .Select(c => (c, score: c.Symbol.Equals(query, StringComparison.OrdinalIgnoreCase) ? 0
                : c.Name.Equals(query, StringComparison.OrdinalIgnoreCase) ? 1
                : c.Symbol.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 2
                : c.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ? 3 : -1))
            .Where(x => x.score >= 0)
            .OrderBy(x => x.score).ThenBy(x => x.c.Rank ?? int.MaxValue)
            .Take(30)
            .Select(x => x.c)
            .ToList();
    }

    // ---------- Onglet Marché (offre gratuite « Basic ») ----------

    public static string LogoUrl(int id) => $"https://s2.coinmarketcap.com/static/img/coins/64x64/{id}.png";

    /// <summary>Classement par capitalisation (1 crédit par tranche de 200 cryptos).</summary>
    public async Task<IReadOnlyList<MarketCoin>> GetListingsAsync(string convert, int limit, CancellationToken ct = default)
    {
        convert = convert.ToUpperInvariant();
        using var doc = await GetAsync($"v1/cryptocurrency/listings/latest?start=1&limit={Math.Clamp(limit, 1, 200)}&convert={convert}", ct);
        return ParseListings(doc.RootElement, convert);
    }

    public static IReadOnlyList<MarketCoin> ParseListings(JsonElement root, string convert)
    {
        var list = new List<MarketCoin>();
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return list;
        foreach (var c in data.EnumerateArray())
        {
            if (!c.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.Number) continue;
            var id = idEl.GetInt32();
            var q = c.TryGetProperty("quote", out var qq) && qq.TryGetProperty(convert, out var qc) ? qc : default;
            bool hasQ = q.ValueKind == JsonValueKind.Object;
            list.Add(new MarketCoin(id.ToString(CultureInfo.InvariantCulture), Str(c, "symbol").ToUpperInvariant(), Str(c, "name"), Int(c, "cmc_rank"), LogoUrl(id),
                hasQ ? Dec(q, "price") : null, hasQ ? Dec(q, "market_cap") : null, hasQ ? Dec(q, "volume_24h") : null,
                hasQ ? Dbl(q, "percent_change_1h") : null, hasQ ? Dbl(q, "percent_change_24h") : null, hasQ ? Dbl(q, "percent_change_7d") : null,
                null, null, null, null, [])
            {
                Change30d = hasQ ? Dbl(q, "percent_change_30d") : null,
                Change90d = hasQ ? Dbl(q, "percent_change_90d") : null,
                CirculatingSupply = Dec(c, "circulating_supply"),
                TotalSupply = Dec(c, "total_supply"),
                MaxSupply = Dec(c, "max_supply"),
                FullyDilutedValuation = hasQ ? Dec(q, "fully_diluted_market_cap") : null,
            });
        }
        return list;
    }

    public async Task<MarketGlobal> GetGlobalMetricsAsync(string convert, CancellationToken ct = default)
    {
        convert = convert.ToUpperInvariant();
        using var doc = await GetAsync($"v1/global-metrics/quotes/latest?convert={convert}", ct);
        var d = doc.RootElement.GetProperty("data");
        var q = d.TryGetProperty("quote", out var qq) && qq.TryGetProperty(convert, out var qc) ? qc : default;
        bool hasQ = q.ValueKind == JsonValueKind.Object;
        return new MarketGlobal(hasQ ? Dec(q, "total_market_cap") : null, hasQ ? Dec(q, "total_volume_24h") : null,
            hasQ ? Dbl(q, "total_market_cap_yesterday_percentage_change") : null,
            Dbl(d, "btc_dominance"), Dbl(d, "eth_dominance"), Int(d, "active_cryptocurrencies"));
    }

    public async Task<FearGreed> GetFearGreedAsync(CancellationToken ct = default)
    {
        using var doc = await GetAsync("v3/fear-and-greed/latest", ct);
        var d = doc.RootElement.GetProperty("data");
        var v = d.TryGetProperty("value", out var ve) && ve.ValueKind == JsonValueKind.Number ? (int)Math.Round(ve.GetDouble()) : 0;
        return new FearGreed(v, PublicMarketClient.TranslateFearGreed(v));
    }

    /// <summary>Fiche CoinMarketCap (description, liens, catégories). Les cours viennent du classement.</summary>
    public async Task<CoinDetails> GetInfoAsync(int id, MarketCoin? coin, CancellationToken ct = default)
    {
        using var doc = await GetAsync($"v2/cryptocurrency/info?id={id}", ct);
        return ParseInfo(doc.RootElement, id, coin);
    }

    public static CoinDetails ParseInfo(JsonElement root, int id, MarketCoin? coin)
    {
        var d = root.GetProperty("data").GetProperty(id.ToString(CultureInfo.InvariantCulture));
        var links = new List<(string, string)>();
        if (d.TryGetProperty("urls", out var u) && u.ValueKind == JsonValueKind.Object)
        {
            void AddFirst(string prop, string label)
            {
                if (u.TryGetProperty(prop, out var a) && a.ValueKind == JsonValueKind.Array)
                    foreach (var x in a.EnumerateArray())
                        if (x.ValueKind == JsonValueKind.String && x.GetString() is { Length: > 0 } s) { links.Add((label, s)); break; }
            }
            AddFirst("website", Loc.T("Site officiel"));
            AddFirst("technical_doc", Loc.T("Livre blanc"));
            AddFirst("explorer", Loc.T("Explorateur"));
            AddFirst("twitter", "X (Twitter)");
            AddFirst("reddit", "Reddit");
            AddFirst("source_code", Loc.T("Code source"));
        }
        if (Str(d, "slug") is { Length: > 0 } slug) links.Add((Loc.T("Page CoinMarketCap"), "https://coinmarketcap.com/fr/currencies/" + slug + "/"));
        var cats = new List<string>();
        if (Str(d, "category") is { Length: > 0 } cat) cats.Add(cat == "coin" ? Loc.T("Blockchain (coin)") : cat == "token" ? Loc.T("Jeton (token)") : cat);
        if (d.TryGetProperty("tag-names", out var tags) && tags.ValueKind == JsonValueKind.Array)
            cats.AddRange(tags.EnumerateArray().Where(t => t.ValueKind == JsonValueKind.String).Select(t => t.GetString()!).Take(5));
        DateTime? since = d.TryGetProperty("date_launched", out var dl) && dl.ValueKind == JsonValueKind.String
                          && DateTime.TryParse(dl.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var l) ? l
                        : d.TryGetProperty("date_added", out var da) && da.ValueKind == JsonValueKind.String
                          && DateTime.TryParse(da.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var a2) ? a2 : null;
        return new CoinDetails(PublicMarketClient.CleanHtml(Str(d, "description")), links, cats,
            null, null, null, null, null, coin?.Change30d, null,
            coin?.CirculatingSupply, coin?.TotalSupply, coin?.MaxSupply, coin?.FullyDilutedValuation, since, []);
    }

    private async Task<JsonDocument> GetAsync(string path, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ApiKey))
            throw new CoinMarketCapException(Loc.T("Aucune clé API CoinMarketCap n'est configurée (onglet Paramètres)."));

        using var req = new HttpRequestMessage(HttpMethod.Get, path);
        req.Headers.Add("X-CMC_PRO_API_KEY", ApiKey);
        HttpResponseMessage resp;
        try
        {
            resp = await _http.SendAsync(req, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Pas de réseau, délai dépassé, erreur propre à Android (Java.Net…) : toujours une erreur « douce »,
            // les dernières données enregistrées restent affichées.
            throw new CoinMarketCapException(ex is TaskCanceledException or TimeoutException
                ? Loc.T("CoinMarketCap ne répond pas (connexion lente ou absente). Les derniers cours connus sont conservés.")
                : Loc.F("Pas de connexion à CoinMarketCap. Les derniers cours connus sont conservés. ({0})", ex.Message));
        }

        using (resp)
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            JsonDocument doc;
            try { doc = JsonDocument.Parse(body); }
            catch (JsonException) { throw new CoinMarketCapException(Loc.F("Réponse inattendue de CoinMarketCap (HTTP {0}).", (int)resp.StatusCode)); }

            if (!resp.IsSuccessStatusCode)
            {
                var msg = doc.RootElement.TryGetProperty("status", out var st) && st.TryGetProperty("error_message", out var em) ? em.GetString() : null;
                doc.Dispose();
                throw new CoinMarketCapException(Loc.F("Erreur CoinMarketCap (HTTP {0}) : {1}", (int)resp.StatusCode, msg ?? Loc.T("inconnue")));
            }
            return doc;
        }
    }

    public static IReadOnlyList<CoinQuote> ParseQuotes(JsonElement root)
    {
        var list = new List<CoinQuote>();
        if (!root.TryGetProperty("data", out var data)) return list;

        IEnumerable<JsonElement> items = data.ValueKind switch
        {
            JsonValueKind.Object => data.EnumerateObject().SelectMany<JsonProperty, JsonElement>(p =>
                p.Value.ValueKind == JsonValueKind.Array ? p.Value.EnumerateArray() : [p.Value]),
            JsonValueKind.Array => data.EnumerateArray(),
            _ => [],
        };

        foreach (var c in items)
        {
            if (!c.TryGetProperty("quote", out var q) || !q.TryGetProperty("USD", out var usd)) continue;
            var price = Dec(usd, "price");
            if (price is null) continue;
            list.Add(new CoinQuote(
                c.GetProperty("id").GetInt32(),
                Str(c, "name"),
                Str(c, "symbol"),
                Int(c, "cmc_rank"),
                price.Value,
                Dbl(usd, "percent_change_24h"),
                Dbl(usd, "percent_change_7d"),
                usd.TryGetProperty("last_updated", out var lu) && lu.ValueKind == JsonValueKind.String
                    && DateTime.TryParse(lu.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d : null));
        }
        return list;
    }

    public static IReadOnlyList<CoinInfo> ParseMap(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return [];
        return data.EnumerateArray()
            .Select(c => new CoinInfo(c.GetProperty("id").GetInt32(), Str(c, "name"), Str(c, "symbol"), Int(c, "rank")))
            .ToList();
    }

    private static string Str(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    private static int? Int(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
    private static double? Dbl(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static decimal? Dec(JsonElement e, string n)
    {
        if (!e.TryGetProperty(n, out var v) || v.ValueKind != JsonValueKind.Number) return null;
        if (v.TryGetDecimal(out var d)) return d;
        // Très petits prix (ex. 1e-30) : passage par double.
        var dbl = v.GetDouble();
        return dbl is > -7.9e28 and < 7.9e28 ? (decimal)dbl : null;
    }
}

using System.Globalization;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace CryptoFolio.Core.Portfolio;

/// <summary>Alerte atteinte (à afficher en notification).</summary>
/// <param name="AlertId">Alerte de prix à l'origine de la notification (null pour un palier de vente) : permet de la supprimer depuis la notification.</param>
public sealed record AlertHit(string Title, string Message, int AssetId, int? AlertId = null);

/// <summary>
/// Point d'accès unique aux données : charge la base, calcule le portefeuille,
/// met à jour les cours et notifie l'interface des changements.
/// </summary>
public sealed class PortfolioService(Func<AppDbContext> dbFactory, CoinMarketCapClient cmc, PublicMarketClient? gecko = null)
{
    private readonly PublicMarketClient _gecko = gecko ?? new PublicMarketClient(new HttpClient { Timeout = TimeSpan.FromSeconds(20) });

    public PublicMarketClient Gecko => _gecko;

    /// <summary>Vrai si une clé CoinMarketCap est renseignée (facultative : sans clé, les cours viennent de CoinGecko).</summary>
    public bool UsesCmc => !string.IsNullOrWhiteSpace(cmc.ApiKey);

    /// <summary>Source des derniers cours obtenus (« CoinGecko », « CoinMarketCap » ou les deux).</summary>
    public string PriceSource { get; private set; } = "CoinGecko";

    public const string KeyEurUsd = "eur_usd";
    public const string KeyBtcUsd = "btc_usd";
    public const string KeyLastRefresh = "last_refresh_utc";
    /// <summary>Fonction alertes activée (« 1 ») ou coupée (« 0 ») pour économiser la batterie.</summary>
    public const string KeyAlertsEnabled = "alerts_enabled";
    /// <summary>Cryptos masquées dans la saisie des opérations (identifiants séparés par des virgules).</summary>
    public const string KeyHiddenAssets = "hidden_assets";
    public const string KeyEurBase = "eur_invested_base";

    /// <summary>Début de la note des opérations créées par l'import Excel.</summary>
    public const string ExcelImportNote = "Import Excel";

    public IReadOnlyList<Asset> Assets { get; private set; } = [];
    public IReadOnlyList<Wallet> Wallets { get; private set; } = [];
    public IReadOnlyList<Transaction> Transactions { get; private set; } = [];
    public IReadOnlyList<PortfolioSnapshot> Snapshots { get; private set; } = [];
    /// <summary>Paliers de vente, par crypto (triés par prix).</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<SellTarget>> SellTargets { get; private set; } = new Dictionary<int, IReadOnlyList<SellTarget>>();

    public IReadOnlyList<SellTarget> SellTargetsOf(int assetId) => SellTargets.GetValueOrDefault(assetId) ?? [];

    /// <summary>Plan de vente d'une position selon ses paliers enregistrés.</summary>
    public SellPlan PlanFor(Position p) => PortfolioCalculator.PlanSales(p, SellTargetsOf(p.Asset.Id).Select(t => (t.PriceUsd, t.Percent)));

    /// <summary>Remplace tous les paliers de vente d'une crypto.</summary>
    public async Task SaveSellTargetsAsync(int assetId, IEnumerable<(decimal PriceUsd, decimal Percent)> tiers)
    {
        var list = tiers.ToList();
        if (list.Any(t => t.PriceUsd <= 0)) throw new ArgumentException(Loc.T("Chaque palier doit avoir un prix de vente positif."));
        if (list.Any(t => t.Percent <= 0 || t.Percent > 100)) throw new ArgumentException(Loc.T("Chaque pourcentage doit être compris entre 0 et 100 %."));
        await using (var db = dbFactory())
        {
            db.SellTargets.RemoveRange(db.SellTargets.Where(s => s.AssetId == assetId));
            foreach (var (price, pct) in list.OrderBy(t => t.PriceUsd))
                db.SellTargets.Add(new SellTarget { AssetId = assetId, PriceUsd = price, Percent = pct });
            await db.SaveChangesAsync();
        }
        await LoadAsync();
    }
    public PortfolioResult Result { get; private set; } = PortfolioCalculator.Compute([], []);

    /// <summary>Prix d'un EUR en USD (via l'EURC).</summary>
    public decimal? EurUsd { get; private set; }
    public decimal? BtcUsd { get; private set; }
    public DateTime? LastRefreshUtc { get; private set; }

    public CoinMarketCapClient Market => cmc;

    public event EventHandler? Changed;

    /// <summary>Opérations ajoutées, modifiées, supprimées ou importées (déclencheur de la sauvegarde « après chaque opération »).</summary>
    public event EventHandler? TransactionsEdited;

    public void Initialize()
    {
        using var db = dbFactory();
        db.EnsureSchema();
        if (db.SchemaUpgraded)
        {
            // Mise à niveau : les achats déjà saisis dans l'application (hors import Excel) reçoivent
            // le dernier taux EUR/USD connu, pour être comptés dans le total investi en euros.
            var rate = ParseDec(db.Settings.Find(KeyEurUsd)?.Value);
            if (rate is > 0)
            {
                foreach (var t in db.Transactions.Where(t => t.Kind == TxKind.Buy).ToList()
                             .Where(t => t.Note is null || !t.Note.StartsWith(ExcelImportNote)))
                    t.EurUsdRate = rate;
                db.SaveChanges();
            }
        }
    }

    /// <summary>Montant investi en euros avant l'utilisation de l'application (ex. WALLET!B3 de l'Excel).</summary>
    public decimal EurInvestedBase { get; private set; }

    /// <summary>Total investi en euros depuis le début : montant de départ + achats saisis dans l'application.</summary>
    public decimal TotalInvestedEur => EurInvestedBase + InvestedEurFromTransactions;

    public decimal InvestedEurFromTransactions => Transactions.Sum(t => t.InvestedEur ?? 0);

    /// <summary>Achats saisis sans taux EUR connu : ils ne sont pas comptés dans le total en euros.</summary>
    public int BuysWithoutEurRate => Transactions.Count(t => t.Kind == TxKind.Buy && t.EurUsdRate is null
                                                             && (t.Note is null || !t.Note.StartsWith(ExcelImportNote)));

    public async Task SetEurInvestedBaseAsync(decimal amount)
    {
        if (amount < 0) throw new ArgumentException(Loc.T("Le montant ne peut pas être négatif."));
        await SetSettingAsync(KeyEurBase, amount.ToString(CultureInfo.InvariantCulture));
        await LoadAsync();
    }

    public async Task LoadAsync()
    {
        await using var db = dbFactory();
        Assets = await db.Assets.AsNoTracking().OrderBy(a => a.Symbol).ToListAsync();
        Wallets = await db.Wallets.AsNoTracking().OrderBy(w => w.Name).ToListAsync();
        var assetById = Assets.ToDictionary(a => a.Id);
        var walletById = Wallets.ToDictionary(w => w.Id);
        var txs = await db.Transactions.AsNoTracking().ToListAsync();
        foreach (var t in txs)
        {
            t.Wallet = walletById.GetValueOrDefault(t.WalletId);
            t.ToWallet = t.ToWalletId is { } tw ? walletById.GetValueOrDefault(tw) : null;
            t.AssetIn = t.AssetInId is { } ai ? assetById.GetValueOrDefault(ai) : null;
            t.AssetOut = t.AssetOutId is { } ao ? assetById.GetValueOrDefault(ao) : null;
        }
        Transactions = txs.OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToList();
        Snapshots = await db.Snapshots.AsNoTracking().OrderBy(s => s.TimestampUtc).ToListAsync();
        SellTargets = (await db.SellTargets.AsNoTracking().ToListAsync())
            .GroupBy(s => s.AssetId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<SellTarget>)g.OrderBy(s => s.PriceUsd).ToList());
        PriceAlerts = (await db.PriceAlerts.AsNoTracking().ToListAsync())
            .Select(a => { a.Asset = assetById.GetValueOrDefault(a.AssetId); return a; })
            .OrderBy(a => a.Asset?.Symbol).ThenBy(a => a.PriceUsd).ToList();

        var settings = await db.Settings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value);
        EurUsd = ParseDec(settings.GetValueOrDefault(KeyEurUsd));
        BtcUsd = ParseDec(settings.GetValueOrDefault(KeyBtcUsd));
        EurInvestedBase = ParseDec(settings.GetValueOrDefault(KeyEurBase)) ?? 0;
        HiddenAssetIds = ParseIds(settings.GetValueOrDefault(KeyHiddenAssets));
        AlertsEnabled = settings.GetValueOrDefault(KeyAlertsEnabled) != "0";
        LastRefreshUtc = DateTime.TryParse(settings.GetValueOrDefault(KeyLastRefresh), CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var lr) ? lr : null;

        Result = PortfolioCalculator.Compute(Transactions, Assets);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Message de la dernière tentative de mise à jour des cours si elle a échoué (null si elle a réussi).
    /// Les données affichées restent alors celles de la dernière mise à jour réussie (<see cref="LastRefreshUtc"/>).
    /// </summary>
    public string? LastRefreshError { get; private set; }

    /// <summary>Avertissement quand la mise à jour a réussi en partie (ex. CoinMarketCap en échec, repli sur CoinGecko).</summary>
    public string? PartialRefreshWarning { get; private set; }

    /// <summary>Met à jour les cours de tous les actifs liés à CoinMarketCap, puis enregistre un point d'historique.</summary>
    public async Task<int> RefreshPricesAsync(CancellationToken ct = default)
    {
        try
        {
            var n = await RefreshPricesCoreAsync(ct);
            LastRefreshError = null;
            Changed?.Invoke(this, EventArgs.Empty);
            return n;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            LastRefreshError = ex.Message;
            Changed?.Invoke(this, EventArgs.Empty);
            if (ex is CoinMarketCapException) throw;
            throw new CoinMarketCapException(Loc.F("Mise à jour des cours impossible : {0} Les derniers cours connus sont conservés.", ex.Message));
        }
    }

    private async Task<int> RefreshPricesCoreAsync(CancellationToken ct)
    {
        await using (var db = dbFactory())
        {
            var assets = await db.Assets.ToListAsync(ct);
            var tracked = assets.Where(a => a.CmcId != null || !string.IsNullOrEmpty(a.CoinGeckoId)).ToList();
            var updated = new HashSet<int>();
            var sources = new List<string>();
            decimal? btcUsd = null, eurUsd = null;
            Exception? cmcError = null;

            // 1. CoinMarketCap, seulement si une clé est renseignée (option).
            if (UsesCmc)
            {
                try
                {
                    var withCmc = tracked.Where(a => a.CmcId != null).ToList();
                    var ids = withCmc.Select(a => a.CmcId!.Value).Append(CoinMarketCapClient.BtcId).Append(CoinMarketCapClient.EurcId);
                    var quotes = (await cmc.GetQuotesAsync(ids, ct)).ToDictionary(q => q.Id);
                    foreach (var a in withCmc)
                    {
                        // Un cours absent ou nul ne remplace jamais le dernier cours connu.
                        if (!quotes.TryGetValue(a.CmcId!.Value, out var q) || q.PriceUsd <= 0) continue;
                        a.PriceUsd = q.PriceUsd;
                        a.CmcRank = q.Rank;
                        a.Change24h = q.Change24h;
                        a.Change7d = q.Change7d;
                        a.PriceUpdatedUtc = q.LastUpdatedUtc ?? DateTime.UtcNow;
                        if (string.IsNullOrWhiteSpace(a.Name)) a.Name = q.Name;
                        updated.Add(a.Id);
                    }
                    if (quotes.TryGetValue(CoinMarketCapClient.EurcId, out var eur) && eur.PriceUsd > 0) eurUsd = eur.PriceUsd;
                    if (quotes.TryGetValue(CoinMarketCapClient.BtcId, out var btc) && btc.PriceUsd > 0) btcUsd = btc.PriceUsd;
                    if (quotes.Count > 0) sources.Add("CoinMarketCap");
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    cmcError = ex; // on bascule sur CoinGecko pour tout le reste
                }
            }

            // 2. CoinGecko, sans clé, pour tout ce qui n'a pas encore de cours.
            var rest = tracked.Where(a => !updated.Contains(a.Id)).ToList();
            Exception? geckoError = null;
            if (rest.Count > 0 || btcUsd is null || eurUsd is null)
            {
                try
                {
                    // Identifiants CoinGecko manquants (actifs ajoutés via CoinMarketCap ou l'import Excel) : retrouvés par symbole.
                    var missing = rest.Where(a => string.IsNullOrEmpty(a.CoinGeckoId)).ToList();
                    if (missing.Count > 0)
                    {
                        var candidates = await _gecko.GetBySymbolsAsync(missing.Select(a => a.Symbol), ct);
                        foreach (var a in missing)
                            if (PublicMarketClient.PickMatch(a.Symbol, a.Name, candidates) is { } m) a.CoinGeckoId = m.Id;
                    }
                    var byId = rest.Where(a => !string.IsNullOrEmpty(a.CoinGeckoId)).ToList();
                    // Un seul appel : les cryptos suivies + le bitcoin + l'EURC (taux EUR/USD).
                    var ids = byId.Select(a => a.CoinGeckoId!).Append(PublicMarketClient.BitcoinId).Append(PublicMarketClient.EurcId);
                    var coins = (await _gecko.GetByIdsAsync(ids, ct)).GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
                    btcUsd ??= coins.GetValueOrDefault(PublicMarketClient.BitcoinId)?.Price is > 0 and var b0 ? b0 : null;
                    eurUsd ??= coins.GetValueOrDefault(PublicMarketClient.EurcId)?.Price is > 0.5m and < 2m and var e0 ? Math.Round(e0, 6) : null;
                    if (byId.Count > 0)
                    {
                        foreach (var a in byId)
                        {
                            if (!coins.TryGetValue(a.CoinGeckoId!, out var c) || c.Price is not > 0) continue;
                            a.PriceUsd = c.Price;
                            a.Change24h = c.Change24h;
                            a.Change7d = c.Change7d;
                            if (a.CmcId is null) a.CmcRank = c.Rank;
                            a.PriceUpdatedUtc = DateTime.UtcNow;
                            updated.Add(a.Id);
                        }
                        if (coins.Count > 0) sources.Add("CoinGecko");
                    }
                    if (btcUsd is null || eurUsd is null)
                    {
                        var (b, e) = await _gecko.GetBtcAndEurAsync(ct);
                        btcUsd ??= b;
                        eurUsd ??= e;
                        if (!sources.Contains("CoinGecko") && (b ?? e) is not null) sources.Add("CoinGecko");
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    geckoError = ex;
                }
            }

            // Aucun cours reçu : on ne touche à rien (les dernières valeurs connues restent affichées).
            if (updated.Count == 0 && btcUsd is null && eurUsd is null)
            {
                var why = (geckoError ?? cmcError)?.Message;
                throw new CoinMarketCapException(why is null
                    ? Loc.T("Aucun cours reçu. Les derniers cours connus sont conservés.")
                    : Loc.F("Aucun cours reçu : {0} Les derniers cours connus sont conservés.", why));
            }

            var now = DateTime.UtcNow;
            if (eurUsd is > 0) await SetAsync(db, KeyEurUsd, eurUsd.Value);
            if (btcUsd is > 0) await SetAsync(db, KeyBtcUsd, btcUsd.Value);
            await SetAsync(db, KeyLastRefresh, now.ToString("O"));
            await db.SaveChangesAsync(ct);
            PriceSource = sources.Count == 0 ? "CoinGecko" : string.Join(" + ", sources);
            PartialRefreshWarning = cmcError is not null
                ? Loc.F("CoinMarketCap indisponible ({0}) : cours obtenus via CoinGecko.", cmcError.Message.TrimEnd('.'))
                : null;

            await LoadAsync();
            await CheckAlertsAsync(ct);

            if (Result.TotalValueUsd <= 0 && Result.Open.Any()) return updated.Count; // jamais de point d'historique à zéro
            db.Snapshots.Add(new PortfolioSnapshot
            {
                TimestampUtc = now,
                ValueUsd = Result.TotalValueUsd,
                CostBasisUsd = Result.TotalCostBasisUsd,
                BtcPriceUsd = BtcUsd,
                EurUsd = EurUsd,
            });
            await db.SaveChangesAsync(ct);
            Snapshots = await db.Snapshots.AsNoTracking().OrderBy(s => s.TimestampUtc).ToListAsync(ct);
            Changed?.Invoke(this, EventArgs.Empty);
            return updated.Count;
        }
    }

    // ---------- Opérations ----------

    public async Task SaveTransactionAsync(Transaction tx)
    {
        Validate(tx);
        await using var db = dbFactory();
        var entity = tx.Id == 0 ? new Transaction() : await db.Transactions.FindAsync(tx.Id) ?? throw new InvalidOperationException(Loc.T("Opération introuvable."));
        entity.Date = tx.Date;
        entity.Kind = tx.Kind;
        entity.WalletId = tx.WalletId;
        entity.ToWalletId = tx.Kind == TxKind.Transfer ? tx.ToWalletId : null;
        entity.AssetInId = tx.Kind is TxKind.Sell ? null : tx.Kind == TxKind.Transfer ? null : tx.AssetInId;
        entity.QtyIn = tx.Kind is TxKind.Sell ? 0 : tx.QtyIn;
        entity.AssetOutId = tx.Kind is TxKind.Buy or TxKind.Reward or TxKind.Staking ? null : tx.AssetOutId;
        entity.QtyOut = tx.Kind is TxKind.Buy or TxKind.Reward or TxKind.Staking ? 0 : tx.QtyOut;
        entity.ValueUsd = tx.Kind == TxKind.Transfer ? 0 : tx.ValueUsd;
        entity.FeeUsd = tx.Kind is TxKind.Transfer or TxKind.Reward or TxKind.Staking ? 0 : tx.FeeUsd;
        entity.EurUsdRate = tx.EurUsdRate is > 0 ? tx.EurUsdRate : entity.EurUsdRate;
        entity.Note = string.IsNullOrWhiteSpace(tx.Note) ? null : tx.Note.Trim();
        if (entity.Id == 0) db.Transactions.Add(entity);
        await db.SaveChangesAsync();
        await LoadAsync();
        TransactionsEdited?.Invoke(this, EventArgs.Empty);
    }

    public static void Validate(Transaction tx)
    {
        if (tx.WalletId == 0) throw new ArgumentException(Loc.T("Choisissez un wallet / exchange."));
        switch (tx.Kind)
        {
            case TxKind.Buy or TxKind.Reward or TxKind.Staking:
                if (tx.AssetInId is null) throw new ArgumentException(Loc.T("Choisissez la crypto reçue."));
                if (tx.QtyIn <= 0) throw new ArgumentException(Loc.T("La quantité doit être positive."));
                if (tx.Kind == TxKind.Buy && tx.ValueUsd <= 0) throw new ArgumentException(Loc.T("Indiquez le montant payé."));
                break;
            case TxKind.Sell:
                if (tx.AssetOutId is null) throw new ArgumentException(Loc.T("Choisissez la crypto vendue."));
                if (tx.QtyOut <= 0) throw new ArgumentException(Loc.T("La quantité doit être positive."));
                break;
            case TxKind.Swap:
                if (tx.AssetOutId is null || tx.AssetInId is null) throw new ArgumentException(Loc.T("Choisissez les deux cryptos du swap."));
                if (tx.AssetOutId == tx.AssetInId) throw new ArgumentException(Loc.T("Les deux cryptos du swap doivent être différentes."));
                if (tx.QtyOut <= 0 || tx.QtyIn <= 0) throw new ArgumentException(Loc.T("Les quantités doivent être positives."));
                if (tx.ValueUsd <= 0) throw new ArgumentException(Loc.T("Indiquez la valeur en USD de l'échange."));
                break;
            case TxKind.Transfer:
                if (tx.AssetOutId is null) throw new ArgumentException(Loc.T("Choisissez la crypto transférée."));
                if (tx.ToWalletId is null || tx.ToWalletId == tx.WalletId) throw new ArgumentException(Loc.T("Choisissez un wallet de destination différent."));
                if (tx.QtyOut <= 0) throw new ArgumentException(Loc.T("La quantité envoyée doit être positive."));
                if (tx.QtyIn > tx.QtyOut) throw new ArgumentException(Loc.T("La quantité reçue ne peut pas dépasser la quantité envoyée."));
                break;
        }
        if (tx.FeeUsd < 0 || tx.ValueUsd < 0) throw new ArgumentException(Loc.T("Les montants ne peuvent pas être négatifs."));
    }

    public async Task DeleteTransactionAsync(int id)
    {
        await using var db = dbFactory();
        await db.Transactions.Where(t => t.Id == id).ExecuteDeleteAsync();
        await LoadAsync();
        TransactionsEdited?.Invoke(this, EventArgs.Empty);
    }

    // ---------- Actifs ----------

    /// <summary>Recherche une crypto : CoinMarketCap si une clé est renseignée, sinon CoinGecko (sans clé).</summary>
    public async Task<IReadOnlyList<CoinInfo>> SearchCoinsAsync(string query, CancellationToken ct = default)
    {
        if (UsesCmc)
        {
            try { return await cmc.SearchAsync(query, ct); }
            catch (CoinMarketCapException) { /* repli sur CoinGecko */ }
        }
        try { return await _gecko.SearchAsync(query, ct); }
        catch (MarketDataException ex) { throw new CoinMarketCapException(ex.Message); }
    }

    /// <summary>Vrai si ce résultat de recherche est déjà suivi dans le portefeuille.</summary>
    public bool IsTracked(CoinInfo coin) => Assets.Any(a =>
        coin.Id > 0 && a.CmcId == coin.Id || !string.IsNullOrEmpty(coin.GeckoId) && a.CoinGeckoId == coin.GeckoId);

    /// <summary>Ajoute une crypto trouvée par la recherche (ou renvoie celle qui existe déjà) et récupère son cours.</summary>
    public async Task<Asset> AddAssetFromCmcAsync(CoinInfo coin)
    {
        await using var db = dbFactory();
        var existing = coin.Id > 0
            ? await db.Assets.FirstOrDefaultAsync(a => a.CmcId == coin.Id)
            : await db.Assets.FirstOrDefaultAsync(a => a.CoinGeckoId == coin.GeckoId);
        if (existing is null)
        {
            existing = new Asset
            {
                CmcId = coin.Id > 0 ? coin.Id : null, CoinGeckoId = coin.GeckoId,
                Symbol = coin.Symbol, Name = coin.Name, CmcRank = coin.Rank,
            };
            db.Assets.Add(existing);
            await db.SaveChangesAsync();
            try
            {
                if (coin.Id > 0 && UsesCmc)
                {
                    var q = (await cmc.GetQuotesAsync([coin.Id])).FirstOrDefault();
                    if (q is not null)
                    {
                        existing.PriceUsd = q.PriceUsd;
                        existing.Change24h = q.Change24h;
                        existing.Change7d = q.Change7d;
                        existing.PriceUpdatedUtc = q.LastUpdatedUtc ?? DateTime.UtcNow;
                    }
                }
                else if (!string.IsNullOrEmpty(coin.GeckoId))
                {
                    var c = (await _gecko.GetByIdsAsync([coin.GeckoId])).FirstOrDefault();
                    if (c?.Price is > 0)
                    {
                        existing.PriceUsd = c.Price;
                        existing.Change24h = c.Change24h;
                        existing.Change7d = c.Change7d;
                        existing.PriceUpdatedUtc = DateTime.UtcNow;
                    }
                }
                await db.SaveChangesAsync();
            }
            catch (Exception ex) when (ex is CoinMarketCapException or MarketDataException) { /* le cours arrivera à la prochaine mise à jour */ }
        }
        await LoadAsync();
        // Ajoutée à nouveau depuis la recherche : elle redevient visible dans la liste.
        if (HiddenAssetIds.Contains(existing.Id)) await SetAssetHiddenAsync(existing.Id, false);
        return existing;
    }

    /// <summary>Cryptos masquées dans la saisie des opérations. Elles restent comptées dans le portefeuille.</summary>
    public IReadOnlySet<int> HiddenAssetIds { get; private set; } = new HashSet<int>();

    /// <summary>Nombre d'opérations qui utilisent cette crypto.</summary>
    public int TransactionCountOf(int assetId) => Transactions.Count(t => t.AssetInId == assetId || t.AssetOutId == assetId);

    /// <summary>Masque ou réaffiche une crypto dans la liste proposée à la saisie d'une opération.</summary>
    public async Task SetAssetHiddenAsync(int id, bool hidden)
    {
        var ids = HiddenAssetIds.ToHashSet();
        if (hidden ? !ids.Add(id) : !ids.Remove(id)) return;
        await SetSettingAsync(KeyHiddenAssets, string.Join(',', ids.Order()));
        await LoadAsync();
    }

    /// <summary>Supprime une crypto sans opération, avec ses alertes et ses paliers de vente.</summary>
    public async Task DeleteAssetAsync(int id)
    {
        await using (var db = dbFactory())
        {
            if (await db.Transactions.AnyAsync(t => t.AssetInId == id || t.AssetOutId == id))
                throw new InvalidOperationException(Loc.T("Cette crypto est utilisée par des opérations : elle ne peut pas être supprimée, mais vous pouvez la masquer."));
            var asset = await db.Assets.FindAsync(id);
            if (asset is null) return;
            db.PriceAlerts.RemoveRange(db.PriceAlerts.Where(a => a.AssetId == id));
            db.SellTargets.RemoveRange(db.SellTargets.Where(s => s.AssetId == id));
            db.Assets.Remove(asset);
            await SetAsync(db, KeyHiddenAssets, string.Join(',', HiddenAssetIds.Where(x => x != id).Order()));
            await db.SaveChangesAsync();
        }
        await LoadAsync();
    }

    private static HashSet<int> ParseIds(string? s) =>
        (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var i) ? i : 0).Where(i => i > 0).ToHashSet();

    // ---------- Import CSV ----------

    /// <summary>Lit un export de plateforme et prépare les opérations (rien n'est encore enregistré).</summary>
    public async Task<Import.CsvImportPreview> PreviewCsvAsync(string text, CancellationToken ct = default)
    {
        var rates = new Import.OnlineHistoricalRates(new HttpClient { Timeout = TimeSpan.FromSeconds(30) }, _gecko);
        return await Import.CsvImport.PreviewAsync(text, rates, ct);
    }

    /// <summary>
    /// Enregistre les opérations d'un import dans le wallet indiqué (créé s'il n'existe pas). Les cryptos inconnues sont ajoutées
    /// (cours via CoinGecko) ; les opérations déjà importées (même empreinte) sont ignorées. Renvoie (ajoutées, doublons).
    /// </summary>
    public async Task<(int Added, int Duplicates)> ApplyCsvImportAsync(Import.CsvImportPreview preview, string walletName, CancellationToken ct = default)
    {
        walletName = walletName.Trim();
        if (walletName.Length == 0) throw new ArgumentException(Loc.T("Indiquez le wallet / exchange de ces opérations."));
        int added = 0, dup = 0;
        await using (var db = dbFactory())
        {
            var wallet = await db.Wallets.FirstOrDefaultAsync(w => w.Name == walletName, ct);
            if (wallet is null)
            {
                wallet = new Wallet { Name = walletName, Type = "CEX" };
                db.Wallets.Add(wallet);
                await db.SaveChangesAsync(ct);
            }
            var assets = await db.Assets.ToListAsync(ct);
            var symbols = preview.Operations.SelectMany(o => new[] { o.InSym, o.OutSym }).Where(s => !string.IsNullOrEmpty(s)).Select(s => s!).Distinct().ToList();
            var missing = symbols.Where(s => !assets.Any(a => a.Symbol.Equals(s, StringComparison.OrdinalIgnoreCase))).ToList();
            if (missing.Count > 0)
            {
                IReadOnlyList<MarketCoin> candidates = [];
                try { candidates = await _gecko.GetBySymbolsAsync(missing, ct); } catch (MarketDataException) { /* cours plus tard */ }
                foreach (var s in missing)
                {
                    var m = PublicMarketClient.PickMatch(s, null, candidates);
                    var a = new Asset
                    {
                        Symbol = s.ToUpperInvariant(), Name = m?.Name ?? s.ToUpperInvariant(), CoinGeckoId = m?.Id, CmcRank = m?.Rank,
                        PriceUsd = m?.Price, Change24h = m?.Change24h, Change7d = m?.Change7d, PriceUpdatedUtc = m?.Price is null ? null : DateTime.UtcNow,
                    };
                    db.Assets.Add(a);
                    assets.Add(a);
                }
                await db.SaveChangesAsync(ct);
            }
            int Id(string? sym) => assets.First(a => a.Symbol.Equals(sym, StringComparison.OrdinalIgnoreCase)).Id;
            var keys = (await db.Transactions.Where(t => t.ImportKey != null).Select(t => t.ImportKey!).ToListAsync(ct)).ToHashSet();
            foreach (var o in preview.Operations)
            {
                if (!keys.Add(o.ImportKey)) { dup++; continue; }
                db.Transactions.Add(new Transaction
                {
                    Date = o.Date.ToLocalTime(), Kind = o.Kind, WalletId = wallet.Id,
                    AssetInId = o.InSym is null ? null : Id(o.InSym), QtyIn = o.QtyIn,
                    AssetOutId = o.OutSym is null ? null : Id(o.OutSym), QtyOut = o.QtyOut,
                    ValueUsd = o.ValueUsd, FeeUsd = o.FeeUsd, EurUsdRate = o.Kind == TxKind.Buy ? o.EurUsdRate : null,
                    Note = (o.Note ?? preview.PlatformName) + (o.Estimated ? " · valeur estimée" : ""),
                    ImportKey = o.ImportKey,
                });
                added++;
            }
            await db.SaveChangesAsync(ct);
        }
        await LoadAsync();
        if (added > 0) TransactionsEdited?.Invoke(this, EventArgs.Empty);
        return (added, dup);
    }

    // ---------- Alertes ----------

    public IReadOnlyList<PriceAlert> PriceAlerts { get; private set; } = [];

    /// <summary>Alertes déclenchées par la dernière mise à jour des cours (titre, message) : l'interface en fait des notifications.</summary>
    public event EventHandler<IReadOnlyList<AlertHit>>? AlertsTriggered;

    /// <summary>Fonction alertes activée (alertes de prix et paliers de vente). Coupée : aucune vérification ni notification.</summary>
    public bool AlertsEnabled { get; private set; } = true;

    public async Task SetAlertsEnabledAsync(bool enabled)
    {
        await SetSettingAsync(KeyAlertsEnabled, enabled ? "1" : "0");
        AlertsEnabled = enabled;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Active ou désactive une alerte ; la réactiver remet son compteur de notifications à zéro.</summary>
    public async Task SetPriceAlertEnabledAsync(int id, bool enabled)
    {
        await using (var db = dbFactory())
        {
            var e = await db.PriceAlerts.FindAsync(id);
            if (e is null) return;
            e.Enabled = enabled;
            if (enabled) { e.TriggerCount = 0; e.TriggeredUtc = null; }
            await db.SaveChangesAsync();
        }
        await LoadAsync();
    }

    public async Task SavePriceAlertAsync(PriceAlert alert)
    {
        if (alert.PriceUsd <= 0) throw new ArgumentException(Loc.T("Indiquez un prix positif."));
        if (alert.AssetId == 0) throw new ArgumentException(Loc.T("Choisissez une crypto."));
        await using (var db = dbFactory())
        {
            var e = alert.Id == 0 ? new PriceAlert() : await db.PriceAlerts.FindAsync(alert.Id) ?? throw new InvalidOperationException(Loc.T("Alerte introuvable."));
            e.AssetId = alert.AssetId;
            e.Above = alert.Above;
            e.PriceUsd = alert.PriceUsd;
            e.Enabled = true;
            e.TriggeredUtc = null;
            e.Repeat = Math.Max(0, alert.Repeat);
            e.TriggerCount = 0;
            if (e.Id == 0) { e.CreatedUtc = DateTime.UtcNow; db.PriceAlerts.Add(e); }
            await db.SaveChangesAsync();
        }
        await LoadAsync();
    }

    public async Task DeletePriceAlertAsync(int id)
    {
        await using (var db = dbFactory())
            await db.PriceAlerts.Where(a => a.Id == id).ExecuteDeleteAsync();
        await LoadAsync();
    }

    /// <summary>Compare les cours aux alertes et aux paliers de vente ; enregistre et signale celles qui sont atteintes.</summary>
    public async Task<IReadOnlyList<AlertHit>> CheckAlertsAsync(CancellationToken ct = default)
    {
        var hits = new List<AlertHit>();
        if (!AlertsEnabled) return hits;
        await using (var db = dbFactory())
        {
            var prices = Assets.Where(a => a.PriceUsd is > 0).ToDictionary(a => a.Id);
            foreach (var al in await db.PriceAlerts.Where(a => a.Enabled).ToListAsync(ct))
            {
                if (!prices.TryGetValue(al.AssetId, out var asset)) continue;
                var p = asset.PriceUsd!.Value;
                if (al.Above ? p < al.PriceUsd : p > al.PriceUsd) continue;
                // Répétition : 1 = une seule fois, 3 = trois fois, 0 = indéfiniment (à chaque vérification tant que le seuil est franchi).
                al.TriggerCount++;
                al.TriggeredUtc = DateTime.UtcNow;
                if (al.Repeat > 0 && al.TriggerCount >= al.Repeat) al.Enabled = false;
                var count = al.Repeat == 1 ? "" : al.Repeat == 0
                    ? " " + Loc.F("(notification n° {0})", al.TriggerCount)
                    : " " + Loc.F("(notification {0}/{1})", al.TriggerCount, al.Repeat);
                hits.Add(new AlertHit(
                    Loc.F(al.Above ? "{0} au-dessus de {1}" : "{0} en dessous de {1}", asset.Symbol, Usd(al.PriceUsd)),
                    Loc.F("Cours actuel : {0}", Usd(p)) + count, asset.Id, al.Id));
            }

            var held = Result.Open.ToDictionary(o => o.Asset.Id, o => o.Units);
            foreach (var t in await db.SellTargets.ToListAsync(ct))
            {
                if (!prices.TryGetValue(t.AssetId, out var asset)) continue;
                var p = asset.PriceUsd!.Value;
                if (t.AlertedUtc is null && p >= t.PriceUsd && held.GetValueOrDefault(t.AssetId) > 0)
                {
                    t.AlertedUtc = DateTime.UtcNow;
                    hits.Add(new AlertHit(Loc.F("Palier de vente atteint : {0}", asset.Symbol),
                        Loc.F("Cours {0} ≥ palier {1} : vendre {2:0.##} % selon votre plan.", Usd(p), Usd(t.PriceUsd), t.Percent), asset.Id));
                }
                // Le cours repasse nettement sous le palier : l'alerte pourra de nouveau se déclencher.
                else if (t.AlertedUtc is not null && p < t.PriceUsd * 0.95m) t.AlertedUtc = null;
            }
            await db.SaveChangesAsync(ct);
        }
        if (hits.Count > 0)
        {
            await LoadAsync();
            AlertsTriggered?.Invoke(this, hits);
        }
        return hits;
    }

    private static string Usd(decimal v)
    {
        var s = v.ToString(v >= 100 ? "#,##0" : v >= 1 ? "#,##0.00" : "0.######", Loc.Culture);
        return Loc.IsEnglish ? "$" + s : s + " $";
    }

    public async Task<Asset> AddManualAssetAsync(string symbol, string name, decimal? priceUsd)
    {
        symbol = symbol.Trim().ToUpperInvariant();
        if (symbol.Length == 0) throw new ArgumentException(Loc.T("Le symbole est obligatoire."));
        await using var db = dbFactory();
        var asset = new Asset { Symbol = symbol, Name = string.IsNullOrWhiteSpace(name) ? symbol : name.Trim(), PriceUsd = priceUsd, PriceUpdatedUtc = priceUsd is null ? null : DateTime.UtcNow };
        db.Assets.Add(asset);
        await db.SaveChangesAsync();
        await LoadAsync();
        return asset;
    }

    public async Task UpdateAssetAsync(int id, decimal? targetPriceUsd, string? notes, decimal? manualPriceUsd)
    {
        await using var db = dbFactory();
        var a = await db.Assets.FindAsync(id) ?? throw new InvalidOperationException(Loc.T("Actif introuvable."));
        a.TargetPriceUsd = targetPriceUsd is > 0 ? targetPriceUsd : null;
        a.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (!a.IsTracked && manualPriceUsd is not null)
        {
            a.PriceUsd = manualPriceUsd;
            a.PriceUpdatedUtc = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
        await LoadAsync();
    }

    // ---------- Wallets ----------

    public async Task<Wallet> SaveWalletAsync(Wallet w)
    {
        var name = w.Name.Trim();
        if (name.Length == 0) throw new ArgumentException(Loc.T("Le nom du wallet est obligatoire."));
        await using var db = dbFactory();
        if (await db.Wallets.AnyAsync(x => x.Name == name && x.Id != w.Id))
            throw new ArgumentException(Loc.F("Un wallet « {0} » existe déjà.", name));
        var entity = w.Id == 0 ? new Wallet() : await db.Wallets.FindAsync(w.Id) ?? throw new InvalidOperationException(Loc.T("Wallet introuvable."));
        entity.Name = name;
        entity.Type = w.Type;
        if (entity.Id == 0) db.Wallets.Add(entity);
        await db.SaveChangesAsync();
        await LoadAsync();
        return entity;
    }

    public async Task DeleteWalletAsync(int id)
    {
        await using var db = dbFactory();
        if (await db.Transactions.AnyAsync(t => t.WalletId == id || t.ToWalletId == id))
            throw new InvalidOperationException(Loc.T("Ce wallet est utilisé par des opérations : il ne peut pas être supprimé."));
        await db.Wallets.Where(w => w.Id == id).ExecuteDeleteAsync();
        await LoadAsync();
    }

    // ---------- Paramètres ----------

    public async Task<string?> GetSettingAsync(string key)
    {
        await using var db = dbFactory();
        return (await db.Settings.FindAsync(key))?.Value;
    }

    public async Task SetSettingAsync(string key, string? value)
    {
        await using var db = dbFactory();
        await SetAsync(db, key, value);
        await db.SaveChangesAsync();
    }

    private static async Task SetAsync(AppDbContext db, string key, object? value)
    {
        var s = await db.Settings.FindAsync(key);
        var str = value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value?.ToString();
        if (s is null) db.Settings.Add(new AppSetting { Key = key, Value = str });
        else s.Value = str;
    }

    private static decimal? ParseDec(string? s) =>
        decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
}

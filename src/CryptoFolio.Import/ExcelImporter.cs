using ClosedXML.Excel;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace CryptoFolio.Core.Import;

public sealed record ImportedCoin(string Symbol, string Name, int? CmcId, int? Rank, decimal? PriceUsd);

public sealed record ImportedPosition(string Symbol, DateTime? Date, bool IsSale, decimal Units, decimal InvestUsd, string Wallet, string? WalletType, decimal? TargetPriceUsd);

public sealed class ExcelImportPreview
{
    public List<ImportedPosition> Positions { get; } = [];
    public List<ImportedCoin> Coins { get; } = [];
    public List<string> WalletNames { get; } = [];
    public List<string> Warnings { get; } = [];

    /// <summary>Total investi en euros depuis le début (WALLET!B3, à côté de « Extra Cash »).</summary>
    public decimal? TotalInvestedEur { get; set; }
}

public sealed record ExcelImportResult(int AssetsCreated, int WalletsCreated, int TransactionsCreated);

/// <summary>
/// Reprend les données du classeur CryptosMacros.xlsm : feuille TRANSACTIONS (positions),
/// DATA IMPORT-YT (identifiants CoinMarketCap) et Listes Deroulantes (exchanges/wallets).
/// Les valeurs sont lues telles qu'Excel les a enregistrées (pas de recalcul).
/// </summary>
public static class ExcelImporter
{
    public const string ImportNote = Portfolio.PortfolioService.ExcelImportNote;

    public static ExcelImportPreview Read(string path)
    {
        var preview = new ExcelImportPreview();
        // Ouverture en lecture partagée : le fichier peut rester ouvert dans Excel.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var wb = new XLWorkbook(stream);

        ReadCoins(wb, preview);
        ReadPositions(wb, preview);
        ReadWallets(wb, preview);
        ReadTotalInvestedEur(wb, preview);

        if (preview.Positions.Count == 0)
            preview.Warnings.Add(Loc.T("Aucune ligne exploitable trouvée dans la feuille TRANSACTIONS."));
        return preview;
    }

    private static void ReadCoins(XLWorkbook wb, ExcelImportPreview p)
    {
        if (!wb.TryGetWorksheet("DATA IMPORT-YT", out var ws))
        {
            p.Warnings.Add(Loc.T("Feuille « DATA IMPORT-YT » absente : les tokens seront à relier à CoinMarketCap à la main."));
            return;
        }
        var headers = Headers(ws.Row(1));
        int cId = Col(headers, "name"), cName = Col(headers, "name.1"), cSym = Col(headers, "symbol"), cRank = Col(headers, "cmc_rank"), cPrice = Col(headers, "price");
        if (cSym < 0) return;
        foreach (var row in ws.RowsUsed().Skip(1))
        {
            var sym = Text(row.Cell(cSym));
            if (string.IsNullOrWhiteSpace(sym)) continue;
            p.Coins.Add(new ImportedCoin(sym.Trim().ToUpperInvariant(),
                cName > 0 ? Text(row.Cell(cName)) ?? sym : sym,
                cId > 0 && Num(row.Cell(cId)) is { } id and > 0 ? (int)id : null,
                cRank > 0 && Num(row.Cell(cRank)) is { } r and > 0 ? (int)r : null,
                cPrice > 0 ? Num(row.Cell(cPrice)) : null));
        }
    }

    private static void ReadPositions(XLWorkbook wb, ExcelImportPreview p)
    {
        if (!wb.TryGetWorksheet("TRANSACTIONS", out var ws))
        {
            p.Warnings.Add(Loc.T("Feuille « TRANSACTIONS » absente."));
            return;
        }
        // La ligne d'en-tête est celle qui contient « TOKEN ».
        var headerRow = ws.RowsUsed().FirstOrDefault(r => r.CellsUsed().Any(c => Norm(Text(c)) == "token"));
        if (headerRow is null)
        {
            p.Warnings.Add(Loc.T("En-tête « TOKEN » introuvable dans TRANSACTIONS."));
            return;
        }
        var h = Headers(headerRow);
        int cTok = Col(h, "token"), cDate = Col(h, "date"), cOp = Col(h, "operation"), cUnits = Col(h, "units"),
            cInvest = Col(h, "investusd"), cWallet = ColStarts(h, "exchange"), cType = Col(h, "wallettype"), cTarget = ColStarts(h, "valeurfinale");

        foreach (var row in ws.RowsUsed().Where(r => r.RowNumber() > headerRow.RowNumber()))
        {
            var sym = Text(row.Cell(cTok));
            if (string.IsNullOrWhiteSpace(sym)) continue;
            var units = cUnits > 0 ? Num(row.Cell(cUnits)) ?? 0 : 0;
            if (units <= 0)
            {
                p.Warnings.Add(Loc.F("Ligne {0} ({1}) ignorée : quantité nulle.", row.RowNumber(), sym));
                continue;
            }
            var op = cOp > 0 ? Norm(Text(row.Cell(cOp))) : "";
            var target = cTarget > 0 ? Num(row.Cell(cTarget)) : null;
            p.Positions.Add(new ImportedPosition(
                sym.Trim().ToUpperInvariant(),
                cDate > 0 ? Date(row.Cell(cDate)) : null,
                op == "vente",
                units,
                cInvest > 0 ? Num(row.Cell(cInvest)) ?? 0 : 0,
                (cWallet > 0 ? Text(row.Cell(cWallet)) : null) is { Length: > 0 } w ? w.Trim() : "Inconnu",
                cType > 0 ? Text(row.Cell(cType))?.Trim() : null,
                target is > 0 ? target : null));
        }
    }

    private static void ReadWallets(XLWorkbook wb, ExcelImportPreview p)
    {
        if (!wb.TryGetWorksheet("Listes Deroulantes", out var ws)) return;
        var header = ws.CellsUsed().FirstOrDefault(c => Norm(Text(c)) == "exchange/wallet");
        if (header is null) return;
        for (var r = header.Address.RowNumber + 1; r <= ws.LastRowUsed()!.RowNumber(); r++)
        {
            var name = Text(ws.Cell(r, header.Address.ColumnNumber));
            if (!string.IsNullOrWhiteSpace(name)) p.WalletNames.Add(name.Trim());
        }
    }

    private static void ReadTotalInvestedEur(XLWorkbook wb, ExcelImportPreview p)
    {
        if (!wb.TryGetWorksheet("WALLET", out var ws)) return;
        // La valeur est à gauche du libellé « Extra Cash (benefits) » (WALLET!B3).
        var label = ws.CellsUsed().FirstOrDefault(c => Norm(Text(c)).StartsWith("extracash", StringComparison.Ordinal));
        var cell = label is not null && label.Address.ColumnNumber > 1 ? label.CellLeft() : ws.Cell("B3");
        if (Num(cell) is { } v and > 0) p.TotalInvestedEur = Math.Round(v, 2);
    }

    /// <summary>Écrit les données lues dans la base. Les éléments existants (même symbole / nom) sont réutilisés.</summary>
    public static async Task<ExcelImportResult> ApplyAsync(ExcelImportPreview preview, Func<AppDbContext> dbFactory)
    {
        await using var db = dbFactory();
        int assetsCreated = 0, walletsCreated = 0;

        var wallets = await db.Wallets.ToDictionaryAsync(w => w.Name, StringComparer.OrdinalIgnoreCase);
        var typeByWallet = preview.Positions.Where(x => !string.IsNullOrWhiteSpace(x.WalletType))
            .GroupBy(x => x.Wallet, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().WalletType, StringComparer.OrdinalIgnoreCase);
        foreach (var name in preview.WalletNames.Concat(preview.Positions.Select(x => x.Wallet)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (wallets.ContainsKey(name)) continue;
            var w = new Wallet { Name = name, Type = typeByWallet.GetValueOrDefault(name) ?? GuessType(name) };
            db.Wallets.Add(w);
            wallets[name] = w;
            walletsCreated++;
        }

        var assets = await db.Assets.ToListAsync();
        var coins = preview.Coins.GroupBy(c => c.Symbol).ToDictionary(g => g.Key, g => g.First());
        Asset GetAsset(string symbol)
        {
            var coin = coins.GetValueOrDefault(symbol);
            var a = (coin?.CmcId is { } id ? assets.FirstOrDefault(x => x.CmcId == id) : null)
                    ?? assets.FirstOrDefault(x => x.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase));
            if (a is not null) return a;
            a = new Asset
            {
                Symbol = symbol,
                Name = coin?.Name ?? symbol,
                CmcId = coin?.CmcId,
                CmcRank = coin?.Rank,
                PriceUsd = coin?.PriceUsd,
                PriceUpdatedUtc = coin?.PriceUsd is null ? null : DateTime.UtcNow,
            };
            db.Assets.Add(a);
            assets.Add(a);
            assetsCreated++;
            return a;
        }

        var txs = new List<Transaction>();
        foreach (var pos in preview.Positions)
        {
            var asset = GetAsset(pos.Symbol);
            if (pos.TargetPriceUsd is { } target && asset.TargetPriceUsd is null) asset.TargetPriceUsd = target;
            var tx = new Transaction
            {
                Date = pos.Date ?? DateTime.Today,
                Wallet = wallets[pos.Wallet],
                Note = ImportNote + (pos.Date is null ? " (date absente dans l'Excel)" : ""),
            };
            if (pos.IsSale)
            {
                tx.Kind = TxKind.Sell;
                tx.AssetOut = asset;
                tx.QtyOut = pos.Units;
            }
            else
            {
                tx.Kind = TxKind.Buy;
                tx.AssetIn = asset;
                tx.QtyIn = pos.Units;
            }
            tx.ValueUsd = pos.InvestUsd;
            txs.Add(tx);
        }
        db.Transactions.AddRange(txs);

        if (preview.TotalInvestedEur is { } eur and > 0)
        {
            var key = Portfolio.PortfolioService.KeyEurBase;
            var setting = await db.Settings.FindAsync(key);
            var value = eur.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (setting is null) db.Settings.Add(new AppSetting { Key = key, Value = value });
            else setting.Value = value;
        }
        await db.SaveChangesAsync();
        return new ExcelImportResult(assetsCreated, walletsCreated, txs.Count);
    }

    public static async Task<bool> AlreadyImportedAsync(Func<AppDbContext> dbFactory)
    {
        await using var db = dbFactory();
        return await db.Transactions.AnyAsync(t => t.Note != null && t.Note.StartsWith(ImportNote));
    }

    private static string GuessType(string name) => name.ToLowerInvariant() switch
    {
        "binance" or "bitget" or "bybit" or "huobi" or "kucoin" or "mexc" or "okx" => "CEX",
        "ledger" or "tangem" or "safepal s1" => "Cold Wallet",
        "pancake swap" => "DEX",
        "metamask" or "keplr wallet" or "talisman" or "polkadot js" or "zilpay" => "Extension navigateur",
        _ => "Autre",
    };

    // ---------- Helpers de lecture ----------

    private static Dictionary<string, int> Headers(IXLRow row) =>
        row.CellsUsed().GroupBy(c => Norm(Text(c))).ToDictionary(g => g.Key, g => g.First().Address.ColumnNumber);

    private static int Col(Dictionary<string, int> h, string name) => h.GetValueOrDefault(Norm(name), -1);
    private static int ColStarts(Dictionary<string, int> h, string prefix) =>
        h.FirstOrDefault(kv => kv.Key.StartsWith(Norm(prefix), StringComparison.Ordinal)).Value is var v and > 0 ? v : -1;

    private static string Norm(string? s) =>
        new string((s ?? "").ToLowerInvariant().Where(ch => !char.IsWhiteSpace(ch)).ToArray()).Replace("é", "e").Replace("è", "e");

    private static XLCellValue Val(IXLCell c) => c.HasFormula ? c.CachedValue : c.Value;

    private static string? Text(IXLCell c)
    {
        var v = Val(c);
        return v.IsBlank ? null : v.IsText ? v.GetText() : v.ToString();
    }

    private static decimal? Num(IXLCell c)
    {
        var v = Val(c);
        if (v.IsNumber) return (decimal)v.GetNumber();
        if (v.IsText && decimal.TryParse(v.GetText().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)) return d;
        return null;
    }

    private static DateTime? Date(IXLCell c)
    {
        var v = Val(c);
        if (v.IsDateTime) return v.GetDateTime().Date;
        if (v.IsNumber && v.GetNumber() is > 20000 and < 80000) return DateTime.FromOADate(v.GetNumber()).Date;
        return null;
    }
}

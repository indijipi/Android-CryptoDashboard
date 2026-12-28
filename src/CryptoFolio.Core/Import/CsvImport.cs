using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;

namespace CryptoFolio.Core.Import;

/// <summary>Formats d'export reconnus.</summary>
public enum CsvFormat { Unknown, BinanceLedger, BinanceTrades, Coinbase, Kraken, Bitpanda, Generic }

/// <summary>Nature d'une ligne lue, avant de devenir une opération.</summary>
public enum RawHint { Trade, Reward, Staking }

/// <summary>
/// Mouvement lu dans un export : ce qui est reçu (In), cédé (Out), les frais, et éventuellement la valeur
/// indiquée par la plateforme (dans sa devise). Il devient ensuite un achat, une vente, un swap ou une récompense.
/// </summary>
public sealed class RawTx
{
    public DateTime DateUtc { get; init; }
    public string? InSym { get; set; }
    public decimal InQty { get; set; }
    public string? OutSym { get; set; }
    public decimal OutQty { get; set; }
    public string? FeeSym { get; set; }
    public decimal FeeQty { get; set; }
    /// <summary>Valeur de l'opération indiquée par la plateforme (montant payé ou reçu), dans <see cref="ValueCcy"/>.</summary>
    public decimal? Value { get; set; }
    public string? ValueCcy { get; set; }
    public RawHint Hint { get; init; } = RawHint.Trade;
    public string Key { get; init; } = "";
    public string? Note { get; set; }
}

/// <summary>Opération prête à être enregistrée (symboles, montants en USD).</summary>
public sealed record ImportedOperation(
    DateTime Date, TxKind Kind, string? InSym, decimal QtyIn, string? OutSym, decimal QtyOut,
    decimal ValueUsd, decimal FeeUsd, decimal? EurUsdRate, string? Note, string ImportKey, bool Estimated);

public sealed record CsvImportPreview(
    CsvFormat Format, string PlatformName, IReadOnlyList<ImportedOperation> Operations,
    int IgnoredTransfers, int IgnoredOther, IReadOnlyList<string> Warnings)
{
    public int EstimatedCount => Operations.Count(o => o.Estimated);
}

/// <summary>Cours historiques utilisés pour convertir les montants en USD.</summary>
public interface IHistoricalRates
{
    /// <summary>Valeur en USD d'une unité de <paramref name="symbol"/> (devise ou crypto) au jour donné ; null si inconnue.</summary>
    Task<decimal?> UsdPerUnitAsync(string symbol, DateTime dateUtc, CancellationToken ct = default);
}

public static class CsvImport
{
    public static readonly string[] Fiats = ["USD", "EUR", "GBP", "CHF", "CAD", "AUD", "JPY", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF", "TRY", "BRL"];
    public static readonly string[] UsdStables = ["USDT", "USDC", "BUSD", "FDUSD", "DAI", "TUSD", "USDP", "PYUSD", "USDE", "USDS", "USD1"];
    public static readonly string[] EurStables = ["EURC", "EURT", "EURI", "EUROC"];

    public static bool IsFiat(string? s) => s is not null && Fiats.Contains(s, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Plateforme par défaut (« Import CSV », « Inconnu ») : sert aussi de nom de wallet et de note enregistrés en base,
    /// donc reste en français ; l'interface la traduit à l'affichage avec <c>Loc.T</c>.
    /// </summary>
    public static string PlatformName(CsvFormat f) => f switch
    {
        CsvFormat.BinanceLedger or CsvFormat.BinanceTrades => "Binance",
        CsvFormat.Coinbase => "Coinbase",
        CsvFormat.Kraken => "Kraken",
        CsvFormat.Bitpanda => "Bitpanda",
        CsvFormat.Generic => "Import CSV",
        _ => "Inconnu",
    };

    /// <summary>Formats acceptés, pour l'aide affichée à l'utilisateur (dans la langue de l'interface).</summary>
    public static string SupportedHelp => Loc.T(SupportedHelpFr);

    private const string SupportedHelpFr =
        "Binance : « Historique des transactions » (Portefeuille › Historique des transactions › Exporter) ou « Historique des trades ».\n" +
        "Coinbase : « Relevés » › Historique des transactions (CSV).\n" +
        "Kraken : « Documents » › Exporter › Registres (ledgers.csv).\n" +
        "Bitpanda : Historique › Exporter l'historique des transactions (CSV).\n" +
        "Autre plateforme : format CryptoDashboard (date, type, received_asset, received_qty, sent_asset, sent_qty, value, value_currency, fee, fee_currency, note).";

    // ---------------------------------------------------------------- Lecture

    /// <summary>Lit le fichier, reconnaît la plateforme et convertit les lignes en opérations (cours historiques pour les valeurs en USD).</summary>
    public static async Task<CsvImportPreview> PreviewAsync(string text, IHistoricalRates rates, CancellationToken ct = default)
    {
        var rows = ParseCsv(text);
        var (format, headerIndex) = Detect(rows);
        if (format == CsvFormat.Unknown)
            throw new FormatException(Loc.T("Format de fichier non reconnu.") + "\n\n" + SupportedHelp);
        var header = rows[headerIndex].Select(h => h.Trim().Trim('﻿')).ToList();
        var data = rows.Skip(headerIndex + 1).Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        var ctx = new ParseContext();
        var raws = format switch
        {
            CsvFormat.BinanceLedger => ParseBinanceLedger(header, data, ctx),
            CsvFormat.BinanceTrades => ParseBinanceTrades(header, data, ctx),
            CsvFormat.Coinbase => ParseCoinbase(header, data, ctx),
            CsvFormat.Kraken => ParseKraken(header, data, ctx),
            CsvFormat.Bitpanda => ParseBitpanda(header, data, ctx),
            _ => ParseGeneric(header, data, ctx),
        };
        var ops = new List<ImportedOperation>();
        foreach (var r in raws.OrderBy(r => r.DateUtc))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (await ToOperationAsync(r, rates, ct) is { } op) ops.Add(op);
                else ctx.Other++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ctx.Warn(Loc.F("{0:dd/MM/yyyy} : ligne ignorée ({1})", r.DateUtc, ex.Message));
            }
        }
        return new CsvImportPreview(format, PlatformName(format), ops, ctx.Transfers, ctx.Other, ctx.Warnings);
    }

    private sealed class ParseContext
    {
        public int Transfers;
        public int Other;
        public List<string> Warnings { get; } = [];
        public void Warn(string w) { if (Warnings.Count < 30) Warnings.Add(w); }
    }

    /// <summary>Découpe un CSV (séparateur « , », « ; » ou tabulation détecté automatiquement, guillemets gérés).</summary>
    public static List<List<string>> ParseCsv(string text)
    {
        text = text.TrimStart('﻿');
        var firstLines = text.Split('\n').Take(15).ToList();
        char sep = new[] { ',', ';', '\t' }.OrderByDescending(c => firstLines.Sum(l => l.Count(x => x == c))).First();
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else cell.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == sep) { row.Add(cell.ToString()); cell.Clear(); }
            else if (ch == '\n' || ch == '\r')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear();
                rows.Add(row); row = [];
            }
            else cell.Append(ch);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }

    public static (CsvFormat, int) Detect(List<List<string>> rows)
    {
        for (int i = 0; i < Math.Min(rows.Count, 30); i++)
        {
            var h = rows[i].Select(c => c.Trim().Trim('﻿').ToLowerInvariant()).ToHashSet();
            if (h.Contains("utc_time") && h.Contains("operation") && h.Contains("coin") && h.Contains("change")) return (CsvFormat.BinanceLedger, i);
            if (h.Contains("pair") && h.Contains("side") && h.Contains("executed") && h.Contains("amount")) return (CsvFormat.BinanceTrades, i);
            if (h.Contains("transaction type") && h.Contains("asset") && h.Contains("quantity transacted")) return (CsvFormat.Coinbase, i);
            if (h.Contains("refid") && h.Contains("asset") && h.Contains("amount") && h.Contains("type")) return (CsvFormat.Kraken, i);
            if (h.Contains("transaction id") && h.Contains("transaction type") && h.Contains("amount asset")) return (CsvFormat.Bitpanda, i);
            if (h.Contains("date") && h.Contains("type") && h.Contains("received_asset")) return (CsvFormat.Generic, i);
        }
        return (CsvFormat.Unknown, 0);
    }

    private static Func<List<string>, string, string> Getter(List<string> header)
    {
        var idx = header.Select((h, i) => (h.ToLowerInvariant(), i)).GroupBy(x => x.Item1).ToDictionary(g => g.Key, g => g.First().i);
        return (row, name) =>
        {
            foreach (var n in name.Split('|'))
                if (idx.TryGetValue(n.ToLowerInvariant(), out var i) && i < row.Count) return row[i].Trim();
            return "";
        };
    }

    // ---------------------------------------------------------------- Nombres, dates, symboles

    /// <summary>Nombre écrit à l'anglaise ou à la française, avec ou sans symbole monétaire (« €1,234.56 », « 1 234,56 », « -0.5 »).</summary>
    public static decimal Num(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return 0;
        var trimmed = s.Trim();
        if (Regex.IsMatch(trimmed, @"^[+-]?\d+([.,]\d+)?[eE][+-]?\d+$"))
            return decimal.TryParse(trimmed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var sci) ? sci : 0;
        var neg = s.Contains('-') && !Regex.IsMatch(s, @"\d-\d");
        var t = new string(s.Where(c => char.IsDigit(c) || c is '.' or ',').ToArray());
        int lastDot = t.LastIndexOf('.'), lastComma = t.LastIndexOf(',');
        if (lastDot >= 0 && lastComma >= 0)
            t = lastDot > lastComma ? t.Replace(",", "") : t.Replace(".", "").Replace(',', '.');
        else if (lastComma >= 0)
        {
            var parts = t.Split(',');
            // Une seule virgule : décimale, sauf « 1,000 » (milliers). « 0,005 » est toujours décimal.
            t = parts.Length == 2 && (parts[1].Length != 3 || parts[0] is "" or "0") ? t.Replace(',', '.') : t.Replace(",", "");
        }
        else if (t.Count(c => c == '.') > 1) t = t.Replace(".", "");
        return decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? (neg ? -d : d) : 0;
    }

    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.FFFFFFF", "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-ddTHH:mm:ss.FFFFFFFZ", "yyyy-MM-dd HH:mm:ss 'UTC'",
        "yy-MM-dd HH:mm:ss", "dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm", "dd/MM/yyyy", "yyyy-MM-dd", "dd.MM.yyyy HH:mm", "dd.MM.yyyy",
    ];

    public static DateTime ParseDate(string s)
    {
        s = s.Trim();
        if (DateTime.TryParseExact(s, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)) return d;
        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var o)) return o.UtcDateTime;
        if (long.TryParse(s, out var unix)) return DateTimeOffset.FromUnixTimeMilliseconds(unix > 99999999999 ? unix : unix * 1000).UtcDateTime;
        throw new FormatException(Loc.F("date illisible « {0} »", s));
    }

    private static readonly Dictionary<string, string> KrakenMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["XXBT"] = "BTC", ["XBT"] = "BTC", ["XBT.M"] = "BTC", ["XETH"] = "ETH", ["ETH2"] = "ETH", ["ETH2.S"] = "ETH", ["XXDG"] = "DOGE", ["XDG"] = "DOGE",
        ["XLTC"] = "LTC", ["XXRP"] = "XRP", ["XXLM"] = "XLM", ["XETC"] = "ETC", ["XZEC"] = "ZEC", ["XXMR"] = "XMR", ["XMLN"] = "MLN", ["XREP"] = "REP",
        ["ZEUR"] = "EUR", ["ZUSD"] = "USD", ["ZGBP"] = "GBP", ["ZCAD"] = "CAD", ["ZJPY"] = "JPY", ["ZAUD"] = "AUD", ["ZCHF"] = "CHF",
    };

    /// <summary>Symbole normalisé (codes Kraken « XXBT », variantes de staking « DOT.S », « ETH.F », « LDBTC » de Binance Earn…).</summary>
    public static string NormSym(string s)
    {
        s = s.Trim().ToUpperInvariant();
        if (KrakenMap.TryGetValue(s, out var k)) return k;
        var dot = s.IndexOf('.');
        if (dot > 0) { s = s[..dot]; if (KrakenMap.TryGetValue(s, out k)) return k; }
        if (s.EndsWith("21") && s.Length > 4 && KrakenMap.TryGetValue(s[..^2], out k)) return k;
        if (s.StartsWith("LD") && s.Length > 4) s = s[2..]; // Binance Simple Earn (LDBTC = BTC placé)
        return s;
    }

    private static string Hash(string platform, IEnumerable<string> parts)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(platform + "|" + string.Join("|", parts)));
        return platform + ":" + Convert.ToHexString(bytes, 0, 12);
    }

    // ---------------------------------------------------------------- Binance (historique des transactions)

    private static readonly string[] BinanceTradeOps =
    [
        "buy", "sell", "transaction related", "transaction buy", "transaction spend", "transaction sold", "transaction revenue",
        "transaction fee", "fee", "binance convert", "large otc trading", "small assets exchange bnb", "buy crypto",
        "auto-invest transaction", "convert", "trading fee", "transaction fee rebate",
    ];

    private static List<RawTx> ParseBinanceLedger(List<string> header, List<List<string>> data, ParseContext ctx)
    {
        var g = Getter(header);
        var list = new List<RawTx>();
        var lines = data.Select(r => (Time: g(r, "UTC_Time"), Account: g(r, "Account"), Op: g(r, "Operation"), Coin: NormSym(g(r, "Coin")),
            Change: Num(g(r, "Change")), Raw: string.Join(",", r))).Where(l => l.Coin.Length > 0 && l.Change != 0).ToList();

        var trades = new List<(string Time, string Account, string Op, string Coin, decimal Change, string Raw)>();
        foreach (var l in lines)
        {
            var op = l.Op.ToLowerInvariant();
            if (BinanceTradeOps.Contains(op)) { trades.Add(l); continue; }
            if (op.Contains("deposit") || op.Contains("withdraw") || op.Contains("transfer") || op.Contains("subscription") ||
                op.Contains("redemption") || op.Contains("send") || op.Contains("p2p") || op.Contains("payment"))
            { ctx.Transfers++; continue; }
            bool staking = op.Contains("interest") || op.Contains("staking") || op.Contains("savings") || op.Contains("earn") || op.Contains("launchpool");
            bool reward = op.Contains("distribution") || op.Contains("airdrop") || op.Contains("reward") || op.Contains("cashback") ||
                          op.Contains("commission") || op.Contains("kickback") || op.Contains("mining") || op.Contains("bonus") || op.Contains("crypto box");
            if ((staking || reward) && l.Change > 0)
            {
                list.Add(new RawTx
                {
                    DateUtc = ParseDate(l.Time), InSym = l.Coin, InQty = l.Change, Hint = staking ? RawHint.Staking : RawHint.Reward,
                    Key = Hash("binance", [l.Raw]), Note = "Binance · " + l.Op,
                });
            }
            else ctx.Other++;
        }

        foreach (var grp in trades.GroupBy(t => (t.Time, t.Account)))
        {
            var date = ParseDate(grp.Key.Time);
            var fees = grp.Where(t => t.Op.Contains("fee", StringComparison.OrdinalIgnoreCase) && !t.Op.Contains("rebate", StringComparison.OrdinalIgnoreCase)).ToList();
            var moves = grp.Except(fees).GroupBy(t => t.Coin).Select(c => (Coin: c.Key, Qty: c.Sum(x => x.Change))).Where(c => c.Qty != 0).ToList();
            var ins = moves.Where(m => m.Qty > 0).ToList();
            var outs = moves.Where(m => m.Qty < 0).ToList();
            var fee = fees.GroupBy(f => f.Coin).Select(c => (Coin: c.Key, Qty: -c.Sum(x => x.Change))).Where(f => f.Qty > 0).ToList();
            var key = Hash("binance", grp.Select(x => x.Raw));
            if (ins.Count == 0 && outs.Count == 0) continue;
            if (ins.Count <= 1 && outs.Count <= 1)
            {
                var r = new RawTx
                {
                    DateUtc = date, InSym = ins.FirstOrDefault().Coin, InQty = ins.FirstOrDefault().Qty,
                    OutSym = outs.FirstOrDefault().Coin, OutQty = -outs.FirstOrDefault().Qty, Key = key, Note = "Binance",
                };
                if (fee.Count > 0) { r.FeeSym = fee[0].Coin; r.FeeQty = fee[0].Qty; }
                list.Add(r);
            }
            else if (ins.Count == 1)
            {
                // Plusieurs petites cryptos converties en une seule (ex. « petits soldes » → BNB) : une opération par crypto cédée.
                int i = 0;
                foreach (var o in outs)
                    list.Add(new RawTx
                    {
                        DateUtc = date, InSym = ins[0].Coin, InQty = ins[0].Qty / outs.Count, OutSym = o.Coin, OutQty = -o.Qty,
                        Key = key + "-" + i++, Note = "Binance · conversion groupée (quantité reçue répartie)",
                    });
            }
            else
            {
                ctx.Warn(Loc.F("{0:dd/MM/yyyy HH:mm} : opération Binance complexe ignorée ({1})", date, string.Join(", ", moves.Select(m => m.Coin))));
                ctx.Other++;
            }
        }
        return list;
    }

    // ---------------------------------------------------------------- Binance (historique des trades)

    private static List<RawTx> ParseBinanceTrades(List<string> header, List<List<string>> data, ParseContext ctx)
    {
        var g = Getter(header);
        var list = new List<RawTx>();
        foreach (var r in data)
        {
            var (execQty, execSym) = SplitAmount(g(r, "Executed"));
            var (amtQty, amtSym) = SplitAmount(g(r, "Amount"));
            var (feeQty, feeSym) = SplitAmount(g(r, "Fee"));
            if (execSym.Length == 0 || amtSym.Length == 0) { ctx.Other++; continue; }
            var buy = g(r, "Side").Equals("BUY", StringComparison.OrdinalIgnoreCase);
            list.Add(new RawTx
            {
                DateUtc = ParseDate(g(r, "Date(UTC)|Date")),
                InSym = buy ? execSym : amtSym, InQty = buy ? execQty : amtQty,
                OutSym = buy ? amtSym : execSym, OutQty = buy ? amtQty : execQty,
                FeeSym = feeSym.Length > 0 ? feeSym : null, FeeQty = feeQty,
                Key = Hash("binance-trade", r), Note = "Binance · " + g(r, "Pair"),
            });
        }
        return list;
    }

    /// <summary>« 0.00100000BTC » → (0.001, BTC).</summary>
    public static (decimal, string) SplitAmount(string s)
    {
        var m = Regex.Match(s.Trim(), @"^([\d.,Ee+-]+)\s*([A-Za-z][A-Za-z0-9]*)$");
        return m.Success ? (Num(m.Groups[1].Value), NormSym(m.Groups[2].Value)) : (Num(s), "");
    }

    // ---------------------------------------------------------------- Coinbase

    private static List<RawTx> ParseCoinbase(List<string> header, List<List<string>> data, ParseContext ctx)
    {
        var g = Getter(header);
        var list = new List<RawTx>();
        foreach (var r in data)
        {
            var type = g(r, "Transaction Type").ToLowerInvariant();
            var asset = NormSym(g(r, "Asset"));
            var qty = Math.Abs(Num(g(r, "Quantity Transacted")));
            var ccy = g(r, "Price Currency|Spot Price Currency").ToUpperInvariant();
            var price = Num(g(r, "Price at Transaction|Spot Price at Transaction"));
            var subtotal = Math.Abs(Num(g(r, "Subtotal")));
            var fees = Math.Abs(Num(g(r, "Fees and/or Spread|Fees")));
            var notes = g(r, "Notes");
            var value = subtotal > 0 ? subtotal : qty * price;
            var date = ParseDate(g(r, "Timestamp"));
            var key = Hash("coinbase", r);
            if (asset.Length == 0 || qty == 0) { ctx.Other++; continue; }

            if (type.Contains("buy"))
            {
                var raw = new RawTx { DateUtc = date, InSym = asset, InQty = qty, OutSym = ccy, OutQty = value, Value = value, ValueCcy = ccy, FeeSym = ccy, FeeQty = fees, Key = key, Note = "Coinbase" };
                // Advanced Trade contre une crypto (« Bought 0.01 BTC for 300 USDC on BTC-USDC ») : c'est un swap.
                var m = Regex.Match(notes, @"for\s+([\d.,]+)\s+([A-Za-z0-9]+)\s+on\s+[A-Za-z0-9]+-([A-Za-z0-9]+)", RegexOptions.IgnoreCase);
                if (m.Success && !IsFiat(m.Groups[2].Value)) { raw.OutSym = NormSym(m.Groups[2].Value); raw.OutQty = Num(m.Groups[1].Value); }
                list.Add(raw);
            }
            else if (type.Contains("sell"))
            {
                var raw = new RawTx { DateUtc = date, OutSym = asset, OutQty = qty, InSym = ccy, InQty = value, Value = value, ValueCcy = ccy, FeeSym = ccy, FeeQty = fees, Key = key, Note = "Coinbase" };
                var m = Regex.Match(notes, @"for\s+([\d.,]+)\s+([A-Za-z0-9]+)\s+on\s+", RegexOptions.IgnoreCase);
                if (m.Success && !IsFiat(m.Groups[2].Value)) { raw.InSym = NormSym(m.Groups[2].Value); raw.InQty = Num(m.Groups[1].Value); }
                list.Add(raw);
            }
            else if (type.Contains("convert"))
            {
                var m = Regex.Match(notes, @"Converted\s+([\d.,]+)\s+([A-Za-z0-9]+)\s+to\s+([\d.,]+)\s+([A-Za-z0-9]+)", RegexOptions.IgnoreCase);
                if (!m.Success) { ctx.Warn(Loc.F("{0:dd/MM/yyyy} : conversion Coinbase illisible ({1})", date, notes)); ctx.Other++; continue; }
                list.Add(new RawTx
                {
                    DateUtc = date, OutSym = NormSym(m.Groups[2].Value), OutQty = Num(m.Groups[1].Value),
                    InSym = NormSym(m.Groups[4].Value), InQty = Num(m.Groups[3].Value), Value = value, ValueCcy = ccy,
                    FeeSym = ccy, FeeQty = fees, Key = key, Note = "Coinbase · conversion",
                });
            }
            else if (type.Contains("reward") || type.Contains("income") || type.Contains("earn") || type.Contains("staking") || type.Contains("airdrop"))
            {
                list.Add(new RawTx
                {
                    DateUtc = date, InSym = asset, InQty = qty, Value = value > 0 ? value : null, ValueCcy = ccy,
                    Hint = type.Contains("staking") || type.Contains("inflation") ? RawHint.Staking : RawHint.Reward,
                    Key = key, Note = "Coinbase · " + g(r, "Transaction Type"),
                });
            }
            else if (type.Contains("send") || type.Contains("receive") || type.Contains("deposit") || type.Contains("withdraw")) ctx.Transfers++;
            else ctx.Other++;
        }
        return list;
    }

    // ---------------------------------------------------------------- Kraken (registres)

    private static List<RawTx> ParseKraken(List<string> header, List<List<string>> data, ParseContext ctx)
    {
        var g = Getter(header);
        var list = new List<RawTx>();
        var rows = data.Select(r => (Ref: g(r, "refid"), Time: g(r, "time"), Type: g(r, "type").ToLowerInvariant(), Sub: g(r, "subtype").ToLowerInvariant(),
            Asset: NormSym(g(r, "asset")), Amount: Num(g(r, "amount")), Fee: Num(g(r, "fee")), Raw: r)).ToList();
        foreach (var grp in rows.GroupBy(x => x.Ref))
        {
            var first = grp.First();
            var types = grp.Select(x => x.Type).ToHashSet();
            var date = ParseDate(first.Time);
            var key = Hash("kraken", grp.SelectMany(x => x.Raw));
            if (types.Overlaps(["trade", "spend", "receive"]))
            {
                var inLeg = grp.Where(x => x.Amount > 0).ToList();
                var outLeg = grp.Where(x => x.Amount < 0).ToList();
                if (inLeg.Count != 1 || outLeg.Count != 1) { ctx.Warn(Loc.F("{0:dd/MM/yyyy} : échange Kraken incomplet ({1})", date, first.Ref)); ctx.Other++; continue; }
                var i = inLeg[0]; var o = outLeg[0];
                var r = new RawTx
                {
                    DateUtc = date, InSym = i.Asset, InQty = i.Amount - i.Fee, OutSym = o.Asset, OutQty = -o.Amount, Key = key, Note = "Kraken",
                };
                // Frais payés dans la devise cédée : comptés à part (ils s'ajoutent au coût). Frais dans la crypto reçue : déjà déduits.
                if (o.Fee > 0) { r.FeeSym = o.Asset; r.FeeQty = o.Fee; }
                list.Add(r);
            }
            else
            {
                foreach (var x in grp)
                {
                    bool reward = (x.Type is "staking" && x.Sub is "" or "reward") || (x.Type is "earn" && x.Sub is "reward") || x.Type is "dividend" or "airdrop";
                    if (reward && x.Amount > 0)
                        list.Add(new RawTx
                        {
                            DateUtc = date, InSym = x.Asset, InQty = x.Amount - x.Fee, Hint = x.Type == "airdrop" ? RawHint.Reward : RawHint.Staking,
                            Key = Hash("kraken", x.Raw), Note = "Kraken · " + x.Type,
                        });
                    else if (x.Type is "deposit" or "withdrawal" or "transfer" or "earn" or "staking") ctx.Transfers++;
                    else ctx.Other++;
                }
            }
        }
        return list;
    }

    // ---------------------------------------------------------------- Bitpanda

    private static List<RawTx> ParseBitpanda(List<string> header, List<List<string>> data, ParseContext ctx)
    {
        var g = Getter(header);
        var list = new List<RawTx>();
        foreach (var r in data)
        {
            var cls = g(r, "Asset class").ToLowerInvariant();
            var type = g(r, "Transaction Type").ToLowerInvariant();
            if (cls.Length > 0 && !cls.Contains("crypto")) { ctx.Other++; continue; }
            var asset = NormSym(g(r, "Asset"));
            var qty = Math.Abs(Num(g(r, "Amount Asset")));
            var fiatAmt = Math.Abs(Num(g(r, "Amount Fiat")));
            var fiat = g(r, "Fiat").ToUpperInvariant();
            var fee = Math.Abs(Num(g(r, "Fee")));
            var feeAsset = NormSym(g(r, "Fee asset"));
            var date = ParseDate(g(r, "Timestamp"));
            var key = Hash("bitpanda", [g(r, "Transaction ID"), type, asset]);
            var inOut = g(r, "In/Out").ToLowerInvariant();
            if (qty == 0) { ctx.Other++; continue; }
            switch (type)
            {
                case "buy":
                    list.Add(new RawTx { DateUtc = date, InSym = asset, InQty = qty, OutSym = fiat, OutQty = fiatAmt, Value = fiatAmt, ValueCcy = fiat,
                        FeeSym = fee > 0 ? feeAsset : null, FeeQty = fee, Key = key, Note = "Bitpanda" });
                    break;
                case "sell":
                    list.Add(new RawTx { DateUtc = date, OutSym = asset, OutQty = qty, InSym = fiat, InQty = fiatAmt, Value = fiatAmt, ValueCcy = fiat,
                        FeeSym = fee > 0 ? feeAsset : null, FeeQty = fee, Key = key, Note = "Bitpanda" });
                    break;
                case "transfer" when inOut == "incoming":
                case "reward":
                case "airdrop":
                    list.Add(new RawTx { DateUtc = date, InSym = asset, InQty = qty, Value = fiatAmt > 0 ? fiatAmt : null, ValueCcy = fiat,
                        Hint = RawHint.Reward, Key = key, Note = "Bitpanda · " + type });
                    break;
                default:
                    if (type.StartsWith("transfer") || type is "deposit" or "withdrawal") ctx.Transfers++;
                    else ctx.Other++;
                    break;
            }
        }
        return list;
    }

    // ---------------------------------------------------------------- Format générique CryptoFolio

    private static List<RawTx> ParseGeneric(List<string> header, List<List<string>> data, ParseContext ctx)
    {
        var g = Getter(header);
        var list = new List<RawTx>();
        foreach (var r in data)
        {
            var type = g(r, "type").ToLowerInvariant();
            var hint = type switch
            {
                "staking" => RawHint.Staking,
                "reward" or "récompense" or "recompense" or "airdrop" => RawHint.Reward,
                _ => RawHint.Trade,
            };
            var inSym = g(r, "received_asset"); var outSym = g(r, "sent_asset");
            var value = Num(g(r, "value"));
            list.Add(new RawTx
            {
                DateUtc = ParseDate(g(r, "date")),
                InSym = inSym.Length > 0 ? NormSym(inSym) : null, InQty = Math.Abs(Num(g(r, "received_qty"))),
                OutSym = outSym.Length > 0 ? NormSym(outSym) : null, OutQty = Math.Abs(Num(g(r, "sent_qty"))),
                Value = value > 0 ? value : null, ValueCcy = g(r, "value_currency") is { Length: > 0 } vc ? vc.ToUpperInvariant() : "USD",
                FeeQty = Math.Abs(Num(g(r, "fee"))), FeeSym = g(r, "fee_currency") is { Length: > 0 } fc ? fc.ToUpperInvariant() : "USD",
                Hint = hint, Key = Hash("csv", r), Note = g(r, "note") is { Length: > 0 } n ? n : null,
            });
        }
        return list;
    }

    // ---------------------------------------------------------------- Conversion en opérations

    public static async Task<ImportedOperation?> ToOperationAsync(RawTx r, IHistoricalRates rates, CancellationToken ct = default)
    {
        bool inFiat = IsFiat(r.InSym), outFiat = IsFiat(r.OutSym);
        bool hasIn = !string.IsNullOrEmpty(r.InSym) && r.InQty > 0, hasOut = !string.IsNullOrEmpty(r.OutSym) && r.OutQty > 0;
        bool estimated = false;

        async Task<decimal?> Usd(string? sym, decimal qty)
        {
            if (string.IsNullOrEmpty(sym) || qty == 0) return 0;
            var rate = await rates.UsdPerUnitAsync(sym, r.DateUtc, ct);
            return rate is > 0 ? qty * rate.Value : null;
        }

        // Valeur de l'opération en USD : celle donnée par la plateforme, sinon la partie fiat / stablecoin, sinon le cours du jour.
        async Task<decimal?> ValueUsd()
        {
            if (r.Value is > 0 && !string.IsNullOrEmpty(r.ValueCcy)) { var v = await Usd(r.ValueCcy, r.Value.Value); if (v is > 0) return v; }
            if (outFiat || UsdStables.Contains(r.OutSym ?? "") || EurStables.Contains(r.OutSym ?? "")) { var v = await Usd(r.OutSym, r.OutQty); if (v is > 0) return v; }
            if (inFiat || UsdStables.Contains(r.InSym ?? "") || EurStables.Contains(r.InSym ?? "")) { var v = await Usd(r.InSym, r.InQty); if (v is > 0) return v; }
            estimated = true;
            if (hasOut && !outFiat && await Usd(r.OutSym, r.OutQty) is > 0 and var vo) return vo;
            if (hasIn && !inFiat && await Usd(r.InSym, r.InQty) is > 0 and var vi) return vi;
            return null;
        }

        decimal feeUsd = 0;
        var inQty = r.InQty;
        if (r.FeeQty > 0 && !string.IsNullOrEmpty(r.FeeSym))
        {
            if (r.FeeSym == r.InSym && !inFiat) inQty -= r.FeeQty;          // frais prélevés sur la crypto reçue : quantité nette
            else feeUsd = await Usd(r.FeeSym, r.FeeQty) ?? 0;              // frais en devise ou dans une autre crypto (ex. BNB)
        }
        if (inQty < 0) inQty = 0;

        decimal? eurRate = null;
        var eurUsd = await rates.UsdPerUnitAsync("EUR", r.DateUtc, ct);
        if (eurUsd is > 0) eurRate = Math.Round(eurUsd.Value, 6);

        if (r.Hint is RawHint.Reward or RawHint.Staking && hasIn && !inFiat)
        {
            var v = r.Value is > 0 ? await Usd(r.ValueCcy, r.Value.Value) : await Usd(r.InSym, inQty);
            return new ImportedOperation(r.DateUtc, r.Hint == RawHint.Staking ? TxKind.Staking : TxKind.Reward, r.InSym, inQty, null, 0,
                Math.Round(v ?? 0, 2), 0, eurRate, r.Note, r.Key, r.Value is null);
        }
        if (hasIn && !inFiat && (!hasOut || outFiat))
        {
            var v = await ValueUsd() ?? throw new InvalidOperationException(Loc.F("cours de {0} introuvable", r.InSym));
            return new ImportedOperation(r.DateUtc, TxKind.Buy, r.InSym, inQty, null, 0, Math.Round(v, 2), Math.Round(feeUsd, 2),
                eurRate, r.Note, r.Key, estimated);
        }
        if (hasOut && !outFiat && (!hasIn || inFiat))
        {
            var v = await ValueUsd() ?? throw new InvalidOperationException(Loc.F("cours de {0} introuvable", r.OutSym));
            return new ImportedOperation(r.DateUtc, TxKind.Sell, null, 0, r.OutSym, r.OutQty, Math.Round(v, 2), Math.Round(feeUsd, 2),
                eurRate, r.Note, r.Key, estimated);
        }
        if (hasIn && hasOut && !inFiat && !outFiat)
        {
            if (r.InSym == r.OutSym) return null;
            var v = await ValueUsd() ?? throw new InvalidOperationException(Loc.F("cours de {0} introuvable", r.OutSym + "/" + r.InSym));
            return new ImportedOperation(r.DateUtc, TxKind.Swap, r.InSym, inQty, r.OutSym, r.OutQty, Math.Round(v, 2), Math.Round(feeUsd, 2),
                eurRate, r.Note, r.Key, estimated);
        }
        return null; // fiat contre fiat, ligne vide…
    }
}

/// <summary>
/// Cours historiques en ligne, sans clé : devises via la BCE (frankfurter.app), cryptos via CoinGecko (365 derniers jours ;
/// au-delà, le cours actuel sert d'estimation). Les résultats sont gardés en mémoire pendant l'import.
/// </summary>
public sealed class OnlineHistoricalRates(HttpClient http, PublicMarketClient gecko) : IHistoricalRates
{
    private readonly Dictionary<string, SortedList<DateTime, decimal>?> _fiat = [];
    private readonly Dictionary<string, (SortedList<DateTime, decimal> Daily, decimal? Current)?> _crypto = [];
    private DateTime _from = DateTime.UtcNow.Date.AddYears(-12);

    /// <summary>Période couverte par l'import (limite le volume téléchargé).</summary>
    public void SetRange(DateTime fromUtc) => _from = fromUtc.Date.AddDays(-7);

    public async Task<decimal?> UsdPerUnitAsync(string symbol, DateTime dateUtc, CancellationToken ct = default)
    {
        symbol = symbol.ToUpperInvariant();
        if (symbol == "USD" || CsvImport.UsdStables.Contains(symbol)) return 1m;
        if (CsvImport.EurStables.Contains(symbol)) symbol = "EUR";
        if (CsvImport.IsFiat(symbol)) return await FiatAsync(symbol, dateUtc, ct);
        return await CryptoAsync(symbol, dateUtc, ct);
    }

    private static decimal? Nearest(SortedList<DateTime, decimal> s, DateTime d)
    {
        if (s.Count == 0) return null;
        var keys = s.Keys;
        int lo = 0, hi = keys.Count - 1, best = 0;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (keys[mid] <= d) { best = mid; lo = mid + 1; } else hi = mid - 1;
        }
        return s.Values[best];
    }

    private async Task<decimal?> FiatAsync(string ccy, DateTime date, CancellationToken ct)
    {
        if (!_fiat.TryGetValue(ccy, out var series))
        {
            series = null;
            try
            {
                var url = $"https://api.frankfurter.app/{_from:yyyy-MM-dd}..?from={ccy}&to=USD";
                using var resp = await http.GetAsync(url, ct);
                if (resp.IsSuccessStatusCode)
                {
                    using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                    series = new SortedList<DateTime, decimal>();
                    foreach (var day in doc.RootElement.GetProperty("rates").EnumerateObject())
                        if (day.Value.TryGetProperty("USD", out var v) && v.TryGetDecimal(out var rate))
                            series[DateTime.ParseExact(day.Name, "yyyy-MM-dd", CultureInfo.InvariantCulture)] = rate;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { }
            _fiat[ccy] = series;
        }
        return series is null ? null : Nearest(series, date.Date);
    }

    private async Task<decimal?> CryptoAsync(string sym, DateTime date, CancellationToken ct)
    {
        if (!_crypto.TryGetValue(sym, out var data))
        {
            data = null;
            try
            {
                var match = PublicMarketClient.PickMatch(sym, null, await gecko.GetBySymbolsAsync([sym], ct));
                if (match is not null)
                {
                    SortedList<DateTime, decimal> daily = new();
                    try
                    {
                        foreach (var (t, p) in await gecko.GetUsdHistoryAsync(match.Id, 365, ct))
                            if (p > 0) daily[t.Date] = (decimal)p;
                    }
                    catch (MarketDataException) { }
                    data = (daily, match.Price);
                }
            }
            catch (MarketDataException) { }
            _crypto[sym] = data;
        }
        if (data is not { } d) return null;
        if (d.Daily.Count > 0 && date.Date >= d.Daily.Keys[0]) return Nearest(d.Daily, date.Date);
        return d.Current; // plus ancien que l'historique gratuit : estimation au cours actuel
    }
}

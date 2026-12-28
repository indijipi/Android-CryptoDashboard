using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CryptoFolio.Core.Localization;

namespace CryptoFolio.App.Services;

/// <summary>Devise d'affichage choisie par l'utilisateur (USD ou EUR via le cours de l'EURC).</summary>
public sealed partial class DisplayCurrency : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Symbol), nameof(Code))]
    private bool _isEur;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Symbol), nameof(Code))]
    private decimal? _eurUsd;

    public event EventHandler? Changed;

    private bool UseEur => IsEur && EurUsd is > 0;
    public string Symbol => UseEur ? "€" : "$";
    public string Code => UseEur ? "EUR" : "USD";

    partial void OnIsEurChanged(bool value) => Changed?.Invoke(this, EventArgs.Empty);
    partial void OnEurUsdChanged(decimal? value) => Changed?.Invoke(this, EventArgs.Empty);

    public decimal Convert(decimal usd) => UseEur ? usd / EurUsd!.Value : usd;
    public decimal ToUsd(decimal amount) => UseEur ? amount * EurUsd!.Value : amount;

    public string Money(decimal usd, int decimals = 2) => Fmt.WithSymbol(Convert(usd), Symbol, v => Fmt.Number(v, decimals));
    public string SignedMoney(decimal usd) => (usd > 0 ? "+" : "") + Money(usd);
    public string Price(decimal? usd) => usd is { } v ? Fmt.WithSymbol(Convert(v), Symbol, Fmt.Price) : "—";
}

public static class Fmt
{
    /// <summary>Culture d'affichage (français ou anglais, voir <see cref="CryptoFolio.Core.Localization.Loc"/>).</summary>
    public static CultureInfo Culture => CryptoFolio.Core.Localization.Loc.Culture;

    public static string Number(decimal v, int decimals) => v.ToString("N" + decimals, Culture);

    /// <summary>Montant avec son symbole monétaire : « 1 234,56 $ » en français, « $1,234.56 » (« -$12.00 ») en anglais.</summary>
    public static string WithSymbol(decimal v, string symbol, Func<decimal, string> format) =>
        Loc.IsEnglish ? (v < 0 ? "-" : "") + symbol + format(Math.Abs(v)) : format(v) + " " + symbol;

    /// <summary>Prix avec un nombre de décimales adapté à sa grandeur (BTC à 2 décimales, petits tokens à 4 chiffres significatifs).</summary>
    public static string Price(decimal v)
    {
        var a = Math.Abs(v);
        if (a == 0) return "0";
        if (a >= 1000) return v.ToString("N2", Culture);
        if (a >= 1) return v.ToString("#,##0.00##", Culture);
        var digits = Math.Min(12, (int)Math.Ceiling(-Math.Log10((double)a)) + 3);
        return v.ToString("0." + new string('0', digits), Culture).TrimEnd('0');
    }

    public static string Qty(decimal v) => v.ToString("#,##0.########", Culture);

    /// <summary>Signe pour cent : « 12 % » en français, « 12% » en anglais.</summary>
    public static string PercentSign => Loc.IsEnglish ? "%" : " %";

    public static string Pct(double? v, bool signed = true) => v is { } p ? SignedPct(p * 100, signed) : "—";

    /// <summary>Variation déjà exprimée en pourcentage (ex. percent_change_24h de CoinMarketCap).</summary>
    public static string RawPct(double? v) => v is { } p ? SignedPct(p, true) : "—";

    /// <summary>« +1,25 % », « -0,40 % » (anglais : « +1.25% ») ; une valeur qui s'arrondit à zéro s'affiche « 0,00 % » (jamais « -0,00 % »).</summary>
    private static string SignedPct(double pct, bool signed)
    {
        var r = Math.Round(pct, 2);
        var suffix = PercentSign;
        if (r == 0) return 0d.ToString("N2", Culture) + suffix;
        return (signed && r > 0 ? "+" : "") + r.ToString("N2", Culture) + suffix;
    }

    public static string Ago(DateTime? utc)
    {
        if (utc is null) return Loc.T("jamais");
        var d = DateTime.UtcNow - utc.Value;
        if (d.TotalMinutes < 1) return Loc.T("à l'instant");
        if (d.TotalMinutes < 60) return Loc.F("il y a {0} min", (int)d.TotalMinutes);
        if (d.TotalHours < 24) return Loc.F("il y a {0} h", (int)d.TotalHours);
        return utc.Value.ToLocalTime().ToString("g", Culture);
    }

    /// <summary>« jeudi 19 novembre 2026 à 14:32 » (anglais : « Thursday, November 19, 2026 at 2:32 PM »), heure locale.</summary>
    public static string LongDateTime(DateTime utc) => utc.ToLocalTime().ToString(Loc.T("dddd d MMMM yyyy 'à' HH:mm"), Culture);

    /// <summary>« Cours du 19/11/2026 à 14:32 (il y a 2 h) » ou « Cours jamais mis à jour ».</summary>
    public static string LastUpdate(DateTime? utc) => utc is { } u
        ? Loc.F("Cours du {0}", u.ToLocalTime().ToString(Loc.T("dd/MM/yyyy 'à' HH:mm"), Culture)) + (DateTime.UtcNow - u < TimeSpan.FromHours(24) ? $" ({Ago(u)})" : "")
        : Loc.T("Cours jamais mis à jour");

    public static bool TryParseDecimal(string? s, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Replace(" ", "").Replace(" ", "").Replace(" ", "").Replace("$", "").Replace("€", "").Trim();
        // Accepte « 1234,56 » comme « 1234.56 ».
        if (s.Contains(',') && !s.Contains('.')) s = s.Replace(',', '.');
        else s = s.Replace(",", "");
        return decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}

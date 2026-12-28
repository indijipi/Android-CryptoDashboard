using System.Globalization;

namespace CryptoFolio.Core.Localization;

/// <summary>
/// Traduction de l'interface. Le texte français sert de clé : <c>Loc.T("Tableau de bord")</c> renvoie « Dashboard » en anglais,
/// et le texte français tel quel sinon (ou si la traduction manque). Les textes avec des valeurs utilisent un format composite :
/// <c>Loc.F("{0} opération(s) ajoutée(s)", n)</c>.
/// Chaque projet enregistre ses traductions au démarrage avec <see cref="Add"/> (Core le fait lui-même).
/// La langue est choisie au démarrage (un changement s'applique au prochain lancement).
/// </summary>
public static class Loc
{
    public const string Auto = "auto", French = "fr", English = "en";

    private static readonly Dictionary<string, string> En = new(StringComparer.Ordinal);

    static Loc() => Add(CoreStrings.En);

    /// <summary>Langue active : « fr » ou « en ».</summary>
    public static string Language { get; private set; } = French;

    public static bool IsEnglish => Language == English;

    /// <summary>Culture des nombres et des dates : « 1 234,56 » et « 19/11/2026 » en français, « 1,234.56 » et « 11/19/2026 » en anglais.</summary>
    public static CultureInfo Culture => IsEnglish ? CultureInfo.GetCultureInfo("en-US") : CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>Langues proposées dans les paramètres (code, libellé).</summary>
    public static readonly (string Code, string Label)[] Choices =
        [(Auto, "Automatique (langue du système) / Automatic"), (French, "Français"), (English, "English")];

    /// <summary>
    /// Applique le choix enregistré : « fr », « en » ou « auto » (null) = langue du système (français si le système est en français, anglais sinon).
    /// </summary>
    public static void SetLanguage(string? choice)
    {
        Language = choice switch
        {
            French => French,
            English => English,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? French : English,
        };
    }

    public static void Add(IEnumerable<KeyValuePair<string, string>> translations)
    {
        foreach (var (fr, en) in translations) En[fr] = en;
    }

    /// <summary>Traduit un texte français (renvoyé tel quel en français ou sans traduction connue).</summary>
    public static string T(string fr) => IsEnglish && En.TryGetValue(fr, out var en) ? en : fr;

    /// <summary>Traduit un format composite français puis insère les valeurs (nombres et dates selon <see cref="Culture"/>).</summary>
    public static string F(string frFormat, params object?[] args) => string.Format(Culture, T(frFormat), args);

    /// <summary>Textes français sans traduction (pour vérifier la couverture).</summary>
    public static bool Has(string fr) => En.ContainsKey(fr);
}

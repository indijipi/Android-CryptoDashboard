using CryptoFolio.Core.Localization;

namespace CryptoFolio.Mobile;

/// <summary>
/// Langue et traductions pour le code lancé sans l'application (tâche d'arrière-plan, widget) :
/// le constructeur de <see cref="App"/> ne s'est pas forcément exécuté dans ce processus.
/// </summary>
internal static class BackgroundLocalization
{
    private static readonly object Gate = new();
    private static bool _done;

    /// <summary>Applique la langue choisie (Paramètres › Langue) et enregistre les traductions, une seule fois.</summary>
    public static void Ensure()
    {
        lock (Gate)
        {
            if (_done) return;
            _done = true;
            try
            {
                Loc.SetLanguage(Preferences.Default.Get(App.LanguageKey, Loc.Auto));
                Loc.Add(MobileStrings.En);
                Loc.Add(global::CryptoFolio.App.SharedStrings.En);
            }
            catch (Exception) { /* préférences illisibles : français */ }
        }
    }

    /// <summary>L'application a déjà fait le nécessaire au démarrage.</summary>
    public static void MarkDone()
    {
        lock (Gate) _done = true;
    }
}

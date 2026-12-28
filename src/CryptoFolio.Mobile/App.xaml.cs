using System.Globalization;
using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.Views;

namespace CryptoFolio.Mobile;

public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        // Langue choisie (Paramètres › Langue) : « fr », « en » ou automatique ; CF_LANG la force (tests).
        Core.Localization.Loc.SetLanguage(Environment.GetEnvironmentVariable("CF_LANG") ?? Preferences.Default.Get(LanguageKey, Core.Localization.Loc.Auto));
        Core.Localization.Loc.Add(MobileStrings.En);
        Core.Localization.Loc.Add(global::CryptoFolio.App.SharedStrings.En);
        BackgroundLocalization.MarkDone();
        var fr = Core.Localization.Loc.Culture;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = fr;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = fr;
        _services = services;
        InitializeComponent();
        CryptoFolio.App.Services.CoinSheet.OpenUrl = url => _ = Launcher.Default.OpenAsync(url);
        // Thème choisi sur cet appareil (Paramètres › Apparence), appliqué avant l'affichage de la première page.
        ThemeColors.Apply(CryptoFolio.App.Services.Themes.Find(
            Environment.GetEnvironmentVariable("CF_THEME") ?? Preferences.Default.Get(CryptoFolio.App.Services.Themes.SettingKey, "noir")));
    }

    public static IServiceProvider Services => ((App)Current!)._services;

    /// <summary>Clé des préférences pour la langue choisie.</summary>
    public const string LanguageKey = "language";

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // Lancement visible par l'utilisateur : début du suivi (détection d'une fermeture brutale au démarrage).
        CrashLog.BeginStartup();
        // Un plantage précédent ? On affiche son rapport plutôt que de risquer de replanter.
        if (CrashLog.Read() is { } previous)
        {
            CrashLog.EndStartup();
            return new Window(new CrashPage(previous, CreateRoot)) { Title = "CryptoDashboard" };
        }
        CrashLog.Step("Création de la fenêtre");

        Page page;
        try
        {
            page = CreateRoot();
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "Démarrage");
            page = new CrashPage(CrashLog.Read() ?? ex.ToString(), null);
        }
        var window = new Window(page) { Title = "CryptoDashboard" };
        window.Resumed += (_, _) =>
        {
            try { _services.GetRequiredService<AppState>().OnResumed(); }
            catch (Exception ex) { CrashLog.Write(ex, "Reprise"); }
        };
        window.Stopped += (_, _) =>
        {
            try { _services.GetRequiredService<AppState>().OnSleep(); }
            catch (Exception ex) { CrashLog.Write(ex, "Mise en arrière-plan"); }
        };
        return window;
    }

    private Page CreateRoot() => _services.GetRequiredService<RootPage>();
}

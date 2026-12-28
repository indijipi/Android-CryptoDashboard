using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using CryptoFolio.App.Services;
using CryptoFolio.App.ViewModels;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Portfolio;
using Microsoft.Extensions.DependencyInjection;

namespace CryptoFolio.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public App()
    {
        // Langue choisie (Paramètres › Langue) : français ou anglais ; formats des nombres et dates assortis.
        // Fait ici (méthode synchrone) : une culture changée dans OnStartup (async) serait annulée après son premier await,
        // et les contrôles (sélecteur de date, graphiques) reviendraient à la culture du système.
        Core.Localization.Loc.SetLanguage(LoadLanguage());
        Core.Localization.Loc.Add(PcStrings.En);
        Core.Localization.Loc.Add(SharedStrings.En);
        var fr = Core.Localization.Loc.Culture;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = fr;
        Thread.CurrentThread.CurrentCulture = Thread.CurrentThread.CurrentUICulture = fr;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(fr.IetfLanguageTag)));
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnUnhandled;
        ThemeManager.Apply(Themes.Find(LoadThemeId()));
        CoinSheet.OpenUrl = url =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { /* pas de navigateur par défaut */ }
        };

        var services = new ServiceCollection();
        services.AddSingleton<Func<AppDbContext>>(() => new AppDbContext());
        services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(20) });
        services.AddSingleton<CoinMarketCapClient>();
        services.AddSingleton<PublicMarketClient>();
        services.AddSingleton<MarketViewModel>();
        services.AddSingleton<PortfolioService>();
        services.AddSingleton<DisplayCurrency>();
        services.AddSingleton(new SecretStore(AppDbContext.DefaultDataFolder));
        services.AddSingleton<PcAutoBackup>();
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<PortfolioViewModel>();
        services.AddSingleton<TransactionsViewModel>();
        services.AddSingleton<SimulatorViewModel>();
        services.AddSingleton<AlertsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainViewModel>();
        Services = services.BuildServiceProvider();

        var vm = Services.GetRequiredService<MainViewModel>();
        var window = new MainWindow { DataContext = vm };
        MainWindow = window;
        window.Show();

        // Alertes de prix et paliers de vente atteints : notification Windows.
        var service = Services.GetRequiredService<PortfolioService>();
        var notifier = new WindowsNotifier(id => service.DeletePriceAlertAsync(id));
        vm.AlertsRaised += hits => Dispatcher.Invoke(() =>
        {
            foreach (var h in hits.Take(5)) notifier.Show(h);
            if (hits.Count > 5) notifier.Show("CryptoDashboard", Core.Localization.Loc.F("{0} autre(s) alerte(s) atteinte(s).", hits.Count - 5));
        });

        try
        {
            await vm.InitializeAsync();
        }
        catch (Exception ex)
        {
            Log(ex);
            await Dialogs.ErrorAsync(Core.Localization.Loc.T("Impossible de charger les données : ") + ex.Message);
        }
    }

    private static string ThemeFile => Path.Combine(AppDbContext.DefaultDataFolder, "theme.txt");
    private static string LanguageFile => Path.Combine(AppDbContext.DefaultDataFolder, "language.txt");

    /// <summary>Langue choisie sur ce PC (« fr », « en » ou « auto »). La variable CF_LANG force la langue (tests).</summary>
    public static string? LoadLanguage()
    {
        if (Environment.GetEnvironmentVariable("CF_LANG") is { Length: > 0 } forced) return forced;
        try { return File.Exists(LanguageFile) ? File.ReadAllText(LanguageFile).Trim() : null; }
        catch { return null; }
    }

    public static void SaveLanguage(string code)
    {
        try
        {
            Directory.CreateDirectory(AppDbContext.DefaultDataFolder);
            File.WriteAllText(LanguageFile, code);
        }
        catch { /* langue par défaut au prochain lancement */ }
    }

    /// <summary>Thème choisi sur ce PC (Paramètres › Apparence).</summary>
    public static string? LoadThemeId()
    {
        try { return File.Exists(ThemeFile) ? File.ReadAllText(ThemeFile).Trim() : null; }
        catch { return null; }
    }

    public static void SaveThemeId(string id)
    {
        try
        {
            Directory.CreateDirectory(AppDbContext.DefaultDataFolder);
            File.WriteAllText(ThemeFile, id);
        }
        catch { /* le thème revient simplement au défaut au prochain lancement */ }
    }

    /// <summary>Relance l'application (après une restauration ou une réinitialisation).</summary>
    public static void Restart()
    {
        if (Environment.ProcessPath is { } exe)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false });
        Current.Shutdown();
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log(e.Exception);
        MessageBox.Show(Core.Localization.Loc.F("Une erreur inattendue est survenue :\n\n{0}\n\nLe détail est enregistré dans error.log (dossier des données).", e.Exception.Message), "CryptoDashboard", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void Log(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(AppDbContext.DefaultDataFolder);
            File.AppendAllText(Path.Combine(AppDbContext.DefaultDataFolder, "error.log"), $"[{DateTime.Now:O}] {ex}\n\n");
        }
        catch { /* rien de plus à faire */ }
    }
}

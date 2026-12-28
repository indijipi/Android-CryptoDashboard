using CryptoFolio.App.Services;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Portfolio;
using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.ViewModels;
using CryptoFolio.Mobile.Views;

namespace CryptoFolio.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // La base et les fichiers de l'application vont dans le stockage privé de l'app.
        Environment.SetEnvironmentVariable("CRYPTOFOLIO_DATA", FileSystem.AppDataDirectory);
        // Pas de suivi du lancement ici : le processus est aussi démarré sans fenêtre (tâche d'arrière-plan des alertes,
        // widget, bouton d'une notification). Le suivi commence à la création de la fenêtre (App.CreateWindow).

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                fonts.AddFont("MaterialIcons-Regular.ttf", "MaterialIcons");
            });

        var s = builder.Services;
        s.AddSingleton<Func<AppDbContext>>(() => new AppDbContext());
        s.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(20) });
        s.AddSingleton<CoinMarketCapClient>();
        s.AddSingleton<PublicMarketClient>();
        s.AddSingleton<PortfolioService>();
        s.AddSingleton<DisplayCurrency>();
        s.AddSingleton<MobileSecrets>();
        s.AddSingleton<MobileAutoBackup>();
        s.AddSingleton<AppState>();
        s.AddSingleton<DashboardVm>();
        s.AddSingleton<PortfolioVm>();
        s.AddSingleton<WalletDetailVm>();
        s.AddSingleton<MarketVm>();
        s.AddSingleton<TransactionsVm>();
        s.AddSingleton<SimulatorVm>();
        s.AddSingleton<AlertsVm>();
        s.AddSingleton<SettingsVm>();
        s.AddSingleton<RootPage>();
        return builder.Build();
    }
}

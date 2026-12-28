using Android.Content;
using AndroidX.Work;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Portfolio;
using CryptoFolio.Mobile.Services;
using JTimeUnit = Java.Util.Concurrent.TimeUnit;

namespace CryptoFolio.Mobile.Platforms.Android;

/// <summary>
/// Tâche d'arrière-plan (WorkManager, toutes les 30 min environ, avec connexion) : met à jour les cours,
/// vérifie les alertes de prix (une notification par alerte atteinte) et rafraîchit le widget.
/// Indépendante du conteneur MAUI : elle construit son propre <see cref="PortfolioService"/> sur la même base.
/// </summary>
public sealed class PriceRefreshWorker : Worker
{
    public PriceRefreshWorker(Context context, WorkerParameters workerParams) : base(context, workerParams) { }

    private const string UniqueName = "cryptofolio_price_refresh";
    private const string Tag = "CryptoFolio";

    /// <summary>Pas de mise à jour si la dernière date de moins de 10 min (faite par l'application, par exemple).</summary>
    private static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(10);

    /// <summary>Planifie la tâche périodique (sans effet si elle l'est déjà). Appelée au lancement de l'application.</summary>
    public static void Schedule(Context context)
    {
        try
        {
            // Fonction alertes coupée (Alertes › interrupteur) : aucune tâche d'arrière-plan, pour économiser la batterie.
            if (!Preferences.Default.Get(AlertsEnabledPref, true)) { Cancel(context); return; }
            var constraints = new Constraints.Builder()
                .SetRequiredNetworkType(NetworkType.Connected!)
                .Build();
            var builder = new PeriodicWorkRequest.Builder(Java.Lang.Class.FromType(typeof(PriceRefreshWorker)), 30, JTimeUnit.Minutes!);
            builder.SetConstraints(constraints);
            var request = (PeriodicWorkRequest)builder.Build();
            WorkManager.GetInstance(context).EnqueueUniquePeriodicWork(UniqueName, ExistingPeriodicWorkPolicy.Keep!, request);
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Warn(Tag, "Planification de la mise à jour en arrière-plan impossible : " + ex);
        }
    }

    /// <summary>Copie de l'interrupteur général des alertes, lisible avant l'ouverture de la base.</summary>
    public const string AlertsEnabledPref = "alerts_enabled";

    /// <summary>Arrête la tâche périodique (alertes coupées).</summary>
    public static void Cancel(Context context)
    {
        try { WorkManager.GetInstance(context).CancelUniqueWork(UniqueName); }
        catch (Exception ex) { global::Android.Util.Log.Warn(Tag, "Arrêt de la tâche d'arrière-plan impossible : " + ex); }
    }

    public override Result DoWork()
    {
        try
        {
            RunAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            // Jamais de plantage ni de rapport d'erreur bloquant pour une tâche d'arrière-plan :
            // simple trace (logcat), la prochaine exécution réessaiera.
            global::Android.Util.Log.Warn(Tag, "Mise à jour en arrière-plan : " + ex);
        }
        return Result.InvokeSuccess();
    }

    private static async Task RunAsync()
    {
        // Langue choisie dans les paramètres : notifications et widget dans cette langue.
        BackgroundLocalization.Ensure();

        // Même base que l'application : MauiProgram fixe CRYPTOFOLIO_DATA = FileSystem.AppDataDirectory
        // (stockage privé de l'app). On fait de même ici sans dépendre de l'initialisation de MAUI.
        var folder = FileSystem.AppDataDirectory;
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CRYPTOFOLIO_DATA")))
            Environment.SetEnvironmentVariable("CRYPTOFOLIO_DATA", folder);
        var dbPath = Path.Combine(folder, "cryptofolio.db");
        if (!File.Exists(dbPath)) return;

        // Application au premier plan : elle a sa propre mise à jour automatique.
        if (IsAppInForeground()) return;

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var service = new PortfolioService(() => new AppDbContext(dbPath), new CoinMarketCapClient(http), new PublicMarketClient(http));
        service.Initialize();
        await service.LoadAsync();
        if (service.Transactions.Count == 0) return; // base vide : rien à suivre
        if (!service.AlertsEnabled) { Preferences.Default.Set(AlertsEnabledPref, false); Cancel(global::Android.App.Application.Context); return; }

        var isEur = await service.GetSettingAsync(AppState.KeyCurrency) == "EUR";
        var fresh = service.LastRefreshUtc is { } last && DateTime.UtcNow - last < MinInterval;
        if (!fresh)
        {
            service.Market.ApiKey = await new MobileSecrets().LoadApiKeyAsync(); // null si le coffre est illisible
            var hits = new List<AlertHit>();
            service.AlertsTriggered += (_, h) => hits.AddRange(h);
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            try
            {
                await service.RefreshPricesAsync(cts.Token);
            }
            catch (Exception ex)
            {
                // Hors connexion, API indisponible… : les derniers cours connus restent en place.
                global::Android.Util.Log.Info(Tag, "Mise à jour des cours en arrière-plan impossible : " + ex.Message);
            }
            Notifier.ShowAlerts(hits);
        }

        WidgetData.SaveFrom(service, isEur);
        WidgetData.UpdateWidgets();
    }

    private static bool IsAppInForeground()
    {
        try
        {
            return AndroidX.Lifecycle.ProcessLifecycleOwner.Get().Lifecycle.CurrentState
                .IsAtLeast(AndroidX.Lifecycle.Lifecycle.State.Started!);
        }
        catch (Exception)
        {
            return false;
        }
    }
}

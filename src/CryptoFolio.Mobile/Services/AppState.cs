using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.Mobile.Services;

/// <summary>
/// État global de l'application mobile : chargement, mise à jour des cours (manuelle et automatique),
/// devise d'affichage et mode d'affichage (écran externe étroit / écran interne déplié du Z Fold).
/// </summary>
public sealed partial class AppState : ObservableObject
{
    public const string KeyAutoRefresh = "auto_refresh_minutes";
    public const string KeyCurrency = "display_currency";

    /// <summary>Largeur (en dp) à partir de laquelle on passe en mise en page « déplié » (Material : 600 dp).</summary>
    public const double WideBreakpoint = 600;

    /// <summary>
    /// Largeur (dp) à partir de laquelle on affiche deux panneaux côte à côte (liste + détail, opérations sur 2 colonnes).
    /// Z Fold 6 déplié : paysage (~823 dp) oui, portrait (~707 dp) non — chaque panneau serait trop étroit.
    /// </summary>
    public const double TwoPaneBreakpoint = 780;

    public bool IsTwoPane => Width >= TwoPaneBreakpoint;

    private IDispatcherTimer? _timer;
    private bool _refreshRunning;

    public AppState(PortfolioService service, DisplayCurrency currency, MobileSecrets secrets, MobileAutoBackup autoBackup)
    {
        Service = service;
        Currency = currency;
        Secrets = secrets;
        AutoBackup = autoBackup;
        service.Changed += (_, _) =>
        {
            Currency.EurUsd = service.EurUsd;
            UpdateStatus();
        };
        currency.Changed += (_, _) => UpdateStatus();
        service.TransactionsEdited += async (_, _) =>
        {
            var r = await AutoBackup.RunForEventAsync(Core.Backup.BackupFrequency.AfterChange);
            if (r is { Success: false }) MainThread.BeginInvokeOnMainThread(() => ShowBanner(r.Message + Loc.T(" (Paramètres › Sauvegarde automatique)")));
        };
        // --- Notifications et widget (Notifier, WidgetData) ---
        service.AlertsTriggered += (_, hits) => MainThread.BeginInvokeOnMainThread(() => Notifier.ShowAlerts(hits));
        // Interrupteur général des alertes : démarre ou arrête la vérification en arrière-plan (batterie).
        CryptoFolio.App.Services.AlertsBoard.AlertsEnabledChanged += on =>
        {
#if ANDROID
            Preferences.Default.Set(Platforms.Android.PriceRefreshWorker.AlertsEnabledPref, on);
            var ctx = global::Android.App.Application.Context;
            if (on) { Platforms.Android.PriceRefreshWorker.Schedule(ctx); _ = Notifier.EnsurePermissionAsync(); }
            else Platforms.Android.PriceRefreshWorker.Cancel(ctx);
#endif
        };
#if ANDROID
        // Alerte supprimée depuis le bouton d'une notification : la liste est rechargée.
        Platforms.Android.AlertActionReceiver.AlertDeleted += _ => MainThread.BeginInvokeOnMainThread(async () => await Service.LoadAsync());
#endif
        PropertyChanged += (_, e) => { if (e.PropertyName == nameof(IsEur)) PublishWidget(); };
        // --- fin notifications et widget ---
    }

    /// <summary>Met à jour les données et l'affichage du widget d'écran d'accueil (Android ; rien si la base est vide).</summary>
    private void PublishWidget()
    {
        WidgetData.SaveFrom(Service, Currency.IsEur);
        WidgetData.UpdateWidgets();
    }

    /// <summary>L'application passe en arrière-plan (ou se ferme) : sauvegarde si c'est le mode « à la fermeture ».</summary>
    public void OnSleep()
    {
        if (Service.Transactions.Count == 0) return;
        _ = AutoBackup.RunForEventAsync(Core.Backup.BackupFrequency.OnClose);
    }

    public PortfolioService Service { get; }
    public DisplayCurrency Currency { get; }
    public MobileSecrets Secrets { get; }
    public MobileAutoBackup AutoBackup { get; }

    private IDispatcherTimer? _backupTimer;

    /// <summary>
    /// Sauvegarde automatique si elle est due. Jamais sur une base vide (ex. juste après une réinitialisation),
    /// pour ne pas remplacer une bonne sauvegarde — en particulier le fichier unique Google Drive.
    /// </summary>
    public async Task RunAutoBackupAsync()
    {
        if (Service.Transactions.Count == 0) return;
        var r = await AutoBackup.RunIfDueAsync();
        if (r is { Success: false }) ShowBanner(r.Message + Loc.T(" (Paramètres › Sauvegarde automatique)"));
    }

    [ObservableProperty] private bool _isWide;
    [ObservableProperty] private double _width;
    [ObservableProperty] private bool _isRefreshing;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _totalValue = "";
    [ObservableProperty] private string _banner = "";
    [ObservableProperty] private bool _hasBanner;
    [ObservableProperty] private bool _hasApiKey;
    /// <summary>Aucune donnée : l'écran de bienvenue est proposé.</summary>
    [ObservableProperty] private bool _isNewUser;
    [ObservableProperty] private int _autoRefreshMinutes = 15;

    public event EventHandler? LayoutChanged;

    public void SetWidth(double width)
    {
        if (width <= 0) return;
        Width = width;
        var wide = width >= WideBreakpoint;
        if (wide != IsWide) IsWide = wide;
        LayoutChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool IsEur
    {
        get => Currency.IsEur;
        set
        {
            if (Currency.IsEur == value) return;
            Currency.IsEur = value;
            OnPropertyChanged();
            _ = Service.SetSettingAsync(KeyCurrency, value ? "EUR" : "USD");
        }
    }

    /// <summary>Charge (ou recharge après une restauration / réinitialisation) toutes les données.</summary>
    public async Task InitializeAsync()
    {
        // 1. Les données enregistrées d'abord (cours de la dernière mise à jour réussie) : elles s'affichent
        //    tout de suite, même sans connexion, et ne sont jamais remplacées par des valeurs vides.
        await Task.Run(Service.Initialize);
        Currency.IsEur = await Service.GetSettingAsync(KeyCurrency) == "EUR";
        OnPropertyChanged(nameof(IsEur));
        AutoRefreshMinutes = int.TryParse(await Service.GetSettingAsync(KeyAutoRefresh), out var m) ? m : 15;
        await Service.LoadAsync();
        PublishWidget(); // widget + autorisation des notifications (demandée une seule fois, sans attendre)
        Notifier.RequestOnce();

        // 2. La clé API (coffre sécurisé d'Android) : une erreur de lecture ne bloque pas l'affichage.
        string? key = null;
        try { key = await Secrets.LoadApiKeyAsync(); }
        catch (Exception ex) { CrashLog.Write(ex, "Lecture de la clé API"); }
        Service.Market.ApiKey = key;
        HasApiKey = !string.IsNullOrEmpty(key);

        IsNewUser = Service.Transactions.Count == 0 && Service.Assets.Count == 0;
        // Mise à jour des cours en parallèle : le démarrage ne l'attend pas (un service de cours lent ou saturé
        // retardait la fin du lancement, et fermer l'application pendant ce temps affichait une fausse erreur au lancement suivant).
        if (!IsNewUser) _ = RefreshAsync();
        ConfigureTimer();

        AutoBackup.Reload();
        await RunAutoBackupAsync();
        if (_backupTimer is null)
        {
            _backupTimer = Application.Current!.Dispatcher.CreateTimer();
            _backupTimer.Interval = TimeSpan.FromMinutes(30);
            _backupTimer.Tick += async (_, _) => await RunAutoBackupAsync();
            _backupTimer.Start();
        }
    }

    public async Task SetAutoRefreshAsync(int minutes)
    {
        AutoRefreshMinutes = minutes;
        await Service.SetSettingAsync(KeyAutoRefresh, minutes.ToString());
        ConfigureTimer();
    }

    private void ConfigureTimer()
    {
        _timer?.Stop();
        if (AutoRefreshMinutes <= 0) return;
        _timer ??= Application.Current!.Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMinutes(AutoRefreshMinutes);
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private async void OnTick(object? sender, EventArgs e) => await RefreshAsync();

    /// <summary>Au retour dans l'application, mise à jour si les cours datent de plus que l'intervalle choisi.</summary>
    public void OnResumed()
    {
        _ = RunAutoBackupAsync();
        if (AutoRefreshMinutes <= 0) return;
        if (Service.LastRefreshUtc is { } last && DateTime.UtcNow - last < TimeSpan.FromMinutes(AutoRefreshMinutes)) return;
        _ = RefreshAsync();
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        // Garde distincte de IsRefreshing : le « tirer pour actualiser » met IsRefreshing à vrai AVANT
        // d'appeler cette commande ; tester IsRefreshing ici bloquait toute mise à jour manuelle.
        if (_refreshRunning) return;
        _refreshRunning = true;
        IsRefreshing = true;
        try
        {
            await Service.RefreshPricesAsync();
            PublishWidget();
            HasBanner = false;
            if (Service.PartialRefreshWarning is { } w)
                ShowBanner(w);
            else if (Service.Result.Warnings.Count > 0)
                ShowBanner(Loc.F("{0} incohérence(s) dans vos opérations (quantités cédées supérieures aux quantités détenues).", Service.Result.Warnings.Count));
        }
        catch (Exception ex)
        {
            // Hors connexion : les cours de la dernière mise à jour restent affichés.
            ShowBanner(Loc.T("Mise à jour impossible : ") + ex.Message);
        }
        finally
        {
            _refreshRunning = false;
            IsRefreshing = false;
            UpdateStatus();
        }
    }

    [RelayCommand]
    private void CloseBanner() => HasBanner = false;

    public void ShowBanner(string text)
    {
        Banner = text;
        HasBanner = true;
    }

    public void UpdateStatus()
    {
        Status = Fmt.LastUpdate(Service.LastRefreshUtc) + (Service.LastRefreshError is null ? "" : Loc.T(" · hors ligne"))
                 + (Service.LastRefreshUtc is null ? "" : Loc.T(" · Données ") + Service.PriceSource);
        TotalValue = Currency.Money(Service.Result.TotalValueUsd);
    }
}

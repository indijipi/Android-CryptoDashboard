using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Portfolio;
using Wpf.Ui.Controls;

namespace CryptoFolio.App.ViewModels;

public sealed record NavItem(string Title, SymbolRegular Icon, PageViewModel Page);

public sealed partial class MainViewModel : ObservableObject
{
    private readonly PortfolioService _service;
    private readonly SecretStore _secrets;
    private readonly DispatcherTimer _autoTimer = new();
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(30) };

    public MainViewModel(PortfolioService service, DisplayCurrency currency, SecretStore secrets,
        DashboardViewModel dashboard, PortfolioViewModel portfolio, MarketViewModel market, TransactionsViewModel transactions,
        SimulatorViewModel simulator, AlertsViewModel alerts, SettingsViewModel settings)
    {
        _service = service;
        _secrets = secrets;
        Currency = currency;
        Settings = settings;
        Pages =
        [
            new(Loc.T("Tableau de bord"), SymbolRegular.Board24, dashboard),
            new(Loc.T("Portefeuille"), SymbolRegular.Wallet24, portfolio),
            new(Loc.T("Marché"), SymbolRegular.ArrowTrending24, market),
            new(Loc.T("Opérations"), SymbolRegular.ArrowSwap24, transactions),
            new(Loc.T("Simulateur"), SymbolRegular.Calculator24, simulator),
            new(Loc.T("Alertes"), SymbolRegular.Alert24, alerts),
            new(Loc.T("Paramètres"), SymbolRegular.Settings24, settings),
        ];
        _selectedPage = Pages[0];

        service.Changed += (_, _) => OnDataChanged();
        service.TransactionsEdited += async (_, _) => await settings.RunAutoForEventAsync(Core.Backup.BackupFrequency.AfterChange);
        service.AlertsTriggered += (_, hits) => AlertsRaised?.Invoke(hits);
        currency.Changed += (_, _) => UpdateStatus();
        settings.AutoRefreshChanged += ConfigureAutoRefresh;
        settings.ApiKeySaved += async () => await RefreshAsync();
        settings.AutoBackupFailed += msg => ShowInfo(msg + Loc.T(" (Paramètres › Sauvegarde automatique)"), InfoBarSeverity.Error);
        _autoTimer.Tick += async (_, _) => await RefreshAsync();
        _clock.Tick += (_, _) => UpdateStatus();
        _clock.Start();
        // Changement de thème : les écrans recalculent leurs couleurs (gains/pertes, graphiques…).
        Themes.Changed += () =>
        {
            foreach (var p in Pages) p.Page.Rebuild();
            Settings.NotifyThemeChanged();
        };
    }

    /// <summary>Vrai si une sauvegarde doit être faite à la fermeture (mode choisi et données présentes).</summary>
    public bool NeedsBackupOnClose => _service.Transactions.Count > 0 && Settings.IsBackupOnClose;

    /// <summary>Alertes de prix / paliers atteints (affichées en notification Windows).</summary>
    public event Action<IReadOnlyList<AlertHit>>? AlertsRaised;

    public DisplayCurrency Currency { get; }
    public SettingsViewModel Settings { get; }
    public IReadOnlyList<NavItem> Pages { get; }

    [ObservableProperty] private NavItem _selectedPage;
    [ObservableProperty] private bool _isRefreshing;
    [ObservableProperty] private string _lastRefreshText = "";
    [ObservableProperty] private string _banner = "";
    [ObservableProperty] private InfoBarSeverity _bannerSeverity = InfoBarSeverity.Informational;
    [ObservableProperty] private bool _showBanner;
    [ObservableProperty] private string _totalValue = "";
    /// <summary>Écran de bienvenue (aucune donnée).</summary>
    [ObservableProperty] private bool _showWelcome;

    public bool IsEur
    {
        get => Currency.IsEur;
        set
        {
            if (Currency.IsEur == value) return;
            Currency.IsEur = value;
            OnPropertyChanged();
            _ = _service.SetSettingAsync(SettingsViewModel.KeyCurrency, value ? "EUR" : "USD");
        }
    }

    public async Task InitializeAsync()
    {
        _service.Initialize();
        _service.Market.ApiKey = _secrets.LoadApiKey();
        await Settings.LoadAsync();
        OnPropertyChanged(nameof(IsEur));
        await _service.LoadAsync();
        foreach (var p in Pages) p.Page.Rebuild();

        if (_service.Transactions.Count == 0 && _service.Assets.Count == 0)
            ShowWelcome = true;
        else
            await RefreshAsync();
        ConfigureAutoRefresh(Settings.AutoRefreshMinutes);

        // Sauvegarde automatique : au démarrage si elle est due, puis vérification toutes les 30 minutes.
        await RunAutoBackupAsync();
        _backupTimer.Tick += async (_, _) => await RunAutoBackupAsync();
        _backupTimer.Start();
    }

    private readonly DispatcherTimer _backupTimer = new() { Interval = TimeSpan.FromMinutes(30) };

    private async Task RunAutoBackupAsync()
    {
        // Jamais de sauvegarde automatique d'une base vide (ex. juste après une réinitialisation) :
        // elle pourrait remplacer une bonne sauvegarde.
        if (_service.Transactions.Count == 0) return;
        await Settings.RunAutoIfDueAsync();
    }

    private void ConfigureAutoRefresh(int minutes)
    {
        _autoTimer.Stop();
        if (minutes <= 0) return;
        _autoTimer.Interval = TimeSpan.FromMinutes(minutes);
        _autoTimer.Start();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsRefreshing) return;
        IsRefreshing = true;
        try
        {
            await _service.RefreshPricesAsync();
            ShowBanner = false;
            if (_service.PartialRefreshWarning is { } w)
                ShowInfo(w, InfoBarSeverity.Warning);
            else if (_service.Result.Warnings.Count > 0)
                ShowInfo(Loc.F("{0} incohérence(s) dans vos opérations (quantités vendues supérieures aux quantités détenues). Détail dans l'onglet Opérations.", _service.Result.Warnings.Count), InfoBarSeverity.Warning);
        }
        catch (Exception ex)
        {
            // Hors connexion : les cours de la dernière mise à jour restent affichés.
            ShowInfo(Loc.T("Mise à jour des cours impossible : ") + ex.Message, InfoBarSeverity.Error);
        }
        finally
        {
            IsRefreshing = false;
            UpdateStatus();
        }
    }

    private void OnDataChanged()
    {
        Currency.EurUsd = _service.EurUsd;
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        LastRefreshText = Fmt.LastUpdate(_service.LastRefreshUtc) + (_service.LastRefreshError is null ? "" : Loc.T(" · hors ligne"))
                          + (_service.LastRefreshUtc is null ? "" : Loc.F(" · Données {0}", _service.PriceSource));
        TotalValue = Currency.Money(_service.Result.TotalValueUsd);
    }

    private void ShowInfo(string text, InfoBarSeverity severity)
    {
        Banner = text;
        BannerSeverity = severity;
        ShowBanner = true;
    }

    partial void OnSelectedPageChanged(NavItem value)
    {
        if (value.Page is MarketViewModel m) _ = m.Board.EnsureLoadedAsync();
    }

    // ---------- Écran de bienvenue ----------

    [RelayCommand]
    private async Task WelcomeImportAsync()
    {
        var choice = await Dialogs.ChoiceAsync(Loc.T("Importer un fichier"),
            Loc.T("Quel fichier voulez-vous importer ?") + "\n\n" + Core.Import.CsvImport.SupportedHelp,
            Loc.T("Export CSV d'une plateforme"), Loc.T("Classeur Excel"));
        if (choice == 0) return;
        ShowWelcome = false;
        SelectedPage = Pages[^1];
        if (choice == 1) await Settings.ImportCsvAsync();
        else await Settings.ImportExcelCommand.ExecuteAsync(null);
        if (_service.Transactions.Count > 0) await RefreshAsync();
        else ShowWelcome = true;
    }

    [RelayCommand]
    private async Task WelcomeAddAsync()
    {
        ShowWelcome = false;
        SelectedPage = Pages[3];
        if (Pages[3].Page is TransactionsViewModel t) await t.AddCommand.ExecuteAsync("Buy");
        if (_service.Transactions.Count > 0) await RefreshAsync();
    }

    [RelayCommand]
    private async Task WelcomeRestoreAsync()
    {
        ShowWelcome = false;
        SelectedPage = Pages[^1];
        await Settings.RestoreBackupCommand.ExecuteAsync(null);
        if (_service.Transactions.Count == 0) ShowWelcome = true;
    }

    [RelayCommand]
    private void CloseWelcome() => ShowWelcome = false;

    [RelayCommand]
    private void Navigate(string index)
    {
        if (int.TryParse(index, out var i) && i >= 0 && i < Pages.Count) SelectedPage = Pages[i];
    }
}

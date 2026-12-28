using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.App.Views;
using CryptoFolio.Core.Backup;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Import;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace CryptoFolio.App.ViewModels;

public sealed record RefreshOption(int Minutes, string Label);

/// <summary>Vignette d'un thème (Paramètres › Apparence), dessinée aux couleurs du thème.</summary>
public sealed record ThemeChoice(string Name, System.Windows.Media.Brush Bg, System.Windows.Media.Brush Surface, System.Windows.Media.Brush Accent,
    System.Windows.Media.Brush Text, System.Windows.Media.Brush Border, System.Windows.Thickness BorderThickness, IRelayCommand Select);

public sealed partial class SettingsViewModel : PageViewModel
{
    public IReadOnlyList<ThemeChoice> ThemeChoices => Themes.All.Select(t =>
    {
        var on = t.Id == Themes.Current.Id;
        return new ThemeChoice(Loc.T(t.Name), ThemeManager.BrushOf(t.Bg), ThemeManager.BrushOf(t.Surface), ThemeManager.BrushOf(t.Accent), ThemeManager.BrushOf(t.Text),
            ThemeManager.BrushOf(on ? Themes.Current.Accent : t.Stroke), new System.Windows.Thickness(on ? 3 : 1),
            new RelayCommand(() =>
            {
                if (t.Id == Themes.Current.Id) return;
                App.SaveThemeId(t.Id);
                ThemeManager.Apply(t);
            }));
    }).ToList();

    public void NotifyThemeChanged() => OnPropertyChanged(nameof(ThemeChoices));

    public const string KeyAutoRefresh = "auto_refresh_minutes";
    public const string KeyCurrency = "display_currency";

    private readonly SecretStore _secrets;
    private readonly Func<AppDbContext> _dbFactory;
    private readonly PcAutoBackup _auto;
    private bool _loadingAuto;

    public SettingsViewModel(PortfolioService service, DisplayCurrency currency, SecretStore secrets, Func<AppDbContext> dbFactory, PcAutoBackup auto)
        : base(service, currency)
    {
        _secrets = secrets;
        _dbFactory = dbFactory;
        _auto = auto;
        _hasApiKey = !string.IsNullOrEmpty(secrets.LoadApiKey());
        auto.StateChanged += () => System.Windows.Application.Current?.Dispatcher.Invoke(LoadAuto);
        LoadAuto();
    }

    // ---------- Sauvegarde automatique ----------

    public sealed record FrequencyOption(BackupFrequency Value, string Label);

    public IReadOnlyList<FrequencyOption> FrequencyOptions { get; } =
    [
        new(BackupFrequency.Off, Loc.T("Manuelle (bouton « Sauvegarder maintenant »)")),
        new(BackupFrequency.OnClose, Loc.T("À la fermeture de l'application")),
        new(BackupFrequency.AfterChange, Loc.T("Après chaque nouvelle opération")),
        new(BackupFrequency.Daily, Loc.T("Tous les jours")), new(BackupFrequency.Weekly, Loc.T("Toutes les semaines")), new(BackupFrequency.Monthly, Loc.T("Tous les mois")),
    ];


    public string? GoogleDrivePath { get; } = PcAutoBackup.FindGoogleDrive();
    public bool HasGoogleDrive => GoogleDrivePath is not null;

    [ObservableProperty] private FrequencyOption? _autoFrequency;
    /// <summary>Nombre de sauvegardes conservées, saisi librement (30 par défaut).</summary>
    [ObservableProperty] private string _autoKeep = AutoBackupConfig.DefaultKeepCount.ToString();
    [ObservableProperty] private string _autoKeepError = "";
    [ObservableProperty] private bool _autoDateInName = true;
    [ObservableProperty] private string _autoDestination = "";
    [ObservableProperty] private string _autoStatus = "";
    [ObservableProperty] private bool _autoStatusIsError;
    [ObservableProperty] private string _backupPasswordStatus = "";

    private void LoadAuto()
    {
        _loadingAuto = true;
        var c = _auto.Config;
        AutoFrequency = FrequencyOptions.First(o => o.Value == c.Frequency);
        AutoKeep = c.KeepCount.ToString();
        AutoKeepError = "";
        AutoDateInName = c.DateInFileName;
        AutoDestination = c.Destination ?? "";
        var hasPwd = !string.IsNullOrEmpty(_secrets.LoadBackupPassword());
        BackupPasswordStatus = hasPwd
            ? Loc.T("✓ Mot de passe défini : la clé API est incluse, chiffrée, dans chaque sauvegarde automatique.")
            : Loc.T("Aucun mot de passe : les sauvegardes automatiques ne contiendront pas la clé API.");

        AutoStatusIsError = c.LastError is not null;
        AutoStatus = c.LastError is { } err
            ? Loc.F("⚠ Dernière tentative échouée ({0}) : {1}", Fmt.Ago(c.LastAttemptUtc), err)
            : c.LastBackupUtc is { } last
                ? Loc.F("Dernière sauvegarde : {0}", last.ToLocalTime().ToString(Loc.T("dddd d MMMM à HH:mm"), Fmt.Culture)) +
                  (AutoBackupSchedule.NextDueUtc(c) is { } next && c.Frequency != BackupFrequency.Off
                      ? Loc.F(" · prochaine à partir du {0}", next.ToLocalTime().ToString(Loc.T("d MMMM à HH:mm"), Fmt.Culture)) : "")
                  + EventHint(c.Frequency)
                : c.IsConfigured ? (c.IsEventDriven ? Loc.T("Aucune sauvegarde pour l'instant.") + EventHint(c.Frequency) : Loc.T("Aucune sauvegarde pour l'instant : la première sera faite dans un instant."))
                : c.HasDestination ? Loc.T("Sauvegarde manuelle : utilisez le bouton « Sauvegarder maintenant ».") : Loc.T("Sauvegarde automatique non configurée.");
        _loadingAuto = false;
    }

    private static string EventHint(BackupFrequency f) => f switch
    {
        BackupFrequency.OnClose => Loc.T(" · prochaine à la fermeture de l'application"),
        BackupFrequency.AfterChange => Loc.T(" · prochaine après votre prochaine opération"),
        _ => "",
    };

    // ---------- Aide et À propos ----------

    public string AboutVersion => AboutInfo.VersionLine;
    public string AboutDate => AboutInfo.DateLine;
    public string AboutDescription => AboutInfo.Description;
    public string AboutContactLine => AboutInfo.ContactLine + " ";
    public string AboutEmail => AboutInfo.ContactEmail;
    public string AboutCredits => AboutInfo.Credits;
    public string AboutDisclaimer => AboutInfo.Disclaimer;

    [RelayCommand]
    private void OpenHelp() => new Views.HelpWindow { Owner = System.Windows.Application.Current.MainWindow }.Show();

    [RelayCommand]
    private void MailContact()
    {
        try { Process.Start(new ProcessStartInfo("mailto:" + AboutInfo.ContactEmail + "?subject=CryptoDashboard%20" + AboutInfo.Version) { UseShellExecute = true }); }
        catch { System.Windows.Clipboard.SetText(AboutInfo.ContactEmail); }
    }
    // ---------- Langue ----------

    public IReadOnlyList<string> LanguageChoices { get; } = Core.Localization.Loc.Choices.Select(c => c.Label).ToList();

    private int _languageIndex = Math.Max(0, Array.FindIndex(Core.Localization.Loc.Choices, c => c.Code == (App.LoadLanguage() ?? Core.Localization.Loc.Auto)));
    public int LanguageIndex
    {
        get => _languageIndex;
        set
        {
            if (value < 0 || value == _languageIndex) return;
            _languageIndex = value;
            OnPropertyChanged();
            App.SaveLanguage(Core.Localization.Loc.Choices[value].Code);
            LanguageNote = Loc.T("La nouvelle langue s’appliquera au prochain lancement de l’application.");
        }
    }

    [ObservableProperty] private string _languageNote = "";

    public bool IsBackupOnClose => _auto.Config.Frequency == BackupFrequency.OnClose && _auto.Config.HasDestination;

    /// <summary>Sauvegarde liée à un événement (fermeture, nouvelle opération) si c'est le mode choisi.</summary>
    public async Task RunAutoForEventAsync(BackupFrequency trigger)
    {
        var r = await _auto.RunForEventAsync(trigger);
        if (r is { Success: false }) AutoBackupFailed?.Invoke(r.Message);
    }

    partial void OnAutoFrequencyChanged(FrequencyOption? value)
    {
        if (_loadingAuto || value is null) return;
        _auto.Config.Frequency = value.Value;
        if (value.Value != BackupFrequency.Off && string.IsNullOrWhiteSpace(_auto.Config.Destination))
        {
            // Destination par défaut : Google Drive s'il est installé, sinon Documents.
            _auto.Config.Destination = GoogleDrivePath is { } g ? Path.Combine(g, "CryptoFolio", "Sauvegardes") : PcAutoBackup.DefaultLocalFolder;
            _auto.Config.DestinationKind = BackupDestinationKind.Folder;
        }
        _auto.Save();
        _ = RunAutoIfDueAsync();
    }

    partial void OnAutoDateInNameChanged(bool value)
    {
        if (_loadingAuto) return;
        _auto.Config.DateInFileName = value;
        _auto.Save();
    }

    partial void OnAutoKeepChanged(string value)
    {
        if (_loadingAuto) return;
        if (AutoBackupRunner.ParseKeepCount(value) is not { } n) { AutoKeepError = Loc.T("Indiquez un nombre entier d’au moins 1."); return; }
        AutoKeepError = "";
        _auto.Config.KeepCount = n;
        _auto.Save();
    }

    private void SetDestination(string folder)
    {
        _auto.Config.Destination = folder;
        _auto.Config.DestinationKind = BackupDestinationKind.Folder;
        _auto.Config.LastError = null;
        _auto.Save();
    }

    [RelayCommand]
    private void ChooseBackupFolder()
    {
        var dlg = new OpenFolderDialog
        {
            Title = Loc.T("Dossier des sauvegardes automatiques"),
            InitialDirectory = Directory.Exists(AutoDestination) ? AutoDestination : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog() == true) SetDestination(dlg.FolderName);
    }

    [RelayCommand]
    private void UseGoogleDrive()
    {
        if (GoogleDrivePath is { } g) SetDestination(Path.Combine(g, "CryptoFolio", "Sauvegardes"));
    }

    [RelayCommand]
    private void OpenBackupFolder()
    {
        if (Directory.Exists(AutoDestination)) Process.Start(new ProcessStartInfo(AutoDestination) { UseShellExecute = true });
    }

    [RelayCommand]
    private void SetBackupPassword()
    {
        var dlg = new PasswordDialog(Loc.T("Mot de passe des sauvegardes"),
            Loc.T("Il chiffre la clé API CoinMarketCap dans les sauvegardes automatiques. Il est conservé chiffré sur ce PC (vous n'aurez pas à le ressaisir), " +
            "mais il vous sera demandé pour restaurer une sauvegarde sur un autre appareil : notez-le."),
            confirm: true, skipText: Loc.T("Supprimer le mot de passe"));
        if (dlg.ShowDialog() != true || dlg.Choice == PasswordDialogResult.Cancel) return;
        _secrets.SaveBackupPassword(dlg.Choice == PasswordDialogResult.Ok ? dlg.Password : null);
        LoadAuto();
    }

    [RelayCommand]
    private async Task BackupNowAsync()
    {
        IsBusy = true;
        try
        {
            var r = await _auto.RunNowAsync();
            if (r is not null && !r.Success) await Dialogs.ErrorAsync(r.Message);
        }
        finally { IsBusy = false; }
    }

    public async Task RunAutoIfDueAsync()
    {
        var r = await _auto.RunIfDueAsync();
        if (r is { Success: false }) AutoBackupFailed?.Invoke(r.Message);
    }

    /// <summary>Signale un échec de sauvegarde automatique (affiché dans le bandeau).</summary>
    public event Action<string>? AutoBackupFailed;

    /// <summary>Déclenché quand l'intervalle de mise à jour automatique change.</summary>
    public event Action<int>? AutoRefreshChanged;

    /// <summary>Déclenché après l'enregistrement d'une clé valide (pour lancer une mise à jour des cours).</summary>
    public event Action? ApiKeySaved;

    public IReadOnlyList<RefreshOption> RefreshOptions { get; } =
    [
        new(0, Loc.T("Désactivée")), new(5, Loc.T("Toutes les 5 minutes")), new(15, Loc.T("Toutes les 15 minutes")),
        new(30, Loc.T("Toutes les 30 minutes")), new(60, Loc.T("Toutes les heures")),
    ];

    public IReadOnlyList<string> WalletTypeOptions => WalletTypes.All;
    [ObservableProperty] private IReadOnlyList<string> _walletNameSuggestions = WalletTypes.SuggestedNames;

    partial void OnWalletNameChanged(string value)
    {
        // Un modèle de la liste (Ledger, Trezor…) est un wallet matériel : type « Cold Wallet » proposé d'office.
        if (SelectedWallet is null && WalletTypes.SuggestedNames.Contains(value)) WalletType = WalletTypes.ColdWallet;
    }
    public string DataFolder => AppDbContext.DefaultDataFolder;

    [ObservableProperty] private bool _hasApiKey;
    [ObservableProperty] private string _apiStatus = "";
    [ObservableProperty] private RefreshOption? _autoRefresh;
    [ObservableProperty] private IReadOnlyList<Wallet> _walletList = [];
    [ObservableProperty] private Wallet? _selectedWallet;
    [ObservableProperty] private string _walletName = "";
    [ObservableProperty] private string? _walletType;
    [ObservableProperty] private string _walletMessage = "";
    [ObservableProperty] private string _importStatus = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _stats = "";

    public async Task LoadAsync()
    {
        var minutes = int.TryParse(await Service.GetSettingAsync(KeyAutoRefresh), out var m) ? m : 15;
        // Affectation du champ (et non de la propriété) : on ne veut pas réenregistrer la valeur qu'on vient de lire.
#pragma warning disable MVVMTK0034
        _autoRefresh = RefreshOptions.FirstOrDefault(o => o.Minutes == minutes) ?? RefreshOptions[2];
#pragma warning restore MVVMTK0034
        OnPropertyChanged(nameof(AutoRefresh));
        Currency.IsEur = await Service.GetSettingAsync(KeyCurrency) == "EUR";
    }

    public int AutoRefreshMinutes => AutoRefresh?.Minutes ?? 0;

    partial void OnAutoRefreshChanged(RefreshOption? value)
    {
        if (value is null) return;
        _ = Service.SetSettingAsync(KeyAutoRefresh, value.Minutes.ToString());
        AutoRefreshChanged?.Invoke(value.Minutes);
    }

    partial void OnSelectedWalletChanged(Wallet? value)
    {
        WalletName = value?.Name ?? "";
        WalletType = value?.Type;
        WalletMessage = "";
    }

    public override void Rebuild()
    {
        var keep = SelectedWallet?.Id;
        WalletList = Service.Wallets;
        WalletNameSuggestions = WalletTypes.AvailableSuggestions(Service.Wallets);
        SelectedWallet = WalletList.FirstOrDefault(w => w.Id == keep);
        Stats = Loc.F("{0} opérations · {1} cryptos · {2} wallets · {3} points d'historique", Service.Transactions.Count, Service.Assets.Count, Service.Wallets.Count, Service.Snapshots.Count);
        EurBase = Fmt.Number(Service.EurInvestedBase, 2);
        EurSummary = Loc.F("Total investi : {0} € = montant de départ {1} € + achats saisis dans l'application {2} €.",
                         Fmt.Number(Service.TotalInvestedEur, 2), Fmt.Number(Service.EurInvestedBase, 2), Fmt.Number(Service.InvestedEurFromTransactions, 2)) +
                     (Service.BuysWithoutEurRate > 0 ? Loc.F(" {0} achat(s) sans taux EUR ne sont pas comptés.", Service.BuysWithoutEurRate) : "");
    }

    // ---------- Clé API ----------

    public async Task SaveApiKeyAsync(string key)
    {
        key = key.Trim();
        if (key.Length == 0) { ApiStatus = Loc.T("Collez votre clé avant d'enregistrer."); return; }
        IsBusy = true;
        ApiStatus = Loc.T("Vérification de la clé auprès de CoinMarketCap…");
        var previous = Service.Market.ApiKey;
        try
        {
            Service.Market.ApiKey = key;
            var q = await Service.Market.GetQuotesAsync([CoinMarketCapClient.BtcId]);
            _secrets.SaveApiKey(key);
            HasApiKey = true;
            ApiKeySaved?.Invoke();
            ApiStatus = Loc.F("Clé valide et enregistrée (chiffrée). BTC = {0} $.", Fmt.Number(q.FirstOrDefault()?.PriceUsd ?? 0, 0));
        }
        catch (CoinMarketCapException ex)
        {
            Service.Market.ApiKey = previous;
            ApiStatus = Loc.T("Clé non enregistrée : ") + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RemoveApiKeyAsync()
    {
        if (!await Dialogs.ConfirmAsync(Loc.T("Supprimer la clé API"), Loc.T("Les cours ne seront plus mis à jour tant qu'une nouvelle clé n'est pas enregistrée."), Loc.T("Supprimer"), danger: true))
            return;
        _secrets.SaveApiKey(null);
        Service.Market.ApiKey = null;
        HasApiKey = false;
        ApiStatus = Loc.T("Clé supprimée.");
    }

    [RelayCommand]
    private static void OpenCmcSite() =>
        Process.Start(new ProcessStartInfo("https://pro.coinmarketcap.com/account") { UseShellExecute = true });

    // ---------- Wallets ----------

    [RelayCommand]
    private void NewWallet()
    {
        SelectedWallet = null;
        WalletName = "";
        WalletType = WalletTypes.All[0];
    }

    [RelayCommand]
    private async Task SaveWalletAsync()
    {
        try
        {
            var w = await Service.SaveWalletAsync(new Wallet { Id = SelectedWallet?.Id ?? 0, Name = WalletName, Type = WalletType });
            SelectedWallet = WalletList.FirstOrDefault(x => x.Id == w.Id);
            WalletMessage = Loc.T("Enregistré.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            WalletMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task DeleteWalletAsync()
    {
        if (SelectedWallet is null) return;
        try
        {
            await Service.DeleteWalletAsync(SelectedWallet.Id);
            NewWallet();
            WalletMessage = Loc.T("Supprimé.");
        }
        catch (InvalidOperationException ex)
        {
            WalletMessage = ex.Message;
        }
    }

    // ---------- Import / sauvegarde ----------

    [RelayCommand]
    private async Task ImportExcelAsync()
    {
        var dlg = new OpenFileDialog
        {
            Title = Loc.T("Choisir le classeur Excel à importer"),
            Filter = Loc.T("Classeurs Excel (*.xlsm;*.xlsx)") + "|*.xlsm;*.xlsx",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        };
        if (dlg.ShowDialog() != true) return;

        IsBusy = true;
        ImportStatus = Loc.T("Lecture du classeur…");
        try
        {
            var preview = await Task.Run(() => ExcelImporter.Read(dlg.FileName));
            var already = await ExcelImporter.AlreadyImportedAsync(_dbFactory);
            var lines = string.Join("\n", preview.Positions.Select(p =>
                $"• {(p.IsSale ? Loc.T("Vente") : Loc.T("Achat"))} {Fmt.Qty(p.Units)} {p.Symbol} — {Fmt.Number(p.InvestUsd, 2)} $ — {p.Wallet}"));
            var msg = Loc.F("{0} ligne(s) trouvée(s) dans TRANSACTIONS :", preview.Positions.Count) + $"\n{lines}\n\n" +
                      Loc.F("{0} tokens reliés à CoinMarketCap, {1} wallets/exchanges.", preview.Coins.Count(c => c.CmcId != null), preview.WalletNames.Count) + "\n" +
                      (preview.TotalInvestedEur is { } eur ? Loc.F("Total investi en euros (WALLET!B3) : {0} €, utilisé comme montant de départ.", Fmt.Number(eur, 2)) + "\n" : "") + "\n" +
                      Loc.T("Chaque ligne devient une opération d'achat (montant total investi). " +
                      "Vous pourrez ensuite la remplacer par le détail de vos achats si vous le souhaitez.");
            if (preview.Warnings.Count > 0) msg += "\n\n" + Loc.T("Remarques :") + "\n" + string.Join("\n", preview.Warnings.Select(w => "• " + w));
            if (already) msg += "\n\n" + Loc.T("⚠ Un import Excel a déjà été fait : importer à nouveau créera des doublons.");

            if (!await Dialogs.ConfirmAsync(Loc.T("Importer depuis Excel"), msg, Loc.T("Importer")))
            {
                ImportStatus = Loc.T("Import annulé.");
                return;
            }
            var result = await ExcelImporter.ApplyAsync(preview, _dbFactory);
            await Service.LoadAsync();
            ImportStatus = Loc.F("Import terminé : {0} opérations, {1} cryptos et {2} wallets créés.", result.TransactionsCreated, result.AssetsCreated, result.WalletsCreated);
        }
        catch (Exception ex)
        {
            ImportStatus = Loc.T("Échec de l'import : ") + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Import d'un export CSV de plateforme (Binance, Coinbase, Kraken, Bitpanda…).</summary>
    [RelayCommand]
    public async Task ImportCsvAsync()
    {
        var dlg = new OpenFileDialog
        {
            Title = Loc.T("Choisir l'export CSV de votre plateforme"),
            Filter = Loc.T("Fichiers CSV (*.csv)") + "|*.csv|" + Loc.T("Tous les fichiers (*.*)") + "|*.*",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Downloads",
        };
        if (dlg.ShowDialog() != true) return;
        IsBusy = true;
        ImportStatus = Loc.T("Lecture du fichier et récupération des cours historiques…");
        try
        {
            var text = await File.ReadAllTextAsync(dlg.FileName);
            var preview = await Service.PreviewCsvAsync(text);
            if (preview.Operations.Count == 0)
            {
                ImportStatus = Loc.T("Aucune opération à importer dans ce fichier.");
                await Dialogs.InfoAsync(Loc.T("Import CSV"), ImportSummary.Describe(preview));
                return;
            }
            var wallet = preview.PlatformName;
            if (!await Dialogs.ConfirmAsync(Loc.F("Importer {0}", preview.PlatformName),
                    ImportSummary.Describe(preview) + "\n\n" + Loc.F("Les opérations seront rangées dans le wallet « {0} » (créé si besoin).", wallet) + "\n\n" + ImportSummary.Privacy,
                    Loc.T("Importer")))
            {
                ImportStatus = Loc.T("Import annulé.");
                return;
            }
            var (added, dup) = await Service.ApplyCsvImportAsync(preview, wallet);
            ImportStatus = Loc.F("Import terminé : {0} opération(s) ajoutée(s)", added) + (dup > 0 ? Loc.F(", {0} déjà présente(s) ignorée(s).", dup) : ".");
            CsvImported?.Invoke();
        }
        catch (FormatException ex)
        {
            ImportStatus = Loc.T("Fichier non reconnu.");
            await Dialogs.InfoAsync(Loc.T("Format non reconnu"), ex.Message);
        }
        catch (Exception ex)
        {
            ImportStatus = Loc.T("Échec de l'import : ") + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Un import CSV a ajouté des opérations (pour mettre à jour les cours).</summary>
    public event Action? CsvImported;

    public string CsvHelp => Core.Import.CsvImport.SupportedHelp;

    private static string BackupFilter => Loc.T("Sauvegarde CryptoDashboard (*.cfbackup)") + "|*.cfbackup";

    /// <summary>Exporte toutes les données et paramètres (et la clé API, protégée par mot de passe).</summary>
    [RelayCommand]
    private async Task ExportBackupAsync() => await ExportBackupCoreAsync();

    private async Task<bool> ExportBackupCoreAsync()
    {
        var apiKey = _secrets.LoadApiKey();
        string? password = null;
        if (!string.IsNullOrEmpty(apiKey))
        {
            var pwd = new PasswordDialog(Loc.T("Protéger la clé API"),
                Loc.T("La sauvegarde contiendra votre clé API CoinMarketCap, chiffrée avec ce mot de passe. " +
                "Il vous sera demandé pour la restaurer sur un autre PC. Il n'est enregistré nulle part : ne l'oubliez pas."),
                confirm: true, skipText: Loc.T("Exporter sans la clé"));
            if (pwd.ShowDialog() != true || pwd.Choice == PasswordDialogResult.Cancel) return false;
            if (pwd.Choice == PasswordDialogResult.Skip) apiKey = null;
            else password = pwd.Password;
        }

        var dlg = new SaveFileDialog
        {
            Title = Loc.T("Exporter une sauvegarde complète"),
            FileName = AutoBackupRunner.ManualFileName(_auto.Config.DateInFileName, DateTime.Now),
            Filter = BackupFilter,
        };
        if (dlg.ShowDialog() != true) return false;

        IsBusy = true;
        try
        {
            var m = await BackupService.ExportAsync(AppDbContext.DefaultDbPath, dlg.FileName, apiKey, password);
            await Dialogs.InfoAsync(Loc.T("Sauvegarde exportée"),
                (m.ApiKey is null
                    ? Loc.F("{0} opérations, {1} cryptos, {2} wallets, l'historique et les paramètres (sans clé API) ont été enregistrés dans :\n{3}", m.Transactions, m.Assets, m.Wallets, dlg.FileName)
                    : Loc.F("{0} opérations, {1} cryptos, {2} wallets, l'historique et les paramètres et la clé API chiffrée ont été enregistrés dans :\n{3}", m.Transactions, m.Assets, m.Wallets, dlg.FileName)));
            return true;
        }
        catch (Exception ex)
        {
            await Dialogs.ErrorAsync(Loc.T("L'export a échoué : ") + ex.Message);
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Remplace toutes les données par celles d'une sauvegarde, puis redémarre l'application.</summary>
    [RelayCommand]
    private async Task RestoreBackupAsync()
    {
        var dlg = new OpenFileDialog { Title = Loc.T("Restaurer une sauvegarde CryptoDashboard"), Filter = BackupFilter };
        if (dlg.ShowDialog() != true) return;

        BackupManifest manifest;
        try { manifest = BackupService.ReadManifest(dlg.FileName); }
        catch (BackupException ex) { await Dialogs.ErrorAsync(ex.Message); return; }

        var when = manifest.CreatedUtc.ToLocalTime().ToString(Loc.T("dddd d MMMM yyyy à HH:mm"), Fmt.Culture);
        if (!await Dialogs.ConfirmAsync(Loc.T("Restaurer cette sauvegarde ?"),
                Loc.F("Sauvegarde du {0}", when) + (manifest.MachineName is { } pc ? $" (PC {pc})" : "") + " :\n" +
                Loc.F("{0} opérations, {1} cryptos, {2} wallets", manifest.Transactions, manifest.Assets, manifest.Wallets) +
                (manifest.ApiKey is null ? Loc.T(", sans clé API.") : Loc.T(", avec la clé API.")) +
                "\n\n" + Loc.T("Toutes les données actuelles de l'application seront remplacées. Une copie de la base actuelle est " +
                "conservée dans le dossier des données (cryptofolio.db.avant-restauration).\n\nL'application redémarrera ensuite."),
                Loc.T("Restaurer"), danger: true))
            return;

        string? apiKey = null;
        if (manifest.ApiKey is not null)
        {
            var pwd = new PasswordDialog(Loc.T("Clé API de la sauvegarde"),
                Loc.T("Saisissez le mot de passe choisi lors de l'export pour récupérer la clé API CoinMarketCap."),
                confirm: false, skipText: Loc.T("Ignorer la clé"),
                validate: p =>
                {
                    try { apiKey = BackupService.DecryptApiKey(manifest, p); return null; }
                    catch (BackupException ex) { return ex.Message; }
                });
            if (pwd.ShowDialog() != true || pwd.Choice == PasswordDialogResult.Cancel) return;
            if (pwd.Choice == PasswordDialogResult.Skip) apiKey = null;
        }

        try
        {
            IsBusy = true;
            BackupService.RestoreDatabase(dlg.FileName, AppDbContext.DefaultDbPath);
            if (apiKey is not null) _secrets.SaveApiKey(apiKey);
        }
        catch (Exception ex)
        {
            IsBusy = false;
            await Dialogs.ErrorAsync(Loc.T("La restauration a échoué : ") + ex.Message + "\n\n" + Loc.T("Vos données actuelles n'ont pas été modifiées."));
            return;
        }
        App.Restart();
    }

    /// <summary>Efface toutes les données, les paramètres et la clé API, puis redémarre l'application.</summary>
    [RelayCommand]
    private async Task ResetAsync()
    {
        var choice = await Dialogs.ChoiceAsync(Loc.T("Réinitialiser l'application"),
            Loc.T("Toutes les opérations, cryptos, wallets, l'historique, les paramètres et la clé API seront définitivement effacés. " +
            "L'application redémarrera comme au premier lancement.\n\nVoulez-vous d'abord exporter une sauvegarde ?"),
            Loc.T("Sauvegarder puis réinitialiser"), Loc.T("Tout effacer sans sauvegarde"), danger: true);
        if (choice == 0) return;
        if (choice == 1 && !await ExportBackupCoreAsync()) return;
        if (choice == 2 && !await Dialogs.ConfirmAsync(Loc.T("Dernière confirmation"),
                Loc.T("Sans sauvegarde, vos données ne pourront pas être récupérées. Tout effacer ?"), Loc.T("Tout effacer"), danger: true))
            return;

        try
        {
            IsBusy = true;
            BackupService.DeleteDatabaseFiles(AppDbContext.DefaultDbPath);
            _secrets.SaveApiKey(null);
            _secrets.SaveBackupPassword(null);
            AutoBackupConfigStore.Delete();
        }
        catch (Exception ex)
        {
            IsBusy = false;
            await Dialogs.ErrorAsync(Loc.T("La réinitialisation a échoué : ") + ex.Message +
                                     "\n\n" + Loc.T("Fermez l'application, puis supprimez le dossier des données à la main : ") + DataFolder);
            return;
        }
        App.Restart();
    }

    // ---------- Total investi (€) ----------

    [ObservableProperty] private string _eurBase = "";
    [ObservableProperty] private string _eurSummary = "";
    [ObservableProperty] private string _eurMessage = "";

    [RelayCommand]
    private async Task SaveEurBaseAsync()
    {
        if (!Fmt.TryParseDecimal(EurBase, out var v) || v < 0) { EurMessage = Loc.T("Montant invalide."); return; }
        await Service.SetEurInvestedBaseAsync(v);
        EurMessage = Loc.T("Enregistré.");
    }

    [RelayCommand]
    private void OpenDataFolder() =>
        Process.Start(new ProcessStartInfo(DataFolder) { UseShellExecute = true });
}

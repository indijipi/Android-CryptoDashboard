using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Backup;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.Views;

namespace CryptoFolio.Mobile.ViewModels;

/// <summary>Vignette d'un thème dans Paramètres › Apparence (aux couleurs du thème lui-même).</summary>
public sealed record ThemeOption(string Name, Color Bg, Color Surface, Color Accent, Color Text, Color Border, double BorderThickness, Command Select);

public sealed partial class SettingsVm(AppState state) : PageVm(state)
{
    public IReadOnlyList<ThemeOption> ThemeOptions => Themes.All.Select(t =>
    {
        var on = t.Id == Themes.Current.Id;
        return new ThemeOption(Loc.T(t.Name), ThemeColors.Color(t.Bg), ThemeColors.Color(t.Surface), ThemeColors.Color(t.Accent), ThemeColors.Color(t.Text),
            on ? ThemeColors.Color(Themes.Current.Accent) : ThemeColors.Color(t.Stroke), on ? 3 : 1,
            new Command(() => SelectTheme(t)));
    }).ToList();

    private static void SelectTheme(ThemePalette t)
    {
        if (t.Id == Themes.Current.Id) return;
        Preferences.Default.Set(Themes.SettingKey, t.Id);
        ThemeColors.Apply(t);
    }

    public IReadOnlyList<string> RefreshOptions { get; } = [Loc.T("Désactivée"), "5 min", "15 min", "30 min", Loc.T("1 heure")];
    private static readonly int[] RefreshMinutes = [0, 5, 15, 30, 60];
    public IReadOnlyList<string> WalletTypeOptions => WalletTypes.All;

    // ---------- Langue ----------

    /// <summary>Langues proposées (libellés de <see cref="Loc.Choices"/>).</summary>
    public IReadOnlyList<string> LanguageOptions { get; } = Loc.Choices.Select(c => c.Label).ToList();

    [ObservableProperty] private int _languageIndex =
        Math.Max(0, Array.FindIndex(Loc.Choices, c => c.Code == Preferences.Default.Get(App.LanguageKey, Loc.Auto)));

    partial void OnLanguageIndexChanged(int value)
    {
        if (value < 0 || value >= Loc.Choices.Length) return;
        var code = Loc.Choices[value].Code;
        if (code == Preferences.Default.Get(App.LanguageKey, Loc.Auto)) return;
        Preferences.Default.Set(App.LanguageKey, code);
        _ = Ui.Alert(Loc.T("Langue"), Loc.T("La nouvelle langue s\u2019appliquera au prochain lancement de l\u2019application."));
    }

    [ObservableProperty] private string _apiKey = "";
    [ObservableProperty] private string _apiStatus = "";
    [ObservableProperty] private int _refreshIndex = 2;
    [ObservableProperty] private string _eurBase = "";
    [ObservableProperty] private string _eurSummary = "";
    [ObservableProperty] private IReadOnlyList<Wallet> _walletList = [];
    [ObservableProperty] private string _newWalletName = "";
    [ObservableProperty] private string? _newWalletType = WalletTypes.All[0];
    [ObservableProperty] private string _stats = "";
    [ObservableProperty] private bool _isBusy;

    // ---------- Sauvegarde automatique ----------

    // Ordre = valeurs de BackupFrequency (Off, Daily, Weekly, Monthly, OnClose, AfterChange).
    public IReadOnlyList<string> BackupFrequencyOptions { get; } = new[] { "Manuelle", "Tous les jours", "Toutes les semaines", "Tous les mois", "À la fermeture de l'app", "Après chaque opération" }.Select(Loc.T).ToList();

    [ObservableProperty] private int _backupFrequencyIndex;
    /// <summary>Nombre de sauvegardes conservées, saisi librement (30 par défaut).</summary>
    [ObservableProperty] private string _keepText = AutoBackupConfig.DefaultKeepCount.ToString();
    [ObservableProperty] private string _keepError = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanKeepSeveral))]
    private bool _dateInName = true;

    /// <summary>Destination « fichier Google Drive unique » : il reçoit la dernière sauvegarde ; les copies datées vont dans Documents/CryptoDashboard/Sauvegardes.</summary>
    [ObservableProperty] private bool _isSingleFileDestination;
    public bool IsNotSingleFile => true; // l'horodatage s'applique dans tous les modes (copies locales datées avec Google Drive)
    /// <summary>Le nombre de sauvegardes conservées s'applique aux fichiers datés (dossier, ou copies locales avec Google Drive).</summary>
    public bool CanKeepSeveral => DateInName;
    [ObservableProperty] private string _backupDestination = "";
    [ObservableProperty] private bool _isFolderDestination;
    [ObservableProperty] private string _backupStatus = "";
    [ObservableProperty] private Color _backupStatusColor = Ui.Dim;
    [ObservableProperty] private string _backupPasswordStatus = "";
    private bool _loadingBackup;

    public async Task LoadBackupAsync()
    {
        _loadingBackup = true;
        var c = State.AutoBackup.Config;
        BackupFrequencyIndex = (int)c.Frequency;
        KeepText = c.KeepCount.ToString();
        KeepError = "";
        DateInName = c.DateInFileName;
        IsFolderDestination = c.DestinationKind == BackupDestinationKind.Folder;
        IsSingleFileDestination = c.DestinationKind == BackupDestinationKind.SingleFile;
        OnPropertyChanged(nameof(IsNotSingleFile));
        OnPropertyChanged(nameof(CanKeepSeveral));
        BackupDestination = c.DestinationLabel ?? Loc.T("Aucune destination choisie");
        BackupPasswordStatus = string.IsNullOrEmpty(await State.Secrets.LoadBackupPasswordAsync())
            ? Loc.T("Aucun mot de passe : la clé API n'est pas incluse dans les sauvegardes automatiques.")
            : Loc.T("✓ La clé API est incluse, chiffrée avec votre mot de passe de sauvegarde.");
        BackupStatusColor = c.LastError is null ? Ui.Dim : Ui.Negative;
        BackupStatus = c.LastError is { } err
            ? Loc.F("⚠ Échec {0} : {1}", Fmt.Ago(c.LastAttemptUtc), err)
            : c.LastBackupUtc is { } last
                ? Loc.F("Dernière sauvegarde : {0}", last.ToLocalTime().ToString(Loc.T("d MMMM à HH:mm"), Fmt.Culture))
                : c.IsConfigured ? Loc.T(c.IsEventDriven ? "Aucune sauvegarde pour l'instant." : "La première sauvegarde sera faite dans un instant.")
                : Loc.T(c.HasDestination ? "Sauvegarde manuelle : bouton « Sauvegarder maintenant »." : "Sauvegarde automatique non configurée.");
        _loadingBackup = false;
    }

    partial void OnBackupFrequencyIndexChanged(int value)
    {
        if (_loadingBackup || value < 0) return;
        State.AutoBackup.Config.Frequency = (BackupFrequency)value;
        State.AutoBackup.Save();
        _ = State.RunAutoBackupAsync();
    }

    partial void OnKeepTextChanged(string value)
    {
        if (_loadingBackup) return;
        if (AutoBackupRunner.ParseKeepCount(value) is not { } n) { KeepError = Loc.T("Indiquez un nombre entier d’au moins 1."); return; }
        KeepError = "";
        State.AutoBackup.Config.KeepCount = n;
        State.AutoBackup.Save();
    }

    partial void OnDateInNameChanged(bool value)
    {
        if (_loadingBackup) return;
        State.AutoBackup.Config.DateInFileName = value;
        State.AutoBackup.Save();
    }

    [RelayCommand]
    private async Task ChooseBackupFolderAsync()
    {
        if (await State.AutoBackup.ChooseFolderAsync()) await State.RunAutoBackupAsync();
    }

    [RelayCommand]
    private async Task SetBackupPasswordAsync()
    {
        var r = await PasswordPage.AskAsync(Loc.T("Mot de passe des sauvegardes"),
            Loc.T("Il chiffre la clé API dans les sauvegardes automatiques. Il est conservé dans le coffre sécurisé du téléphone, " +
            "mais il sera demandé pour restaurer sur un autre appareil : notez-le."), confirm: true, skipText: Loc.T("Supprimer"));
        if (r.Choice == PasswordChoice.Cancel) return;
        await State.Secrets.SaveBackupPasswordAsync(r.Choice == PasswordChoice.Ok ? r.Password : null);
        await LoadBackupAsync();
    }

    [RelayCommand]
    private async Task BackupNowAsync()
    {
        IsBusy = true;
        try
        {
            var r = await State.AutoBackup.RunNowAsync();
            if (r is not null) await Ui.Alert(Loc.T(r.Success ? "Sauvegarde" : "Sauvegarde impossible"), r.Message);
        }
        finally { IsBusy = false; }
    }

    partial void OnRefreshIndexChanged(int value)
    {
        if (value >= 0 && value < RefreshMinutes.Length && RefreshMinutes[value] != State.AutoRefreshMinutes)
            _ = State.SetAutoRefreshAsync(RefreshMinutes[value]);
    }

    public override void Rebuild()
    {
        WalletList = Service.Wallets;
        Stats = Loc.F("{0} opérations · {1} cryptos · {2} wallets", Service.Transactions.Count, Service.Assets.Count, Service.Wallets.Count);
        EurBase = Fmt.Number(Service.EurInvestedBase, 2);
        EurSummary = Loc.F("Total : {0} € = départ {1} € + achats saisis {2} €", Fmt.Number(Service.TotalInvestedEur, 2), Fmt.Number(Service.EurInvestedBase, 2), Fmt.Number(Service.InvestedEurFromTransactions, 2));
        var idx = Array.IndexOf(RefreshMinutes, State.AutoRefreshMinutes);
        if (idx >= 0 && idx != RefreshIndex) RefreshIndex = idx;
        if (string.IsNullOrEmpty(ApiStatus) || ApiStatus.StartsWith('✓') || ApiStatus == Loc.T(NoKeyStatus))
            ApiStatus = State.HasApiKey ? Loc.T("✓ Une clé est enregistrée.") : Loc.T(NoKeyStatus);
    }

    private const string NoKeyStatus = "Aucune clé : cours via CoinGecko (gratuit, sans compte).";

    [RelayCommand]
    private async Task SaveApiKeyAsync()
    {
        var key = ApiKey.Trim();
        if (key.Length == 0) { ApiStatus = Loc.T("Collez votre clé avant d'enregistrer."); return; }
        IsBusy = true;
        ApiStatus = Loc.T("Vérification auprès de CoinMarketCap…");
        var previous = Service.Market.ApiKey;
        try
        {
            Service.Market.ApiKey = key;
            await Service.Market.GetQuotesAsync([CoinMarketCapClient.BtcId]);
            await State.Secrets.SaveApiKeyAsync(key);
            State.HasApiKey = true;
            ApiKey = "";
            ApiStatus = Loc.T("✓ Clé valide et enregistrée dans le coffre sécurisé d'Android.");
            await State.RefreshAsync();
        }
        catch (CoinMarketCapException ex)
        {
            Service.Market.ApiKey = previous;
            ApiStatus = Loc.T("Clé non enregistrée : ") + ex.Message;
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private Task OpenCmcAsync() => Launcher.Default.OpenAsync("https://pro.coinmarketcap.com/account");

    [RelayCommand]
    private async Task SaveEurBaseAsync()
    {
        if (!Fmt.TryParseDecimal(EurBase, out var v) || v < 0) { await Ui.Alert(Loc.T("Montant invalide"), Loc.T("Saisissez un montant en euros.")); return; }
        await Service.SetEurInvestedBaseAsync(v);
    }

    /// <summary>Liste des wallets matériels proposés (ordre alphabétique) ; le type passe à « Cold Wallet ».</summary>
    [RelayCommand]
    private async Task PickWalletModelAsync()
    {
        var models = WalletTypes.AvailableSuggestions(Service.Wallets).ToArray();
        if (models.Length == 0) { await Ui.Alert("Wallet", Loc.T("Tous les modèles proposés sont déjà dans votre liste.")); return; }
        var choice = await Ui.Top.DisplayActionSheetAsync(Loc.T("Choisir un modèle"), Loc.T("Annuler"), null, models);
        if (choice is null || !models.Contains(choice)) return;
        NewWalletName = choice;
        NewWalletType = WalletTypes.ColdWallet;
    }

    [RelayCommand]
    private async Task AddWalletAsync()
    {
        try
        {
            await Service.SaveWalletAsync(new Wallet { Name = NewWalletName, Type = NewWalletType });
            NewWalletName = "";
        }
        catch (ArgumentException ex) { await Ui.Alert("Wallet", ex.Message); }
    }

    [RelayCommand]
    private async Task DeleteWalletAsync(Wallet? w)
    {
        if (w is null || !await Ui.Confirm(Loc.T("Supprimer le wallet"), Loc.F("Supprimer « {0} » ?", w.Name), Loc.T("Supprimer"))) return;
        try { await Service.DeleteWalletAsync(w.Id); }
        catch (InvalidOperationException ex) { await Ui.Alert("Wallet", ex.Message); }
    }

    // ---------- Sauvegarde ----------

    [RelayCommand]
    private async Task ExportAsync()
    {
        var key = await State.Secrets.LoadApiKeyAsync();
        string? password = null;
        if (!string.IsNullOrEmpty(key))
        {
            var r = await PasswordPage.AskAsync(Loc.T("Protéger la clé API"),
                Loc.T("La sauvegarde contiendra votre clé API chiffrée avec ce mot de passe (8 caractères minimum). Il sera demandé pour la restaurer."),
                confirm: true, skipText: Loc.T("Sans la clé"));
            if (r.Choice == PasswordChoice.Cancel) return;
            if (r.Choice == PasswordChoice.Skip) key = null; else password = r.Password;
        }
        IsBusy = true;
        try
        {
            var file = Path.Combine(FileSystem.CacheDirectory, AutoBackupRunner.ManualFileName(State.AutoBackup.Config.DateInFileName, DateTime.Now));
            await BackupService.ExportAsync(AppDbContext.DefaultDbPath, file, key, password);
            await Share.Default.RequestAsync(new ShareFileRequest { Title = Loc.T("Sauvegarde CryptoDashboard"), File = new ShareFile(file, "application/octet-stream") });
        }
        catch (Exception ex) { await Ui.Alert(Loc.T("Export impossible"), ex.Message); }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task RestoreAsync()
    {
        FileResult? picked;
        try { picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = Loc.T("Choisir une sauvegarde CryptoDashboard (.cfbackup)") }); }
        catch (Exception ex) { await Ui.Alert(Loc.T("Fichier"), ex.Message); return; }
        if (picked is null) return;

        var local = Path.Combine(FileSystem.CacheDirectory, "restore" + BackupService.Extension);
        await using (var src = await picked.OpenReadAsync())
        await using (var dst = File.Create(local))
            await src.CopyToAsync(dst);

        BackupManifest m;
        try { m = BackupService.ReadManifest(local); }
        catch (BackupException ex) { await Ui.Alert(Loc.T("Sauvegarde invalide"), ex.Message); return; }

        var when = m.CreatedUtc.ToLocalTime().ToString(Loc.T("d MMMM yyyy à HH:mm"), Fmt.Culture);
        if (!await Ui.Confirm(Loc.T("Restaurer cette sauvegarde ?"),
                Loc.F("Sauvegarde du {0}{1} : {2} opérations, {3} cryptos, {4} wallets", when, m.MachineName is { } pc ? $" (PC {pc})" : "", m.Transactions, m.Assets, m.Wallets) +
                Loc.T(m.ApiKey is null ? ", sans clé API." : ", avec la clé API.") + "\n\n" + Loc.T("Toutes les données du téléphone seront remplacées."), Loc.T("Restaurer")))
            return;

        string? apiKey = null;
        if (m.ApiKey is not null)
        {
            var r = await PasswordPage.AskAsync(Loc.T("Clé API de la sauvegarde"), Loc.T("Mot de passe choisi lors de l'export."), confirm: false, skipText: Loc.T("Ignorer la clé"),
                validate: p =>
                {
                    try { apiKey = BackupService.DecryptApiKey(m, p); return null; }
                    catch (BackupException ex) { return ex.Message; }
                });
            if (r.Choice == PasswordChoice.Cancel) return;
            if (r.Choice == PasswordChoice.Skip) apiKey = null;
        }

        IsBusy = true;
        try
        {
            BackupService.RestoreDatabase(local, AppDbContext.DefaultDbPath);
            if (apiKey is not null) await State.Secrets.SaveApiKeyAsync(apiKey);
            await State.InitializeAsync();
            await Ui.Alert(Loc.T("Restauration terminée"), Loc.F("{0} opérations restaurées.", m.Transactions));
        }
        catch (Exception ex) { await Ui.Alert(Loc.T("Restauration impossible"), ex.Message); }
        finally { IsBusy = false; File.Delete(local); }
    }

    // ---------- Aide et À propos ----------

    public string AboutVersion => AboutInfo.VersionLine;
    public string AboutDate => AboutInfo.DateLine;
    public string AboutDescription => AboutInfo.Description;
    public string AboutContactLine => AboutInfo.ContactLine;
    public string AboutEmail => AboutInfo.ContactEmail;
    public string AboutCredits => AboutInfo.Credits;
    public string AboutDisclaimer => AboutInfo.Disclaimer;

    [RelayCommand]
    private Task OpenHelpAsync() => Ui.Nav.PushModalAsync(new Views.HelpPage());

    [RelayCommand]
    private async Task MailContactAsync()
    {
        try { await Launcher.Default.OpenAsync(new Uri("mailto:" + AboutInfo.ContactEmail + "?subject=CryptoDashboard%20" + AboutInfo.Version)); }
        catch (Exception)
        {
            await Clipboard.Default.SetTextAsync(AboutInfo.ContactEmail);
            await Ui.Alert(Loc.T("À propos"), Loc.F("Adresse copiée : {0}", AboutInfo.ContactEmail));
        }
    }
    public string CsvHelp => Loc.T(Core.Import.CsvImport.SupportedHelp);

    /// <summary>Import d'un export CSV de plateforme (Binance, Coinbase, Kraken, Bitpanda…). Renvoie vrai si des opérations ont été ajoutées.</summary>
    [RelayCommand]
    public async Task<bool> ImportCsvAsync()
    {
        FileResult? picked;
        try { picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = Loc.T("Choisir l'export CSV de votre plateforme") }); }
        catch (Exception ex) { await Ui.Alert(Loc.T("Fichier"), ex.Message); return false; }
        if (picked is null) return false;
        IsBusy = true;
        try
        {
            string text;
            await using (var s = await picked.OpenReadAsync())
            using (var reader = new StreamReader(s))
                text = await reader.ReadToEndAsync();
            Core.Import.CsvImportPreview preview;
            try { preview = await Service.PreviewCsvAsync(text); }
            catch (FormatException ex) { await Ui.Alert(Loc.T("Format non reconnu"), ex.Message); return false; }
            if (preview.Operations.Count == 0) { await Ui.Alert(Loc.T("Import CSV"), ImportSummary.Describe(preview)); return false; }
            var wallet = preview.PlatformName;
            if (!await Ui.Confirm(Loc.F("Importer {0}", wallet),
                    ImportSummary.Describe(preview) + "\n\n" + Loc.F("Wallet : « {0} » (créé si besoin).", wallet) + "\n\n" + Loc.T(ImportSummary.Privacy), Loc.T("Importer")))
                return false;
            var (added, dup) = await Service.ApplyCsvImportAsync(preview, wallet);
            await Ui.Alert(Loc.T("Import terminé"), Loc.F("{0} opération(s) ajoutée(s)", added) + (dup > 0 ? Loc.F(", {0} déjà présente(s) ignorée(s).", dup) : "."));
            if (added > 0) _ = State.RefreshAsync();
            return added > 0;
        }
        catch (Exception ex) { await Ui.Alert(Loc.T("Import impossible"), ex.Message); return false; }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task ResetAsync()
    {
        var choice = await Ui.Top.DisplayActionSheetAsync(
            Loc.T("Effacer toutes les données, paramètres et la clé API de ce téléphone ?"), Loc.T("Annuler"), Loc.T("Tout effacer"), Loc.T("Exporter une sauvegarde d'abord"));
        if (choice == Loc.T("Exporter une sauvegarde d'abord")) { await ExportAsync(); return; }
        if (choice != Loc.T("Tout effacer")) return;
        if (!await Ui.Confirm(Loc.T("Dernière confirmation"), Loc.T("Les données ne pourront pas être récupérées sans sauvegarde."), Loc.T("Tout effacer"))) return;
        BackupService.DeleteDatabaseFiles(AppDbContext.DefaultDbPath);
        await State.Secrets.SaveApiKeyAsync(null);
        await State.Secrets.SaveBackupPasswordAsync(null);
        State.AutoBackup.Delete();
        await State.InitializeAsync();
    }
}

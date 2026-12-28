using CryptoFolio.Core.Backup;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Localization;

namespace CryptoFolio.Mobile.Services;

/// <summary>Sauvegarde automatique sur le téléphone : dossier du téléphone ou fichier Google Drive.</summary>
public sealed class MobileAutoBackup(MobileSecrets secrets)
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    public AutoBackupConfig Config { get; private set; } = AutoBackupConfigStore.Load();

    public event Action? StateChanged;

    public void Reload()
    {
        Config = AutoBackupConfigStore.Load();
        StateChanged?.Invoke();
    }

    public void Save()
    {
        AutoBackupConfigStore.Save(Config);
        StateChanged?.Invoke();
    }

    public void Delete()
    {
        AutoBackupConfigStore.Delete();
        Reload();
    }

    /// <summary>Demande un dossier du téléphone. Renvoie faux si l'utilisateur annule.</summary>
    public async Task<bool> ChooseFolderAsync()
    {
#if ANDROID
        var uri = await Platforms.Android.AndroidDocuments.PickFolderAsync();
        if (uri is null) return false;
        SetDestination(BackupDestinationKind.Folder, uri.ToString()!, Platforms.Android.AndroidDocuments.Describe(uri, isFolder: true));
        return true;
#else
        await Task.CompletedTask;
        return false;
#endif
    }

    /// <summary>Crée (ou choisit) le fichier de sauvegarde, typiquement dans Google Drive.</summary>
    public async Task<bool> ChooseFileAsync()
    {
#if ANDROID
        var uri = await Platforms.Android.AndroidDocuments.CreateFileAsync(AutoBackupRunner.SingleFileName);
        if (uri is null) return false;
        SetDestination(BackupDestinationKind.SingleFile, uri.ToString()!, Platforms.Android.AndroidDocuments.Describe(uri, isFolder: false));
        return true;
#else
        await Task.CompletedTask;
        return false;
#endif
    }

    private void SetDestination(BackupDestinationKind kind, string destination, string label)
    {
        Config.DestinationKind = kind;
        Config.Destination = destination;
        Config.DestinationLabel = label;
        Config.LastError = null;
        if (Config.Frequency == BackupFrequency.Off) Config.Frequency = BackupFrequency.Daily;
        Save();
    }

    private IBackupTarget CreateTarget()
    {
#if ANDROID
        var uri = Android.Net.Uri.Parse(Config.Destination)!;
        return Config.DestinationKind == BackupDestinationKind.SingleFile
            ? new Platforms.Android.AndroidDocuments.FileTarget(uri)
            : new Platforms.Android.AndroidDocuments.FolderTarget(uri);
#else
        return new FolderBackupTarget(Config.Destination!);
#endif
    }

    public Task<AutoBackupOutcome?> RunIfDueAsync() =>
        AutoBackupSchedule.IsDue(Config, DateTime.UtcNow) ? RunCoreAsync() : Task.FromResult<AutoBackupOutcome?>(null);

    public Task<AutoBackupOutcome?> RunNowAsync() => RunCoreAsync();

    private CancellationTokenSource? _debounce;

    /// <summary>Sauvegarde déclenchée par un événement (passage en arrière-plan, nouvelle opération) si c'est le mode choisi.</summary>
    public async Task<AutoBackupOutcome?> RunForEventAsync(BackupFrequency trigger)
    {
        if (Config.Frequency != trigger || !Config.HasDestination) return null;
        if (trigger == BackupFrequency.AfterChange)
        {
            _debounce?.Cancel();
            var cts = _debounce = new CancellationTokenSource();
            try { await Task.Delay(TimeSpan.FromSeconds(4), cts.Token); }
            catch (TaskCanceledException) { return null; }
        }
        return await RunCoreAsync();
    }

    private async Task<AutoBackupOutcome?> RunCoreAsync()
    {
        if (string.IsNullOrWhiteSpace(Config.Destination))
            return new AutoBackupOutcome(false, Loc.T("Choisissez d'abord une destination."));
        if (!await _lock.WaitAsync(0)) return null;
        try
        {
            var key = await secrets.LoadApiKeyAsync();
            var password = await secrets.LoadBackupPasswordAsync();
            var target = CreateTarget();
#if ANDROID
            // Fichier Google Drive unique : copies datées en plus, dans Documents/CryptoDashboard/Sauvegardes.
            IBackupTarget? dated = Config.DestinationKind == BackupDestinationKind.SingleFile ? new Platforms.Android.LocalBackupFolder() : null;
#else
            IBackupTarget? dated = null;
#endif
            var outcome = await Task.Run(() => AutoBackupRunner.RunAsync(Config, target, AppDbContext.DefaultDbPath, key, password, datedCopies: dated));
#if ANDROID
            // Fichier renommé avec la date : la destination enregistrée suit le nouveau nom.
            if (target is Platforms.Android.AndroidDocuments.FileTarget { RenamedUri: { } renamed })
            {
                Config.Destination = renamed.ToString();
                Config.DestinationLabel = Platforms.Android.AndroidDocuments.Describe(renamed, isFolder: false);
                AutoBackupConfigStore.Save(Config);
            }
#endif
            MainThread.BeginInvokeOnMainThread(() => StateChanged?.Invoke());
            return outcome;
        }
        catch (Exception ex)
        {
            return new AutoBackupOutcome(false, ex.Message);
        }
        finally
        {
            _lock.Release();
        }
    }
}

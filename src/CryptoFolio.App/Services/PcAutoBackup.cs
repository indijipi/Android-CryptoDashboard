using System.IO;
using CryptoFolio.Core.Backup;
using CryptoFolio.Core.Data;

namespace CryptoFolio.App.Services;

/// <summary>Sauvegarde automatique sur PC : dossier local ou dossier Google Drive pour ordinateur.</summary>
public sealed class PcAutoBackup(SecretStore secrets)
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

    /// <summary>Dossier « Mon Drive » de Google Drive pour ordinateur, s'il est installé.</summary>
    public static string? FindGoogleDrive()
    {
        foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady))
            foreach (var name in new[] { "Mon Drive", "My Drive" })
            {
                var p = Path.Combine(d.RootDirectory.FullName, name);
                if (Directory.Exists(p)) return p;
            }
        return null;
    }

    public static string DefaultLocalFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CryptoFolio", "Sauvegardes");

    /// <summary>Lance la sauvegarde si elle est due (au démarrage puis toutes les heures). Renvoie le résultat, ou null si rien à faire.</summary>
    public Task<AutoBackupOutcome?> RunIfDueAsync() =>
        AutoBackupSchedule.IsDue(Config, DateTime.UtcNow) ? RunCoreAsync() : Task.FromResult<AutoBackupOutcome?>(null);

    public Task<AutoBackupOutcome?> RunNowAsync() => RunCoreAsync();

    private CancellationTokenSource? _debounce;

    /// <summary>
    /// Sauvegarde déclenchée par un événement (fermeture, nouvelle opération) si c'est le mode choisi.
    /// Après une modification, on attend quelques secondes pour regrouper les saisies rapprochées.
    /// </summary>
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
        if (string.IsNullOrWhiteSpace(Config.Destination)) return new AutoBackupOutcome(false, Core.Localization.Loc.T("Choisissez d'abord un dossier de destination."));
        if (!await _lock.WaitAsync(0)) return null; // déjà en cours
        try
        {
            var outcome = await Task.Run(() => AutoBackupRunner.RunAsync(Config, new FolderBackupTarget(Config.Destination!),
                AppDbContext.DefaultDbPath, secrets.LoadApiKey(), secrets.LoadBackupPassword()));
            StateChanged?.Invoke();
            return outcome;
        }
        finally
        {
            _lock.Release();
        }
    }
}

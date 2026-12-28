using System.Text.Json;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Localization;

namespace CryptoFolio.Core.Backup;

/// <summary>
/// Quand faire la sauvegarde automatique. <see cref="Off"/> : manuelle uniquement (bouton « Sauvegarder maintenant »).
/// <see cref="OnClose"/> : à la fermeture de l'application (Android : quand elle passe en arrière-plan).
/// <see cref="AfterChange"/> : après chaque opération ajoutée, modifiée, supprimée ou importée.
/// </summary>
public enum BackupFrequency { Off = 0, Daily = 1, Weekly = 2, Monthly = 3, OnClose = 4, AfterChange = 5 }

/// <summary>Type de destination des sauvegardes automatiques.</summary>
public enum BackupDestinationKind
{
    None = 0,
    /// <summary>Dossier (PC : chemin ; Android : dossier choisi via le sélecteur système). Une nouvelle sauvegarde horodatée à chaque fois.</summary>
    Folder = 1,
    /// <summary>Fichier unique mis à jour à chaque sauvegarde (Android : fichier Google Drive). L'historique est celui des versions du service.</summary>
    SingleFile = 2,
}

/// <summary>
/// Réglages de la sauvegarde automatique. Propres à chaque appareil (un chemin de PC n'a pas de sens sur le téléphone) :
/// ils sont stockés dans un fichier à côté de la base, et ne sont donc ni exportés ni écrasés par une restauration.
/// </summary>
public sealed class AutoBackupConfig
{
    public BackupFrequency Frequency { get; set; } = BackupFrequency.Off;
    /// <summary>Nombre de sauvegardes automatiques gardées dans le dossier (les plus anciennes sont supprimées). Modifiable librement.</summary>
    public int KeepCount { get; set; } = DefaultKeepCount;
    public const int DefaultKeepCount = 30, MaxKeepCount = 9999;
    /// <summary>Ajouter la date et l'heure au nom du fichier (une nouvelle sauvegarde à chaque fois). Sans date : un seul fichier, remplacé à chaque sauvegarde.</summary>
    public bool DateInFileName { get; set; } = true;
    public BackupDestinationKind DestinationKind { get; set; }
    /// <summary>Chemin du dossier (PC) ou URI du document / dossier (Android).</summary>
    public string? Destination { get; set; }
    /// <summary>Libellé lisible de la destination (ex. « Google Drive › CryptoFolio-auto.cfbackup »).</summary>
    public string? DestinationLabel { get; set; }
    public bool IncludeApiKey { get; set; } = true;
    public DateTime? LastBackupUtc { get; set; }
    public DateTime? LastAttemptUtc { get; set; }
    public string? LastError { get; set; }

    public bool HasDestination => DestinationKind != BackupDestinationKind.None && !string.IsNullOrWhiteSpace(Destination);
    public bool IsConfigured => Frequency != BackupFrequency.Off && HasDestination;
    /// <summary>Sauvegarde déclenchée par un événement (fermeture, modification) plutôt qu'à intervalle régulier.</summary>
    public bool IsEventDriven => Frequency is BackupFrequency.OnClose or BackupFrequency.AfterChange;
}

public static class AutoBackupSchedule
{
    public static TimeSpan Interval(BackupFrequency f) => f switch
    {
        BackupFrequency.Daily => TimeSpan.FromDays(1),
        BackupFrequency.Weekly => TimeSpan.FromDays(7),
        BackupFrequency.Monthly => TimeSpan.FromDays(30),
        _ => TimeSpan.MaxValue,
    };

    /// <summary>
    /// Une sauvegarde est due si l'intervalle est écoulé depuis la dernière réussie. Après un échec,
    /// on attend une heure avant de réessayer pour ne pas insister en boucle (ex. hors connexion).
    /// </summary>
    public static bool IsDue(AutoBackupConfig c, DateTime nowUtc)
    {
        if (!c.IsConfigured || c.IsEventDriven) return false;
        if (c.LastError is not null && c.LastAttemptUtc is { } attempt && nowUtc - attempt < TimeSpan.FromHours(1)) return false;
        return c.LastBackupUtc is not { } last || nowUtc - last >= Interval(c.Frequency) - TimeSpan.FromMinutes(5);
    }

    public static DateTime? NextDueUtc(AutoBackupConfig c) =>
        !c.IsConfigured || c.IsEventDriven ? null : c.LastBackupUtc is { } last ? last + Interval(c.Frequency) : DateTime.UtcNow;
}

public static class AutoBackupConfigStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private static string PathFor(string? folder) => Path.Combine(folder ?? AppDbContext.DefaultDataFolder, "auto-backup.json");

    public static AutoBackupConfig Load(string? folder = null)
    {
        try
        {
            var p = PathFor(folder);
            return File.Exists(p) ? JsonSerializer.Deserialize<AutoBackupConfig>(File.ReadAllText(p)) ?? new() : new();
        }
        catch (Exception) { return new(); }
    }

    public static void Save(AutoBackupConfig config, string? folder = null)
    {
        var p = PathFor(folder);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, JsonSerializer.Serialize(config, Json));
    }

    public static void Delete(string? folder = null)
    {
        var p = PathFor(folder);
        if (File.Exists(p)) File.Delete(p);
    }
}

/// <summary>Destination d'une sauvegarde automatique (dossier local, Google Drive…).</summary>
public interface IBackupTarget
{
    /// <summary>Copie le fichier de sauvegarde <paramref name="sourceFile"/> vers la destination.</summary>
    Task SaveAsync(string sourceFile, string fileName, CancellationToken ct = default);

    /// <summary>Ne garde que les <paramref name="keep"/> sauvegardes automatiques les plus récentes.</summary>
    Task PruneAsync(int keep, CancellationToken ct = default);
}

/// <summary>Dossier du disque (PC, y compris le lecteur Google Drive pour ordinateur).</summary>
public sealed class FolderBackupTarget(string folder) : IBackupTarget
{
    public async Task SaveAsync(string sourceFile, string fileName, CancellationToken ct = default)
    {
        Directory.CreateDirectory(folder);
        var dest = Path.Combine(folder, fileName);
        var tmp = dest + ".tmp";
        await using (var src = File.OpenRead(sourceFile))
        await using (var dst = File.Create(tmp))
            await src.CopyToAsync(dst, ct);
        File.Move(tmp, dest, overwrite: true);
    }

    public Task PruneAsync(int keep, CancellationToken ct = default)
    {
        if (keep <= 0 || !Directory.Exists(folder)) return Task.CompletedTask;
        foreach (var old in AutoBackupRunner.FilePrefixes.SelectMany(p => Directory.GetFiles(folder, p + "*" + BackupService.Extension)).Distinct()
                     .OrderByDescending(f => AutoBackupRunner.DateKey(Path.GetFileName(f)), StringComparer.Ordinal).Skip(keep))
        {
            try { File.Delete(old); } catch (IOException) { }
        }
        return Task.CompletedTask;
    }
}

public sealed record AutoBackupOutcome(bool Success, string Message);

/// <summary>Exécute une sauvegarde automatique : export complet, dépôt à la destination, rotation, mise à jour de l'état.</summary>
public static class AutoBackupRunner
{
    public const string FilePrefix = "cryptodashboard-auto-";
    /// <summary>Préfixes reconnus pour la rotation (ancien nom de l'application compris).</summary>
    public static readonly string[] FilePrefixes = [FilePrefix, "cryptofolio-auto-"];
    public const string SingleFileName = "CryptoDashboard-auto" + BackupService.Extension;

    /// <summary>Partie datée du nom (sans le préfixe) : sert à trier les sauvegardes, ancien et nouveau nom confondus.</summary>
    public static string DateKey(string fileName)
    {
        foreach (var p in FilePrefixes)
            if (fileName.StartsWith(p, StringComparison.Ordinal)) return fileName[p.Length..];
        return fileName;
    }

    /// <summary>Nom d'une sauvegarde manuelle (exportée), avec ou sans la date.</summary>
    public static string ManualFileName(bool withDate, DateTime localNow) =>
        withDate ? $"cryptodashboard-sauvegarde-{localNow:yyyy-MM-dd_HHmm}{BackupService.Extension}" : "cryptodashboard-sauvegarde" + BackupService.Extension;

    /// <summary>Le nombre saisi par l'utilisateur, ramené entre 1 et le maximum (null s'il n'est pas lisible).</summary>
    public static int? ParseKeepCount(string? text) =>
        int.TryParse((text ?? "").Trim(), out var n) && n >= 1 ? Math.Min(n, AutoBackupConfig.MaxKeepCount) : null;

    public static string FileNameFor(DateTime localNow) => $"{FilePrefix}{localNow:yyyy-MM-dd_HHmm}{BackupService.Extension}";

    /// <param name="apiKey">Clé API à inclure (null pour ne pas l'inclure).</param>
    /// <param name="password">Mot de passe qui chiffre la clé API ; sans lui, la clé n'est pas incluse.</param>
    public static async Task<AutoBackupOutcome> RunAsync(AutoBackupConfig config, IBackupTarget target, string dbPath,
        string? apiKey, string? password, string? configFolder = null, CancellationToken ct = default, IBackupTarget? datedCopies = null)
    {
        var now = DateTime.UtcNow;
        config.LastAttemptUtc = now;
        var temp = Path.Combine(Path.GetTempPath(), $"cf-auto-{Guid.NewGuid():N}{BackupService.Extension}");
        try
        {
            var includeKey = config.IncludeApiKey && !string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(password);
            var m = await BackupService.ExportAsync(dbPath, temp, includeKey ? apiKey : null, includeKey ? password : null);
            // Avec l'horodatage, le nom porte la date ; pour un fichier unique (Google Drive), la destination le renomme si elle le peut.
            var name = config.DateInFileName ? FileNameFor(now.ToLocalTime()) : SingleFileName;
            await target.SaveAsync(temp, name, ct);
            if (config.DestinationKind == BackupDestinationKind.Folder && config.DateInFileName) await target.PruneAsync(config.KeepCount, ct);
            // Fichier unique (ex. Google Drive) : il reçoit toujours la dernière sauvegarde ; avec l'horodatage, une copie datée
            // est aussi gardée à part (dossier local), avec le nombre de sauvegardes choisi.
            if (datedCopies is not null && config.DateInFileName && config.DestinationKind == BackupDestinationKind.SingleFile)
            {
                await datedCopies.SaveAsync(temp, FileNameFor(now.ToLocalTime()), ct);
                await datedCopies.PruneAsync(config.KeepCount, ct);
            }

            config.LastBackupUtc = now;
            config.LastError = null;
            var note = config.IncludeApiKey && !string.IsNullOrEmpty(apiKey) && !includeKey ? Loc.T(" (sans clé API : aucun mot de passe de sauvegarde défini)") : "";
            return new AutoBackupOutcome(true, Loc.F("Sauvegarde réussie : {0} opérations{1}.", m.Transactions, note));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            config.LastError = ex.Message;
            return new AutoBackupOutcome(false, Loc.T("Sauvegarde automatique impossible : ") + ex.Message);
        }
        finally
        {
            AutoBackupConfigStore.Save(config, configFolder);
            try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { }
        }
    }
}

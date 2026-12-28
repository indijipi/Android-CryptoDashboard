using Android.Content;
using Android.Provider;
using CryptoFolio.Core.Backup;

namespace CryptoFolio.Mobile.Platforms.Android;

/// <summary>
/// Dossier du téléphone « Documents/CryptoDashboard/Sauvegardes » pour les copies datées, quand la destination principale
/// est un fichier Google Drive unique. Aucune autorisation n'est demandée (MediaStore, Android 10 et plus ; avant Android 10,
/// dossier de l'application). Les plus anciennes copies sont supprimées au-delà du nombre choisi.
/// </summary>
public sealed class LocalBackupFolder : IBackupTarget
{
    public const string RelativePath = "Documents/CryptoDashboard/Sauvegardes/";
    private const string Mime = "application/octet-stream";

    private static ContentResolver Resolver => global::Android.App.Application.Context.ContentResolver!;
    private static bool UseMediaStore => OperatingSystem.IsAndroidVersionAtLeast(29);
    private static global::Android.Net.Uri Collection => MediaStore.Files.GetContentUri("external")!;

    /// <summary>Dossier de repli (Android 8 et 9) : dossier de l'application sur le stockage partagé.</summary>
    private static string LegacyFolder =>
        Path.Combine(global::Android.App.Application.Context.GetExternalFilesDir(null)?.AbsolutePath ?? FileSystem.AppDataDirectory, "Sauvegardes");

    /// <summary>Emplacement lisible, pour l'interface.</summary>
    public static string Label => UseMediaStore ? RelativePath.TrimEnd('/') : LegacyFolder;

    public async Task SaveAsync(string sourceFile, string fileName, CancellationToken ct = default)
    {
        if (!UseMediaStore)
        {
            await new FolderBackupTarget(LegacyFolder).SaveAsync(sourceFile, fileName, ct);
            return;
        }
        var values = new ContentValues();
        values.Put(MediaStore.IMediaColumns.DisplayName, fileName);
        values.Put(MediaStore.IMediaColumns.MimeType, Mime);
        values.Put(MediaStore.IMediaColumns.RelativePath, RelativePath);
        values.Put(MediaStore.IMediaColumns.IsPending, 1);
        var uri = Resolver.Insert(Collection, values) ?? throw new IOException("Création de la copie locale impossible.");
        try
        {
            await using (var output = Resolver.OpenOutputStream(uri, "w") ?? throw new IOException("Écriture de la copie locale impossible."))
            await using (var input = File.OpenRead(sourceFile))
                await input.CopyToAsync(output, ct);
            var done = new ContentValues();
            done.Put(MediaStore.IMediaColumns.IsPending, 0);
            Resolver.Update(uri, done, null, null);
        }
        catch
        {
            try { Resolver.Delete(uri, null, null); } catch (Exception) { }
            throw;
        }
    }

    public Task PruneAsync(int keep, CancellationToken ct = default)
    {
        if (keep <= 0) return Task.CompletedTask;
        if (!UseMediaStore) return new FolderBackupTarget(LegacyFolder).PruneAsync(keep, ct);
        var found = new List<(long Id, string Name)>();
        using (var c = Resolver.Query(Collection, [IBaseColumns.Id, MediaStore.IMediaColumns.DisplayName],
                   MediaStore.IMediaColumns.RelativePath + "=?", [RelativePath], null))
        {
            while (c is not null && c.MoveToNext())
            {
                var name = c.GetString(1) ?? "";
                if (AutoBackupRunner.FilePrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal))) found.Add((c.GetLong(0), name));
            }
        }
        foreach (var (id, _) in found.OrderByDescending(f => AutoBackupRunner.DateKey(f.Name), StringComparer.Ordinal).Skip(keep))
        {
            try { Resolver.Delete(ContentUris.WithAppendedId(Collection, id), null, null); }
            catch (Exception) { /* on réessaiera à la prochaine sauvegarde */ }
        }
        return Task.CompletedTask;
    }
}

using Android.App;
using Android.Content;
using Android.Provider;
using CryptoFolio.Core.Backup;
using CryptoFolio.Core.Localization;
using AUri = Android.Net.Uri;

namespace CryptoFolio.Mobile.Platforms.Android;

/// <summary>
/// Accès aux documents via le sélecteur système d'Android (Storage Access Framework) :
/// un dossier du téléphone, ou un fichier créé dans Google Drive (l'application Drive installée
/// apparaît dans le sélecteur). L'autorisation est conservée : les sauvegardes suivantes se font sans intervention.
/// </summary>
public static class AndroidDocuments
{
    public const int FolderRequest = 4711;
    public const int FileRequest = 4712;
    private const string Mime = "application/octet-stream";
    private static TaskCompletionSource<AUri?>? _pending;

    public static Task<AUri?> PickFolderAsync()
    {
        var i = new Intent(Intent.ActionOpenDocumentTree);
        i.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission | ActivityFlags.GrantPersistableUriPermission);
        return Start(i, FolderRequest);
    }

    public static Task<AUri?> CreateFileAsync(string fileName)
    {
        var i = new Intent(Intent.ActionCreateDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType(Mime);
        i.PutExtra(Intent.ExtraTitle, fileName);
        i.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission | ActivityFlags.GrantPersistableUriPermission);
        return Start(i, FileRequest);
    }

    private static Task<AUri?> Start(Intent intent, int code)
    {
        _pending?.TrySetResult(null);
        _pending = new TaskCompletionSource<AUri?>();
        var activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity ?? throw new InvalidOperationException(Loc.T("Aucune activité Android."));
        activity.StartActivityForResult(intent, code);
        return _pending.Task;
    }

    /// <summary>Appelé par MainActivity.OnActivityResult.</summary>
    public static void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        if (requestCode is not (FolderRequest or FileRequest) || _pending is null) return;
        var uri = resultCode == Result.Ok ? data?.Data : null;
        if (uri is not null)
        {
            try
            {
                Microsoft.Maui.ApplicationModel.Platform.AppContext.ContentResolver!
                    .TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
            }
            catch (Java.Lang.SecurityException) { /* certains fournisseurs n'accordent pas d'accès durable */ }
        }
        var p = _pending;
        _pending = null;
        p.TrySetResult(uri);
    }

    /// <summary>Libellé lisible d'une destination (« Google Drive › CryptoFolio-auto.cfbackup », « Téléphone › Documents/CryptoFolio »…).</summary>
    public static string Describe(AUri uri, bool isFolder)
    {
        var provider = uri.Authority switch
        {
            "com.google.android.apps.docs.storage" or "com.google.android.apps.docs.storage.legacy" => "Google Drive",
            "com.android.externalstorage.documents" => Loc.T("Téléphone"),
            "com.android.providers.downloads.documents" => Loc.T("Téléchargements"),
            var a => a ?? Loc.T("Stockage"),
        };
        string name;
        try
        {
            if (isFolder)
            {
                var id = DocumentsContract.GetTreeDocumentId(uri) ?? "";
                name = id.Contains(':') ? id[(id.IndexOf(':') + 1)..] : id;
                if (name.Length == 0) name = Loc.T("racine");
            }
            else
            {
                using var c = Microsoft.Maui.ApplicationModel.Platform.AppContext.ContentResolver!.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
                name = c is not null && c.MoveToFirst() ? c.GetString(0) ?? Loc.T("fichier") : Loc.T("fichier");
            }
        }
        catch (Exception) { name = "?"; }
        return $"{provider} › {name}";
    }

    private static ContentResolver Resolver => Microsoft.Maui.ApplicationModel.Platform.AppContext.ContentResolver!;

    internal static async Task CopyToAsync(string sourceFile, AUri target, CancellationToken ct)
    {
        Stream? output;
        try { output = Resolver.OpenOutputStream(target, "wt"); }
        catch (Java.Lang.Exception) { output = Resolver.OpenOutputStream(target, "w"); }
        if (output is null) throw new IOException(Loc.T("Impossible d'écrire dans la destination."));
        await using (output)
        await using (var input = File.OpenRead(sourceFile))
            await input.CopyToAsync(output, ct);
    }

    /// <summary>Fichier unique (ex. dans Google Drive) remplacé à chaque sauvegarde.</summary>
    public sealed class FileTarget(AUri uri) : IBackupTarget
    {
        /// <summary>Nouvelle adresse du fichier s'il a été renommé (avec la date) ; à enregistrer comme destination.</summary>
        public AUri? RenamedUri { get; private set; }

        public async Task SaveAsync(string sourceFile, string fileName, CancellationToken ct = default)
        {
            try { await CopyToAsync(sourceFile, uri, ct); }
            catch (Java.Lang.SecurityException)
            {
                throw new IOException(Loc.T("L'accès au fichier de sauvegarde a été perdu : choisissez à nouveau la destination."));
            }
            // Horodatage : le fichier (ex. dans Google Drive) prend le nom daté de cette sauvegarde, si le service le permet.
            try
            {
                if (CurrentName() is { } current && current != fileName && SupportsRename())
                    RenamedUri = DocumentsContract.RenameDocument(Resolver, uri, fileName);
            }
            catch (Exception) { /* renommage refusé : le contenu est bien enregistré, sous l'ancien nom */ }
        }

        private string? CurrentName()
        {
            using var c = Resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
            return c is not null && c.MoveToFirst() ? c.GetString(0) : null;
        }

        private bool SupportsRename()
        {
            using var c = Resolver.Query(uri, [DocumentsContract.Document.ColumnFlags], null, null, null);
            return c is not null && c.MoveToFirst() && (c.GetInt(0) & (int)DocumentContractFlags.SupportsRename) != 0;
        }

        public Task PruneAsync(int keep, CancellationToken ct = default) => Task.CompletedTask;
    }

    /// <summary>Dossier choisi par l'utilisateur : une sauvegarde horodatée de plus à chaque fois, les plus anciennes supprimées.</summary>
    public sealed class FolderTarget(AUri tree) : IBackupTarget
    {
        private string RootId => DocumentsContract.GetTreeDocumentId(tree) ?? throw new IOException(Loc.T("Dossier de sauvegarde invalide."));

        public async Task SaveAsync(string sourceFile, string fileName, CancellationToken ct = default)
        {
            try
            {
                var parent = DocumentsContract.BuildDocumentUriUsingTree(tree, RootId)!;
                var created = DocumentsContract.CreateDocument(Resolver, parent, Mime, fileName)
                              ?? throw new IOException(Loc.T("Impossible de créer le fichier de sauvegarde dans le dossier choisi."));
                await CopyToAsync(sourceFile, created, ct);
            }
            catch (Java.Lang.SecurityException)
            {
                throw new IOException(Loc.T("L'accès au dossier de sauvegarde a été perdu : choisissez à nouveau la destination."));
            }
        }

        public Task PruneAsync(int keep, CancellationToken ct = default)
        {
            if (keep <= 0) return Task.CompletedTask;
            var children = DocumentsContract.BuildChildDocumentsUriUsingTree(tree, RootId)!;
            var found = new List<(string id, string name)>();
            using (var c = Resolver.Query(children, [DocumentsContract.Document.ColumnDocumentId, DocumentsContract.Document.ColumnDisplayName], null, null, null))
            {
                while (c is not null && c.MoveToNext())
                {
                    var name = c.GetString(1) ?? "";
                    if (AutoBackupRunner.FilePrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal))) found.Add((c.GetString(0)!, name));
                }
            }
            foreach (var (id, _) in found.OrderByDescending(f => AutoBackupRunner.DateKey(f.name), StringComparer.Ordinal).Skip(keep))
            {
                try { DocumentsContract.DeleteDocument(Resolver, DocumentsContract.BuildDocumentUriUsingTree(tree, id)!); }
                catch (Java.Lang.Exception) { /* on réessaiera à la prochaine sauvegarde */ }
            }
            return Task.CompletedTask;
        }
    }
}

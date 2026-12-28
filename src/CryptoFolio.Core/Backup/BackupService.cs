using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CryptoFolio.Core.Localization;
using Microsoft.Data.Sqlite;

namespace CryptoFolio.Core.Backup;

public sealed class BackupException(string message) : Exception(message);

/// <summary>Contenu du fichier manifest.json d'une sauvegarde.</summary>
public sealed class BackupManifest
{
    public string Format { get; set; } = BackupService.FormatId;
    public int Version { get; set; } = 1;
    public DateTime CreatedUtc { get; set; }
    public string? MachineName { get; set; }
    public int Transactions { get; set; }
    public int Assets { get; set; }
    public int Wallets { get; set; }

    /// <summary>Clé API chiffrée par mot de passe (PBKDF2-SHA256 + AES-256-GCM), ou null.</summary>
    public EncryptedSecret? ApiKey { get; set; }
}

public sealed class EncryptedSecret
{
    public int Iterations { get; set; }
    public string Salt { get; set; } = "";
    public string Nonce { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Data { get; set; } = "";
}

/// <summary>
/// Sauvegarde complète et portable (fichier .cfbackup = archive zip) : la base SQLite (opérations, cryptos,
/// wallets, historique, paramètres) et, en option, la clé API chiffrée avec un mot de passe —
/// le chiffrement Windows (DPAPI) utilisé sur ce PC ne serait pas lisible sur un autre.
/// </summary>
public static class BackupService
{
    public const string FormatId = "cryptofolio-backup";
    public const string Extension = ".cfbackup";
    private const string DbEntry = "cryptofolio.db";
    private const string ManifestEntry = "manifest.json";
    private const int Iterations = 310_000;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static async Task<BackupManifest> ExportAsync(string dbPath, string destFile, string? apiKey, string? password)
    {
        if (!string.IsNullOrEmpty(apiKey) && string.IsNullOrEmpty(password))
            throw new BackupException(Loc.T("Un mot de passe est nécessaire pour inclure la clé API."));

        var tempDb = Path.Combine(Path.GetTempPath(), $"cryptofolio-export-{Guid.NewGuid():N}.db");
        try
        {
            // Copie cohérente de la base, même pendant son utilisation (API backup de SQLite).
            await using (var src = new SqliteConnection($"Data Source={dbPath};Mode=ReadOnly"))
            await using (var dst = new SqliteConnection($"Data Source={tempDb};Pooling=False"))
            {
                await src.OpenAsync();
                await dst.OpenAsync();
                src.BackupDatabase(dst);
            }

            var manifest = new BackupManifest
            {
                CreatedUtc = DateTime.UtcNow,
                MachineName = Environment.MachineName,
                ApiKey = string.IsNullOrEmpty(apiKey) ? null : Encrypt(apiKey, password!),
            };
            (manifest.Transactions, manifest.Assets, manifest.Wallets) = Count(tempDb);

            var tmpZip = destFile + ".tmp";
            if (File.Exists(tmpZip)) File.Delete(tmpZip);
            using (var zip = ZipFile.Open(tmpZip, ZipArchiveMode.Create))
            {
                zip.CreateEntryFromFile(tempDb, DbEntry, CompressionLevel.Optimal);
                var entry = zip.CreateEntry(ManifestEntry);
                await using var s = entry.Open();
                await JsonSerializer.SerializeAsync(s, manifest, Json);
            }
            File.Move(tmpZip, destFile, overwrite: true);
            return manifest;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            TryDelete(tempDb);
        }
    }

    /// <summary>Lit et vérifie l'en-tête d'une sauvegarde sans rien modifier.</summary>
    public static BackupManifest ReadManifest(string file)
    {
        try
        {
            using var zip = ZipFile.OpenRead(file);
            var m = zip.GetEntry(ManifestEntry) ?? throw new BackupException(Loc.T("Ce fichier n'est pas une sauvegarde CryptoFolio."));
            if (zip.GetEntry(DbEntry) is null) throw new BackupException(Loc.T("La sauvegarde ne contient pas de base de données."));
            using var s = m.Open();
            var manifest = JsonSerializer.Deserialize<BackupManifest>(s) ?? throw new BackupException(Loc.T("Sauvegarde illisible."));
            if (manifest.Format != FormatId) throw new BackupException(Loc.T("Ce fichier n'est pas une sauvegarde CryptoFolio."));
            return manifest;
        }
        catch (InvalidDataException)
        {
            throw new BackupException(Loc.T("Ce fichier n'est pas une sauvegarde CryptoDashboard (archive invalide)."));
        }
    }

    /// <summary>Déchiffre la clé API d'une sauvegarde. Lève <see cref="BackupException"/> si le mot de passe est faux.</summary>
    public static string DecryptApiKey(BackupManifest manifest, string password)
    {
        if (manifest.ApiKey is null) throw new BackupException(Loc.T("Cette sauvegarde ne contient pas de clé API."));
        return Decrypt(manifest.ApiKey, password);
    }

    /// <summary>
    /// Remplace la base <paramref name="dbPath"/> par celle de la sauvegarde. L'application doit être
    /// redémarrée ensuite. La base remplacée est conservée à côté (« .avant-restauration »).
    /// </summary>
    public static void RestoreDatabase(string file, string dbPath)
    {
        ReadManifest(file);
        var dir = Path.GetDirectoryName(dbPath)!;
        Directory.CreateDirectory(dir);
        var incoming = Path.Combine(dir, $"restore-{Guid.NewGuid():N}.db");
        try
        {
            using (var zip = ZipFile.OpenRead(file))
                zip.GetEntry(DbEntry)!.ExtractToFile(incoming);
            Count(incoming); // vérifie que c'est bien une base CryptoDashboard lisible

            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath)) File.Copy(dbPath, dbPath + ".avant-restauration", overwrite: true);
            DeleteDatabaseFiles(dbPath);
            File.Move(incoming, dbPath);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            TryDelete(incoming);
        }
    }

    /// <summary>Supprime la base et ses fichiers annexes (journal WAL).</summary>
    public static void DeleteDatabaseFiles(string dbPath)
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { dbPath, dbPath + "-wal", dbPath + "-shm", dbPath + "-journal" })
            if (File.Exists(f)) File.Delete(f);
    }

    private static (int tx, int assets, int wallets) Count(string db)
    {
        try
        {
            using var c = new SqliteConnection($"Data Source={db};Mode=ReadOnly;Pooling=False");
            c.Open();
            int Scalar(string table)
            {
                using var cmd = c.CreateCommand();
                cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
            return (Scalar("Transactions"), Scalar("Assets"), Scalar("Wallets"));
        }
        catch (SqliteException)
        {
            throw new BackupException(Loc.T("La base contenue dans la sauvegarde est illisible ou n'est pas une base CryptoFolio."));
        }
    }

    private static EncryptedSecret Encrypt(string secret, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        var plain = Encoding.UTF8.GetBytes(secret);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(key, 16)) aes.Encrypt(nonce, plain, cipher, tag);
        return new EncryptedSecret
        {
            Iterations = Iterations,
            Salt = Convert.ToBase64String(salt),
            Nonce = Convert.ToBase64String(nonce),
            Tag = Convert.ToBase64String(tag),
            Data = Convert.ToBase64String(cipher),
        };
    }

    private static string Decrypt(EncryptedSecret s, string password)
    {
        try
        {
            var key = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(s.Salt), s.Iterations, HashAlgorithmName.SHA256, 32);
            var cipher = Convert.FromBase64String(s.Data);
            var plain = new byte[cipher.Length];
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(Convert.FromBase64String(s.Nonce), cipher, Convert.FromBase64String(s.Tag), plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new BackupException(Loc.T("Mot de passe incorrect."));
        }
        catch (FormatException)
        {
            throw new BackupException(Loc.T("La clé API de la sauvegarde est endommagée."));
        }
    }

    private static void TryDelete(string f)
    {
        try { if (File.Exists(f)) File.Delete(f); } catch (IOException) { }
    }
}

using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace CryptoFolio.App.Services;

/// <summary>
/// Stocke la clé API CoinMarketCap chiffrée avec DPAPI (lisible uniquement par votre session Windows),
/// dans %LOCALAPPDATA%\CryptoFolio\cmc.key — jamais en clair dans la base ni dans un fichier.
/// </summary>
public sealed class SecretStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("CryptoFolio.CMC.v1");
    private readonly string _path;
    private readonly string _backupPath;

    public SecretStore(string folder)
    {
        _path = Path.Combine(folder, "cmc.key");
        _backupPath = Path.Combine(folder, "backup-password.key");
    }

    public string? LoadApiKey() => Load(_path);
    public void SaveApiKey(string? key) => Save(_path, key?.Trim());

    /// <summary>Mot de passe qui chiffre la clé API dans les sauvegardes automatiques.</summary>
    public string? LoadBackupPassword() => Load(_backupPath);
    public void SaveBackupPassword(string? password) => Save(_backupPath, password);

    private static string? Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static void Save(string path, string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, ProtectedData.Protect(Encoding.UTF8.GetBytes(value), Entropy, DataProtectionScope.CurrentUser));
    }
}

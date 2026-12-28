namespace CryptoFolio.Mobile.Services;

/// <summary>Clé API CoinMarketCap stockée dans le coffre sécurisé d'Android (Keystore), jamais en clair.</summary>
public sealed class MobileSecrets
{
    private const string Key = "cmc_api_key";

    public async Task<string?> LoadApiKeyAsync()
    {
        try { return await SecureStorage.Default.GetAsync(Key); }
        catch (Exception) { return null; } // coffre réinitialisé (ex. restauration d'appareil)
    }

    public async Task SaveApiKeyAsync(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) SecureStorage.Default.Remove(Key);
        else await SecureStorage.Default.SetAsync(Key, key.Trim());
    }

    private const string BackupKey = "backup_password";

    /// <summary>Mot de passe qui chiffre la clé API dans les sauvegardes automatiques.</summary>
    public async Task<string?> LoadBackupPasswordAsync()
    {
        try { return await SecureStorage.Default.GetAsync(BackupKey); }
        catch (Exception) { return null; }
    }

    public async Task SaveBackupPasswordAsync(string? password)
    {
        if (string.IsNullOrEmpty(password)) SecureStorage.Default.Remove(BackupKey);
        else await SecureStorage.Default.SetAsync(BackupKey, password);
    }
}

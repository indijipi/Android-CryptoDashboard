using CryptoFolio.Core.Backup;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;
using Microsoft.Data.Sqlite;

namespace CryptoFolio.Tests;

public sealed class BackupServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cf-backup-tests-" + Guid.NewGuid().ToString("N"));

    public BackupServiceTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private async Task<PortfolioService> CreateAsync(string dbPath)
    {
        var svc = new PortfolioService(() => new AppDbContext(dbPath), new CoinMarketCapClient(new HttpClient()));
        svc.Initialize();
        await svc.LoadAsync();
        return svc;
    }

    [Fact]
    public async Task Export_then_restore_on_another_instance_brings_back_data_settings_and_api_key()
    {
        // « PC 1 »
        var db1 = Path.Combine(_dir, "pc1", "cryptofolio.db");
        var pc1 = await CreateAsync(db1);
        var w = await pc1.SaveWalletAsync(new Wallet { Name = "Ledger", Type = "Cold Wallet" });
        var btc = await pc1.AddManualAssetAsync("BTC", "Bitcoin", 60000);
        await pc1.SaveTransactionAsync(new Transaction { Kind = TxKind.Buy, WalletId = w.Id, AssetInId = btc.Id, QtyIn = 0.1m, ValueUsd = 5500, EurUsdRate = 1.1m });
        await pc1.SetEurInvestedBaseAsync(1000);

        var file = Path.Combine(_dir, "save" + BackupService.Extension);
        var manifest = await BackupService.ExportAsync(db1, file, "my-api-key-123", "s3cret!");
        Assert.Equal(1, manifest.Transactions);
        Assert.NotNull(manifest.ApiKey);
        Assert.DoesNotContain("my-api-key-123", await File.ReadAllTextAsync(file)); // jamais en clair

        // « PC 2 » : base existante avec d'autres données, remplacée par la restauration
        var db2 = Path.Combine(_dir, "pc2", "cryptofolio.db");
        var pc2 = await CreateAsync(db2);
        await pc2.SaveWalletAsync(new Wallet { Name = "Autre" });
        BackupService.RestoreDatabase(file, db2);

        var restored = await CreateAsync(db2);
        Assert.Single(restored.Transactions);
        Assert.Equal("Ledger", Assert.Single(restored.Wallets).Name);
        Assert.Equal(1000m + 5000m, restored.TotalInvestedEur); // montant de départ + 5500 $ / 1,1
        Assert.True(File.Exists(db2 + ".avant-restauration"));

        var read = BackupService.ReadManifest(file);
        Assert.Equal("my-api-key-123", BackupService.DecryptApiKey(read, "s3cret!"));
        Assert.Throws<BackupException>(() => BackupService.DecryptApiKey(read, "mauvais"));
    }

    [Fact]
    public async Task Export_without_api_key_needs_no_password_and_invalid_files_are_rejected()
    {
        var db = Path.Combine(_dir, "a", "cryptofolio.db");
        await CreateAsync(db);
        var file = Path.Combine(_dir, "nokey" + BackupService.Extension);
        var m = await BackupService.ExportAsync(db, file, null, null);
        Assert.Null(m.ApiKey);

        await Assert.ThrowsAsync<BackupException>(() => BackupService.ExportAsync(db, file, "key", null));

        var junk = Path.Combine(_dir, "junk" + BackupService.Extension);
        await File.WriteAllTextAsync(junk, "pas une archive");
        Assert.Throws<BackupException>(() => BackupService.ReadManifest(junk));
    }

    [Fact]
    public async Task Schema_upgrade_adds_eur_rate_column_to_an_old_database()
    {
        // Base au format de la version précédente (sans la colonne EurUsdRate).
        var db = Path.Combine(_dir, "old", "cryptofolio.db");
        var svc = await CreateAsync(db);
        var w = await svc.SaveWalletAsync(new Wallet { Name = "Binance" });
        var eth = await svc.AddManualAssetAsync("ETH", "Ethereum", 2000);
        await svc.SaveTransactionAsync(new Transaction { Kind = TxKind.Buy, WalletId = w.Id, AssetInId = eth.Id, QtyIn = 1, ValueUsd = 2200 });
        await svc.SetSettingAsync(PortfolioService.KeyEurUsd, "1.1");
        SqliteConnection.ClearAllPools();
        await using (var c = new SqliteConnection($"Data Source={db}"))
        {
            await c.OpenAsync();
            var cmd = c.CreateCommand();
            cmd.CommandText = "ALTER TABLE Transactions DROP COLUMN EurUsdRate;";
            await cmd.ExecuteNonQueryAsync();
        }
        SqliteConnection.ClearAllPools();

        var upgraded = await CreateAsync(db);
        Assert.Equal(1.1m, Assert.Single(upgraded.Transactions).EurUsdRate);
        Assert.Equal(2000m, upgraded.TotalInvestedEur);
    }
}

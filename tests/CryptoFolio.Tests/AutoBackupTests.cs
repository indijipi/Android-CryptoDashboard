using CryptoFolio.Core.Backup;
using CryptoFolio.Core.Data;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;
using Microsoft.Data.Sqlite;

namespace CryptoFolio.Tests;

public sealed class AutoBackupTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cf-auto-tests-" + Guid.NewGuid().ToString("N"));

    public AutoBackupTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static AutoBackupConfig Config(BackupFrequency f, DateTime? last, string dest = "x") => new()
    {
        Frequency = f, DestinationKind = BackupDestinationKind.Folder, Destination = dest, LastBackupUtc = last,
    };

    [Fact]
    public void Schedule_respects_frequency_and_backs_off_after_failure()
    {
        var now = new DateTime(2026, 11, 19, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(AutoBackupSchedule.IsDue(Config(BackupFrequency.Daily, null), now));                // jamais faite
        Assert.False(AutoBackupSchedule.IsDue(Config(BackupFrequency.Daily, now.AddHours(-20)), now));
        Assert.True(AutoBackupSchedule.IsDue(Config(BackupFrequency.Daily, now.AddHours(-24)), now));
        Assert.False(AutoBackupSchedule.IsDue(Config(BackupFrequency.Weekly, now.AddDays(-6)), now));
        Assert.True(AutoBackupSchedule.IsDue(Config(BackupFrequency.Weekly, now.AddDays(-7)), now));
        Assert.False(AutoBackupSchedule.IsDue(Config(BackupFrequency.Off, null), now));                 // désactivée
        Assert.False(AutoBackupSchedule.IsDue(new AutoBackupConfig { Frequency = BackupFrequency.Daily }, now)); // sans destination

        var failed = Config(BackupFrequency.Daily, now.AddDays(-3));
        failed.LastError = "hors connexion";
        failed.LastAttemptUtc = now.AddMinutes(-20);
        Assert.False(AutoBackupSchedule.IsDue(failed, now));                                             // on attend 1 h
        failed.LastAttemptUtc = now.AddMinutes(-61);
        Assert.True(AutoBackupSchedule.IsDue(failed, now));
    }

    [Fact]
    public async Task Runner_writes_a_restorable_backup_with_api_key_and_keeps_only_the_latest_files()
    {
        var db = Path.Combine(_dir, "data", "cryptofolio.db");
        var svc = new PortfolioService(() => new AppDbContext(db), new CoinMarketCapClient(new HttpClient()));
        svc.Initialize();
        await svc.SaveWalletAsync(new Wallet { Name = "Ledger" });

        var dest = Path.Combine(_dir, "Mon Drive", "CryptoFolio", "Sauvegardes");
        Directory.CreateDirectory(dest);
        for (var i = 1; i <= 4; i++) // anciennes sauvegardes auto + un fichier étranger à ne pas toucher
            await File.WriteAllTextAsync(Path.Combine(dest, $"{AutoBackupRunner.FilePrefix}2026-01-0{i}_1200{BackupService.Extension}"), "old");
        await File.WriteAllTextAsync(Path.Combine(dest, "export-manuel.cfbackup"), "manuel");

        var config = new AutoBackupConfig { Frequency = BackupFrequency.Daily, KeepCount = 3, DestinationKind = BackupDestinationKind.Folder, Destination = dest };
        var cfgFolder = Path.Combine(_dir, "data");
        var outcome = await AutoBackupRunner.RunAsync(config, new FolderBackupTarget(dest), db, "key-123", "motdepasse", cfgFolder);

        Assert.True(outcome.Success, outcome.Message);
        var autos = Directory.GetFiles(dest, AutoBackupRunner.FilePrefix + "*").Select(Path.GetFileName).Order().ToList();
        Assert.Equal(3, autos.Count);                                   // 4 anciennes + 1 nouvelle → 3 gardées
        Assert.DoesNotContain(autos, f => f!.Contains("2026-01-01") || f.Contains("2026-01-02"));
        Assert.True(File.Exists(Path.Combine(dest, "export-manuel.cfbackup")));

        var newest = Path.Combine(dest, autos[^1]!);
        var m = BackupService.ReadManifest(newest);
        Assert.Equal(1, m.Wallets);
        Assert.Equal("key-123", BackupService.DecryptApiKey(m, "motdepasse"));

        var saved = AutoBackupConfigStore.Load(cfgFolder);
        Assert.NotNull(saved.LastBackupUtc);
        Assert.Null(saved.LastError);
        Assert.False(AutoBackupSchedule.IsDue(saved, DateTime.UtcNow));
    }

    [Fact]
    public async Task Failure_is_recorded_and_no_api_key_without_password()
    {
        var db = Path.Combine(_dir, "d2", "cryptofolio.db");
        new PortfolioService(() => new AppDbContext(db), new CoinMarketCapClient(new HttpClient())).Initialize();
        var cfgFolder = Path.Combine(_dir, "d2");

        var ok = await AutoBackupRunner.RunAsync(
            new AutoBackupConfig { Frequency = BackupFrequency.Daily, DestinationKind = BackupDestinationKind.Folder, Destination = Path.Combine(_dir, "out") },
            new FolderBackupTarget(Path.Combine(_dir, "out")), db, apiKey: "key", password: null, cfgFolder);
        Assert.True(ok.Success);
        Assert.Contains("sans clé API", ok.Message);
        Assert.Null(BackupService.ReadManifest(Directory.GetFiles(Path.Combine(_dir, "out"))[0]).ApiKey);

        var fail = await AutoBackupRunner.RunAsync(
            new AutoBackupConfig { Frequency = BackupFrequency.Daily, DestinationKind = BackupDestinationKind.Folder, Destination = "x" },
            new FailingTarget(), db, null, null, cfgFolder);
        Assert.False(fail.Success);
        Assert.Equal("disque plein", AutoBackupConfigStore.Load(cfgFolder).LastError);
    }

    [Fact]
    public async Task Without_date_a_single_file_is_replaced_and_old_name_backups_are_still_rotated()
    {
        var db = Path.Combine(_dir, "data2", "cryptofolio.db");
        var svc = new PortfolioService(() => new AppDbContext(db), new CoinMarketCapClient(new HttpClient()));
        svc.Initialize();
        var dest = Path.Combine(_dir, "nodate"); Directory.CreateDirectory(dest);
        var cfg = Path.Combine(_dir, "data2");
        var config = new AutoBackupConfig { Frequency = BackupFrequency.Daily, DestinationKind = BackupDestinationKind.Folder, Destination = dest, DateInFileName = false };
        Assert.True((await AutoBackupRunner.RunAsync(config, new FolderBackupTarget(dest), db, null, null, cfg)).Success);
        Assert.True((await AutoBackupRunner.RunAsync(config, new FolderBackupTarget(dest), db, null, null, cfg)).Success);
        Assert.Equal([AutoBackupRunner.SingleFileName], Directory.GetFiles(dest).Select(Path.GetFileName));

        // Avec la date : les sauvegardes à l'ancien nom (cryptofolio-auto-…) comptent aussi dans la rotation.
        var dated = Path.Combine(_dir, "dated"); Directory.CreateDirectory(dated);
        for (var i = 1; i <= 3; i++) await File.WriteAllTextAsync(Path.Combine(dated, $"cryptofolio-auto-2026-01-0{i}_1200{BackupService.Extension}"), "old");
        var c2 = new AutoBackupConfig { Frequency = BackupFrequency.Daily, KeepCount = 2, DestinationKind = BackupDestinationKind.Folder, Destination = dated };
        Assert.True((await AutoBackupRunner.RunAsync(c2, new FolderBackupTarget(dated), db, null, null, cfg)).Success);
        Assert.Equal(2, Directory.GetFiles(dated).Length);
        Assert.Single(Directory.GetFiles(dated, AutoBackupRunner.FilePrefix + "*"));
    }

    [Theory]
    [InlineData("30", 30)]
    [InlineData(" 250 ", 250)]
    [InlineData("0", null)]
    [InlineData("abc", null)]
    [InlineData("100000", 9999)]
    public void Keep_count_is_free_but_bounded(string text, int? expected) => Assert.Equal(expected, AutoBackupRunner.ParseKeepCount(text));

    [Fact]
    public void Default_keep_count_is_30() => Assert.Equal(30, new AutoBackupConfig().KeepCount);

    [Fact]
    public async Task Single_file_gets_latest_and_dated_copies_are_kept_apart()
    {
        var db = Path.Combine(_dir, "data3", "cryptofolio.db");
        new PortfolioService(() => new AppDbContext(db), new CoinMarketCapClient(new HttpClient())).Initialize();
        var drive = Path.Combine(_dir, "drive"); var local = Path.Combine(_dir, "local");
        Directory.CreateDirectory(local);
        for (var i = 1; i <= 3; i++) await File.WriteAllTextAsync(Path.Combine(local, $"{AutoBackupRunner.FilePrefix}2026-01-0{i}_1200{BackupService.Extension}"), "old");
        var config = new AutoBackupConfig { Frequency = BackupFrequency.Daily, KeepCount = 2, DestinationKind = BackupDestinationKind.SingleFile, Destination = drive };
        var ok = await AutoBackupRunner.RunAsync(config, new FolderBackupTarget(drive), db, null, null, Path.Combine(_dir, "data3"), datedCopies: new FolderBackupTarget(local));
        Assert.True(ok.Success, ok.Message);
        Assert.StartsWith(AutoBackupRunner.FilePrefix, Path.GetFileName(Assert.Single(Directory.GetFiles(drive))));   // nom daté
        Assert.Equal(2, Directory.GetFiles(local).Length);                                   // 3 anciennes + 1 nouvelle → 2 gardées
        Assert.DoesNotContain(Directory.GetFiles(local), f => f.Contains("2026-01-01") || f.Contains("2026-01-02"));

        config.DateInFileName = false;                                                     // sans horodatage : pas de copie datée
        await AutoBackupRunner.RunAsync(config, new FolderBackupTarget(drive), db, null, null, Path.Combine(_dir, "data3"), datedCopies: new FolderBackupTarget(local));
        Assert.Equal(2, Directory.GetFiles(local).Length);
    }
    private sealed class FailingTarget : IBackupTarget
    {
        public Task SaveAsync(string sourceFile, string fileName, CancellationToken ct = default) => throw new IOException("disque plein");
        public Task PruneAsync(int keep, CancellationToken ct = default) => Task.CompletedTask;
    
}
}

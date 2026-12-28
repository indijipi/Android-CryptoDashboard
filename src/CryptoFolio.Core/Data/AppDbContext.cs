using CryptoFolio.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace CryptoFolio.Core.Data;

public class AppDbContext : DbContext
{
    /// <summary>%LOCALAPPDATA%\CryptoFolio, ou le dossier indiqué par la variable d'environnement CRYPTOFOLIO_DATA (tests).</summary>
    public static string DefaultDataFolder =>
        Environment.GetEnvironmentVariable("CRYPTOFOLIO_DATA") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CryptoFolio");

    public static string DefaultDbPath => Path.Combine(DefaultDataFolder, "cryptofolio.db");

    private readonly string _connectionString;

    public AppDbContext(string? dbPath = null)
    {
        var path = dbPath ?? DefaultDbPath;
        if (path != ":memory:")
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _connectionString = $"Data Source={path}";
    }

    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<PortfolioSnapshot> Snapshots => Set<PortfolioSnapshot>();
    public DbSet<AppSetting> Settings => Set<AppSetting>();
    public DbSet<SellTarget> SellTargets => Set<SellTarget>();
    public DbSet<PriceAlert> PriceAlerts => Set<PriceAlert>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlite(_connectionString);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Asset>().HasIndex(a => a.Symbol);
        b.Entity<Asset>().HasIndex(a => a.CmcId).IsUnique();
        b.Entity<Wallet>().HasIndex(w => w.Name).IsUnique();
        b.Entity<AppSetting>().HasKey(s => s.Key);
        b.Entity<PortfolioSnapshot>().HasIndex(s => s.TimestampUtc);

        b.Entity<Transaction>().HasOne(t => t.Wallet).WithMany().HasForeignKey(t => t.WalletId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Transaction>().HasOne(t => t.ToWallet).WithMany().HasForeignKey(t => t.ToWalletId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Transaction>().HasOne(t => t.AssetIn).WithMany().HasForeignKey(t => t.AssetInId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Transaction>().HasOne(t => t.AssetOut).WithMany().HasForeignKey(t => t.AssetOutId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Transaction>().HasIndex(t => t.Date);
        b.Entity<Transaction>().Ignore(t => t.InvestedEur);
        b.Entity<SellTarget>().HasOne(s => s.Asset).WithMany().HasForeignKey(s => s.AssetId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<SellTarget>().HasIndex(s => s.AssetId);
        b.Entity<PriceAlert>().HasOne(s => s.Asset).WithMany().HasForeignKey(s => s.AssetId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<PriceAlert>().HasIndex(s => s.AssetId);
        b.Entity<Transaction>().HasIndex(t => t.ImportKey);
        b.Entity<Asset>().Ignore(a => a.IsTracked);
    }

    /// <summary>
    /// Crée la base si besoin et ajoute les colonnes apparues dans les versions suivantes
    /// (EnsureCreated ne modifie pas une base existante).
    /// </summary>
    public void EnsureSchema()
    {
        Database.EnsureCreated();
        var conn = Database.GetDbConnection();
        conn.Open();
        try
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(Transactions);";
                using var r = cmd.ExecuteReader();
                while (r.Read()) columns.Add(r.GetString(1));
            }
            if (!columns.Contains(nameof(Transaction.EurUsdRate)))
            {
                using var alter = conn.CreateCommand();
                alter.CommandText = "ALTER TABLE Transactions ADD COLUMN EurUsdRate TEXT NULL;";
                alter.ExecuteNonQuery();
                SchemaUpgraded = true;
            }

            // Version 1.3 : paliers de vente. Les prix cibles existants deviennent un palier « 100 % ».
            bool hasSellTargets;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'SellTargets';";
                hasSellTargets = Convert.ToInt64(cmd.ExecuteScalar()) > 0;
            }
            if (!hasSellTargets)
            {
                using var create = conn.CreateCommand();
                create.CommandText = """
                    CREATE TABLE "SellTargets" (
                        "Id" INTEGER NOT NULL CONSTRAINT "PK_SellTargets" PRIMARY KEY AUTOINCREMENT,
                        "AssetId" INTEGER NOT NULL,
                        "PriceUsd" TEXT NOT NULL,
                        "Percent" TEXT NOT NULL,
                        CONSTRAINT "FK_SellTargets_Assets_AssetId" FOREIGN KEY ("AssetId") REFERENCES "Assets" ("Id") ON DELETE CASCADE);
                    CREATE INDEX "IX_SellTargets_AssetId" ON "SellTargets" ("AssetId");
                    INSERT INTO "SellTargets" ("AssetId", "PriceUsd", "Percent")
                        SELECT "Id", "TargetPriceUsd", '100.0' FROM "Assets" WHERE "TargetPriceUsd" IS NOT NULL;
                    """;
                create.ExecuteNonQuery();
            }

            // Version 1.5 : cours sans clé (CoinGecko), import CSV (anti-doublons), alertes de prix.
            AddColumnIfMissing(conn, "Assets", nameof(Asset.CoinGeckoId), "TEXT NULL");
            AddColumnIfMissing(conn, "Transactions", nameof(Transaction.ImportKey), "TEXT NULL");
            AddColumnIfMissing(conn, "SellTargets", nameof(SellTarget.AlertedUtc), "TEXT NULL");
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = """
                    CREATE TABLE IF NOT EXISTS "PriceAlerts" (
                        "Id" INTEGER NOT NULL CONSTRAINT "PK_PriceAlerts" PRIMARY KEY AUTOINCREMENT,
                        "AssetId" INTEGER NOT NULL,
                        "Above" INTEGER NOT NULL,
                        "PriceUsd" TEXT NOT NULL,
                        "Enabled" INTEGER NOT NULL,
                        "CreatedUtc" TEXT NOT NULL,
                        "TriggeredUtc" TEXT NULL,
                        CONSTRAINT "FK_PriceAlerts_Assets_AssetId" FOREIGN KEY ("AssetId") REFERENCES "Assets" ("Id") ON DELETE CASCADE);
                    CREATE INDEX IF NOT EXISTS "IX_PriceAlerts_AssetId" ON "PriceAlerts" ("AssetId");
                    CREATE INDEX IF NOT EXISTS "IX_Transactions_ImportKey" ON "Transactions" ("ImportKey");
                    """;
                cmd.ExecuteNonQuery();
            }
            // Version 1.5.1 : répétition des alertes.
            AddColumnIfMissing(conn, "PriceAlerts", nameof(PriceAlert.Repeat), "INTEGER NOT NULL DEFAULT 1");
            AddColumnIfMissing(conn, "PriceAlerts", nameof(PriceAlert.TriggerCount), "INTEGER NOT NULL DEFAULT 0");
        }
        finally
        {
            conn.Close();
        }
    }

    private static void AddColumnIfMissing(System.Data.Common.DbConnection conn, string table, string column, string type)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = $"PRAGMA table_info({table});";
            using var r = cmd.ExecuteReader();
            while (r.Read()) columns.Add(r.GetString(1));
        }
        if (columns.Contains(column)) return;
        using var alter = conn.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {type};";
        alter.ExecuteNonQuery();
    }

    /// <summary>Vrai si <see cref="EnsureSchema"/> vient d'ajouter la colonne EurUsdRate.</summary>
    public bool SchemaUpgraded { get; private set; }
}

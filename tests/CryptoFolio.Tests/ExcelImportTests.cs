using CryptoFolio.Core.Data;
using CryptoFolio.Core.Import;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.Tests;

/// <summary>
/// Test d'intégration sur un vrai classeur : définir la variable d'environnement
/// CRYPTOFOLIO_XLSM avec le chemin du fichier CryptosMacros.xlsm. Sans elle, le test ne fait rien.
/// </summary>
public class ExcelImportTests
{
    [Fact]
    public async Task Imports_real_workbook_when_available()
    {
        var path = Environment.GetEnvironmentVariable("CRYPTOFOLIO_XLSM");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

        var preview = ExcelImporter.Read(path);
        Assert.NotEmpty(preview.Positions);
        Assert.Contains(preview.Coins, c => c.Symbol == "BTC" && c.CmcId == 1);

        var dbPath = Path.Combine(Path.GetTempPath(), $"cryptofolio-test-{Guid.NewGuid():N}.db");
        try
        {
            Func<AppDbContext> factory = () => new AppDbContext(dbPath);
            var service = new PortfolioService(factory, new CoinMarketCapClient(new HttpClient()));
            service.Initialize();
            var result = await ExcelImporter.ApplyAsync(preview, factory);
            await service.LoadAsync();

            Assert.Equal(preview.Positions.Count, result.TransactionsCreated);
            Assert.NotNull(preview.TotalInvestedEur);                 // WALLET!B3
            Assert.Equal(preview.TotalInvestedEur, service.TotalInvestedEur);           // les achats importés n'ont pas de taux : pas de double comptage
            Assert.Equal(0, service.BuysWithoutEurRate);
            Assert.True(await ExcelImporter.AlreadyImportedAsync(factory));

            // Mêmes totaux que la feuille WALLET (investissement et valeur, aux cours enregistrés dans l'Excel).
            var invested = preview.Positions.Sum(p => p.InvestUsd);
            Assert.Equal(invested, service.Result.TotalCostBasisUsd);
            foreach (var line in service.Result.Open)
                Console.WriteLine($"{line.Asset.Symbol,-6} {line.Units,16:0.########} PRU {line.AvgPriceUsd,12:0.####} valeur {line.ValueUsd,10:0.00} cmc={line.Asset.CmcId}");
            Console.WriteLine($"TOTAL investi {service.Result.TotalCostBasisUsd:0.00} valeur {service.Result.TotalValueUsd:0.00} wallets {service.Wallets.Count}");
            foreach (var w in preview.Warnings) Console.WriteLine("WARN " + w);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }
}

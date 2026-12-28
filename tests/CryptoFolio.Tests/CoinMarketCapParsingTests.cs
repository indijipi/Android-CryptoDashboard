using System.Text.Json;
using CryptoFolio.Core.Market;

namespace CryptoFolio.Tests;

public class CoinMarketCapParsingTests
{
    [Fact]
    public void Parses_quotes_latest_response()
    {
        const string json = """
        {
          "status": { "error_code": 0 },
          "data": {
            "1": { "id": 1, "name": "Bitcoin", "symbol": "BTC", "cmc_rank": 1,
                   "quote": { "USD": { "price": 63609.642224059251, "percent_change_24h": -1.5, "percent_change_7d": 3.2, "last_updated": "2026-11-19T08:00:00.000Z" } } },
            "33251": { "id": 33251, "name": "World Liberty Financial", "symbol": "WLFI", "cmc_rank": 45,
                   "quote": { "USD": { "price": 0.045741647589136757, "percent_change_24h": null } } },
            "999": { "id": 999, "name": "No price", "symbol": "NOP", "quote": { "USD": { "price": null } } }
          }
        }
        """;
        using var doc = JsonDocument.Parse(json);
        var quotes = CoinMarketCapClient.ParseQuotes(doc.RootElement);

        Assert.Equal(2, quotes.Count);
        var btc = quotes.Single(q => q.Id == 1);
        Assert.Equal("BTC", btc.Symbol);
        Assert.Equal(63609.642224059251m, btc.PriceUsd);
        Assert.Equal(-1.5, btc.Change24h);
        Assert.Equal(new DateTime(2026, 11, 19, 8, 0, 0, DateTimeKind.Utc), btc.LastUpdatedUtc);
        var wlfi = quotes.Single(q => q.Id == 33251);
        Assert.Equal(45, wlfi.Rank);
        Assert.Null(wlfi.Change24h);
    }

    [Fact]
    public void Parses_map_response()
    {
        const string json = """{ "data": [ { "id": 1027, "name": "Ethereum", "symbol": "ETH", "rank": 2 }, { "id": 5426, "name": "Solana", "symbol": "SOL", "rank": 7 } ] }""";
        using var doc = JsonDocument.Parse(json);
        var map = CoinMarketCapClient.ParseMap(doc.RootElement);
        Assert.Equal([1027, 5426], map.Select(m => m.Id));
        Assert.Equal(7, map[1].Rank);
    }
}

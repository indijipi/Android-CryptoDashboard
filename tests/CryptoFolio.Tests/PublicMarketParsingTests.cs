using System.Text.Json;
using CryptoFolio.Core.Market;
using Xunit;

namespace CryptoFolio.Tests;

public class PublicMarketParsingTests
{
    [Fact]
    public void Parses_coins_with_missing_fields()
    {
        const string json = """
            [
              {"id":"bitcoin","symbol":"btc","name":"Bitcoin","image":"https://x/btc.png","current_price":57120,"market_cap":1148937144318,
               "market_cap_rank":1,"total_volume":28879108114,"high_24h":58315,"low_24h":56549,
               "price_change_percentage_1h_in_currency":0.1444,"price_change_percentage_24h_in_currency":-0.05185,
               "price_change_percentage_7d_in_currency":-12.5638,"ath":107662,"ath_change_percentage":-46.9452,
               "sparkline_in_7d":{"price":[1.0,2.5,3.0]}},
              {"id":"newcoin","symbol":"new","name":"New","current_price":null,"market_cap_rank":null}
            ]
            """;
        using var doc = JsonDocument.Parse(json);
        var coins = PublicMarketClient.ParseCoins(doc.RootElement);

        Assert.Equal(2, coins.Count);
        Assert.Equal("BTC", coins[0].Symbol);
        Assert.Equal(57120m, coins[0].Price);
        Assert.Equal(1, coins[0].Rank);
        Assert.Equal(-12.5638, coins[0].Change7d!.Value, 6);
        Assert.Equal(3, coins[0].Sparkline7d.Count);
        Assert.Null(coins[1].Price);
        Assert.Null(coins[1].Rank);
        Assert.Empty(coins[1].Sparkline7d);
    }

    [Fact]
    public void Parses_global_in_requested_currency()
    {
        const string json = """
            {"data":{"active_cryptocurrencies":21366,"total_market_cap":{"usd":2167000000000,"eur":1973881699350.03},
             "total_volume":{"eur":66058115253.8},"market_cap_percentage":{"btc":58.03,"eth":10.0},
             "market_cap_change_percentage_24h_usd":-3.14}}
            """;
        using var doc = JsonDocument.Parse(json);
        var g = PublicMarketClient.ParseGlobal(doc.RootElement, "eur");

        Assert.Equal(1973881699350.03m, g.TotalMarketCap);
        Assert.Equal(58.03, g.BtcDominance!.Value, 6);
        Assert.Equal(21366, g.ActiveCoins);
        Assert.Equal("Peur extrême", PublicMarketClient.TranslateFearGreed(10));
    }
}

public class CoinMarketCapMarketParsingTests
{
    [Fact]
    public void Parses_listings_in_requested_currency()
    {
        const string json = """
            {"data":[{"id":1,"name":"Bitcoin","symbol":"BTC","cmc_rank":1,"circulating_supply":19900000,"total_supply":19900000,"max_supply":21000000,
              "quote":{"EUR":{"price":57000.5,"volume_24h":25000000000,"percent_change_1h":0.1,"percent_change_24h":-1.5,"percent_change_7d":-8.2,
              "percent_change_30d":-20.1,"percent_change_90d":-30,"market_cap":1134000000000,"fully_diluted_market_cap":1197000000000}}}]}
            """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var c = CryptoFolio.Core.Market.CoinMarketCapClient.ParseListings(doc.RootElement, "EUR").Single();
        Assert.Equal("1", c.Id);
        Assert.Equal(57000.5m, c.Price);
        Assert.Equal(-20.1, c.Change30d!.Value, 6);
        Assert.Equal(21000000m, c.MaxSupply);
        Assert.Contains("/64x64/1.png", c.ImageUrl);
    }

    [Fact]
    public void Parses_info_links_and_cleans_description()
    {
        const string json = """
            {"data":{"1027":{"id":1027,"slug":"ethereum","category":"coin","description":"Ethereum <a href=\"x\">(ETH)</a> is a &quot;platform&quot;.",
              "tag-names":["Smart Contracts","PoS"],"date_launched":"2015-07-30T00:00:00.000Z",
              "urls":{"website":["https://ethereum.org/"],"explorer":["https://etherscan.io/"],"technical_doc":[],"twitter":[],"reddit":["https://reddit.com/r/ethereum"]}}}}
            """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var d = CryptoFolio.Core.Market.CoinMarketCapClient.ParseInfo(doc.RootElement, 1027, null);
        Assert.Equal("Ethereum (ETH) is a \"platform\".", d.Description);
        Assert.Contains(d.Links, l => l.Label == "Site officiel" && l.Url == "https://ethereum.org/");
        Assert.Contains(d.Links, l => l.Label == "Page CoinMarketCap");
        Assert.Equal(2015, d.Since!.Value.Year);
        Assert.Contains("Smart Contracts", d.Categories);
    }
}

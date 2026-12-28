using CryptoFolio.Core.Import;
using CryptoFolio.Core.Market;
using CryptoFolio.Core.Models;
using Xunit;

namespace CryptoFolio.Tests;

public class CsvImportTests
{
    /// <summary>Cours fixes : 1 EUR = 1,10 $, BTC = 50 000 $, ETH = 2 500 $, BNB = 500 $.</summary>
    private sealed class FakeRates : IHistoricalRates
    {
        public Task<decimal?> UsdPerUnitAsync(string symbol, DateTime dateUtc, CancellationToken ct = default) =>
            Task.FromResult<decimal?>(symbol.ToUpperInvariant() switch
            {
                "USD" or "USDT" or "USDC" => 1m, "EUR" => 1.10m, "BTC" => 50000m, "ETH" => 2500m, "BNB" => 500m, "DOT" => 5m,
                _ => null,
            });
    }

    [Fact]
    public async Task Binance_ledger_groups_trades_and_rewards()
    {
        const string csv = """
            User_ID,UTC_Time,Account,Operation,Coin,Change,Remark
            1,2024-03-01 10:00:00,Spot,Deposit,EUR,1000,
            1,2024-03-01 10:05:00,Spot,Transaction Spend,EUR,-500,
            1,2024-03-01 10:05:00,Spot,Transaction Buy,BTC,0.01,
            1,2024-03-01 10:05:00,Spot,Transaction Fee,BTC,-0.00001,
            1,2024-03-02 09:00:00,Spot,Transaction Spend,USDT,-250,
            1,2024-03-02 09:00:00,Spot,Transaction Buy,ETH,0.1,
            1,2024-03-02 09:00:00,Spot,Transaction Fee,BNB,-0.001,
            1,2024-03-03 00:00:00,Earn,Simple Earn Flexible Interest,LDBTC,0.0001,
            1,2024-03-04 00:00:00,Spot,Withdraw,BTC,-0.005,
            """;
        var p = await CsvImport.PreviewAsync(csv, new FakeRates());
        Assert.Equal(CsvFormat.BinanceLedger, p.Format);
        Assert.Equal(3, p.Operations.Count);
        Assert.Equal(2, p.IgnoredTransfers);

        var buy = p.Operations[0];
        Assert.Equal(TxKind.Buy, buy.Kind);
        Assert.Equal("BTC", buy.InSym);
        Assert.Equal(0.00999m, buy.QtyIn);          // frais en BTC déduits de la quantité
        Assert.Equal(550m, buy.ValueUsd);            // 500 € × 1,10
        Assert.Equal(1.10m, buy.EurUsdRate);

        var swap = p.Operations[1];
        Assert.Equal(TxKind.Swap, swap.Kind);
        Assert.Equal("USDT", swap.OutSym);
        Assert.Equal(250m, swap.ValueUsd);
        Assert.Equal(0.5m, swap.FeeUsd);             // 0,001 BNB × 500 $

        Assert.Equal(TxKind.Staking, p.Operations[2].Kind);
        Assert.Equal("BTC", p.Operations[2].InSym);
    }

    [Fact]
    public async Task Coinbase_with_preamble_and_convert()
    {
        const string csv = """
            Transactions
            User,Jean,abc
            ID,Timestamp,Transaction Type,Asset,Quantity Transacted,Price Currency,Price at Transaction,Subtotal,Total (inclusive of fees and/or spread),Fees and/or Spread,Notes
            a1,2024-01-05 12:00:00 UTC,Buy,BTC,0.02,EUR,€40000.00,€800.00,€812.00,€12.00,Bought 0.02 BTC for €812.00 EUR
            a2,2024-02-05 12:00:00 UTC,Convert,ETH,1,EUR,€2300.00,"€2,300.00","€2,300.00",€0.00,Converted 1 ETH to 0.05 BTC
            a3,2024-02-06 12:00:00 UTC,Staking Income,ETH,0.01,EUR,€2300.00,€23.00,€23.00,€0.00,
            a4,2024-02-07 12:00:00 UTC,Send,BTC,-0.01,EUR,€40000.00,€400.00,€400.00,€0.00,
            a5,2024-03-01 12:00:00 UTC,Sell,BTC,0.01,EUR,€50000.00,€500.00,€495.00,€5.00,Sold 0.01 BTC for €495.00 EUR
            """;
        var p = await CsvImport.PreviewAsync(csv, new FakeRates());
        Assert.Equal(CsvFormat.Coinbase, p.Format);
        Assert.Equal(4, p.Operations.Count);
        Assert.Equal(1, p.IgnoredTransfers);
        Assert.Equal((TxKind.Buy, 880m, 13.2m), (p.Operations[0].Kind, p.Operations[0].ValueUsd, p.Operations[0].FeeUsd));
        var swap = p.Operations[1];
        Assert.Equal((TxKind.Swap, "ETH", 1m, "BTC", 0.05m, 2530m), (swap.Kind, swap.OutSym, swap.QtyOut, swap.InSym, swap.QtyIn, swap.ValueUsd));
        Assert.Equal(TxKind.Staking, p.Operations[2].Kind);
        Assert.Equal((TxKind.Sell, 550m, 5.5m), (p.Operations[3].Kind, p.Operations[3].ValueUsd, p.Operations[3].FeeUsd));
    }

    [Fact]
    public async Task Kraken_ledger_pairs_by_refid()
    {
        const string csv = """
            "txid","refid","time","type","subtype","aclass","asset","wallet","amount","fee","balance"
            "L1","R1","2024-04-01 08:00:00","deposit","","currency","ZEUR","spot / main",1000.0000,0.0000,1000.0000
            "L2","T1","2024-04-02 08:00:00","trade","","currency","ZEUR","spot / main",-500.0000,1.3000,498.7000
            "L3","T1","2024-04-02 08:00:00","trade","","currency","XXBT","spot / main",0.0100000000,0.0000000000,0.0100000000
            "L4","S1","2024-04-03 08:00:00","staking","","currency","DOT.S","spot / main",0.5,0,0.5
            """;
        var p = await CsvImport.PreviewAsync(csv, new FakeRates());
        Assert.Equal(CsvFormat.Kraken, p.Format);
        Assert.Equal(2, p.Operations.Count);
        var buy = p.Operations[0];
        Assert.Equal((TxKind.Buy, "BTC", 0.01m, 550m, 1.43m), (buy.Kind, buy.InSym, buy.QtyIn, buy.ValueUsd, buy.FeeUsd));
        Assert.Equal((TxKind.Staking, "DOT"), (p.Operations[1].Kind, p.Operations[1].InSym));
    }

    [Fact]
    public async Task Bitpanda_buy_and_reward_skips_stocks()
    {
        const string csv = """
            Disclaimer: All data is without guarantee
            UserId: 123
            "Transaction ID",Timestamp,"Transaction Type",In/Out,"Amount Fiat",Fiat,"Amount Asset",Asset,"Asset market price","Asset market price currency","Asset class","Product ID",Fee,"Fee asset",Spread,"Spread Currency","Tax Fiat"
            t1,2024-05-01T10:00:00+02:00,buy,outgoing,200.00,EUR,0.08,ETH,2500.00,EUR,Cryptocurrency,5,0.00,EUR,1.00,EUR,0.00
            t2,2024-05-02T10:00:00+02:00,transfer,incoming,2.50,EUR,0.001,ETH,2500.00,EUR,Cryptocurrency,5,-,-,-,-,0.00
            t3,2024-05-03T10:00:00+02:00,buy,outgoing,100.00,EUR,1,AAPL,100.00,EUR,Stock (derivative),9,0.00,EUR,0.00,EUR,0.00
            """;
        var p = await CsvImport.PreviewAsync(csv, new FakeRates());
        Assert.Equal(CsvFormat.Bitpanda, p.Format);
        Assert.Equal(2, p.Operations.Count);
        Assert.Equal((TxKind.Buy, 220m), (p.Operations[0].Kind, p.Operations[0].ValueUsd));
        Assert.Equal(TxKind.Reward, p.Operations[1].Kind);
        Assert.Equal(new DateTime(2024, 5, 1, 8, 0, 0), p.Operations[0].Date);
    }

    [Fact]
    public async Task Generic_format_and_french_numbers()
    {
        const string csv = """
            date;type;received_asset;received_qty;sent_asset;sent_qty;value;value_currency;fee;fee_currency;note
            15/01/2024;buy;BTC;0,005;EUR;250;250;EUR;1,5;EUR;achat test
            """;
        var p = await CsvImport.PreviewAsync(csv, new FakeRates());
        Assert.Equal(CsvFormat.Generic, p.Format);
        var o = Assert.Single(p.Operations);
        Assert.Equal((TxKind.Buy, 0.005m, 275m, 1.65m), (o.Kind, o.QtyIn, o.ValueUsd, o.FeeUsd));
    }

    [Fact]
    public void Unknown_format_explains_supported_exports()
    {
        var ex = Assert.ThrowsAsync<FormatException>(() => CsvImport.PreviewAsync("a,b,c\n1,2,3", new FakeRates()));
        Assert.Contains("Binance", ex.Result.Message);
    }

    [Theory]
    [InlineData("€1,234.56", 1234.56)]
    [InlineData("1 234,56", 1234.56)]
    [InlineData("-0.5", -0.5)]
    [InlineData("0,005", 0.005)]
    [InlineData("1,000", 1000)]
    [InlineData("1.2E-5", 0.000012)]
    public void Parses_numbers(string s, double expected) => Assert.Equal((decimal)expected, CsvImport.Num(s));

    [Theory]
    [InlineData("XXBT", "BTC")]
    [InlineData("ZEUR", "EUR")]
    [InlineData("ETH2.S", "ETH")]
    [InlineData("DOT.S", "DOT")]
    [InlineData("LDBTC", "BTC")]
    [InlineData("SOL", "SOL")]
    public void Normalizes_symbols(string s, string expected) => Assert.Equal(expected, CsvImport.NormSym(s));
}

public class CoinGeckoPortfolioTests
{
    [Fact]
    public void Picks_main_coin_for_ambiguous_symbol()
    {
        MarketCoin Coin(string id, string name, int? rank) => new(id, "ETH", name, rank, null, 1, 1, 1, null, null, null, null, null, null, null, []);
        var pick = PublicMarketClient.PickMatch("ETH", null, [Coin("fake-eth", "Fake Ethereum", 3000), Coin("ethereum", "Ethereum", 2), Coin("x", "X", null)]);
        Assert.Equal("ethereum", pick!.Id);
        var byName = PublicMarketClient.PickMatch("eth", "Fake Ethereum", [Coin("fake-eth", "Fake Ethereum", 3000), Coin("ethereum", "Ethereum", 2)]);
        Assert.Equal("fake-eth", byName!.Id);
    }

    [Fact]
    public void Parses_search_and_btc_eur()
    {
        using var s = System.Text.Json.JsonDocument.Parse("""{"coins":[{"id":"solana","name":"Solana","symbol":"SOL","market_cap_rank":5,"large":"https://x/sol.png"}]}""");
        var c = Assert.Single(PublicMarketClient.ParseSearch(s.RootElement));
        Assert.Equal(("solana", "SOL", 5, 0), (c.GeckoId, c.Symbol, c.Rank, c.Id));

        using var b = System.Text.Json.JsonDocument.Parse("""{"bitcoin":{"usd":110000,"eur":100000}}""");
        var (btc, eur) = PublicMarketClient.ParseBtcAndEur(b.RootElement);
        Assert.Equal(110000m, btc);
        Assert.Equal(1.1m, eur);
    }
}

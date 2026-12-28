using System.Reflection;
using System.Text.RegularExpressions;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Market;

namespace CryptoFolio.Tests;

[Collection("Loc")]
public class LocalizationTests
{
    [Fact]
    public void English_translates_core_texts_and_formats()
    {
        try
        {
            Loc.SetLanguage(Loc.English);
            Assert.Equal("Extreme fear", PublicMarketClient.TranslateFearGreed(10));
            Assert.Equal("Greed", PublicMarketClient.TranslateFearGreed(70));
            Assert.Equal("Current price: 1,234.5", Loc.F("Cours actuel : {0}", 1234.5m.ToString("N1", Loc.Culture)));
            Assert.Equal("Sell tier reached: BTC", Loc.F("Palier de vente atteint : {0}", "BTC"));
            Assert.Equal("texte sans traduction", Loc.T("texte sans traduction"));
        }
        finally
        {
            Loc.SetLanguage(Loc.French);
        }
        Assert.Equal("Peur extrême", PublicMarketClient.TranslateFearGreed(10));
        Assert.Equal("Cours actuel : 12", Loc.F("Cours actuel : {0}", 12));
    }

    [Fact]
    public void Core_translations_are_complete_and_keep_placeholders()
    {
        var table = (Dictionary<string, string>)typeof(Loc).Assembly
            .GetType("CryptoFolio.Core.Localization.CoreStrings")!
            .GetField("En", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
        Assert.NotEmpty(table);
        static string Holes(string s) =>
            string.Join(",", Regex.Matches(s, @"\{(\d+)").Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x));
        foreach (var (fr, en) in table)
        {
            Assert.False(string.IsNullOrWhiteSpace(en), $"Traduction vide : {fr}");
            Assert.True(Holes(fr) == Holes(en), $"Paramètres différents : {fr}");
            Assert.True(Loc.Has(fr));
        }
    }
}

using System.Text.Json;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.Mobile.Services;

/// <summary>
/// Données affichées par le widget d'écran d'accueil (valeur du portefeuille, variation 24 h, heure de mise à jour).
/// Écrites par l'application et par la tâche d'arrière-plan dans un petit fichier JSON, lues par le widget.
/// Sans effet hors Android.
/// </summary>
public static class WidgetData
{
    public sealed record State(decimal ValueUsd, decimal? EurUsd, double? Change24hPct, DateTime UpdatedUtc, bool IsEur);

    private static readonly object Gate = new();

    private static string FilePath => Path.Combine(FileSystem.AppDataDirectory, "widget.json");

    /// <summary>Enregistre les données du widget. <paramref name="change24hPct"/> est en pourcentage (1,5 = +1,5 %).</summary>
    public static void Save(decimal valueUsd, decimal? eurUsd, double? change24hPct, DateTime updatedUtc, bool isEur)
    {
#if ANDROID
        try
        {
            var json = JsonSerializer.Serialize(new State(valueUsd, eurUsd, change24hPct, updatedUtc, isEur));
            lock (Gate)
            {
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json);
                File.Move(tmp, FilePath, true);
            }
        }
        catch (Exception) { /* le widget garde ses dernières données */ }
#endif
    }

    /// <summary>Enregistre les données du widget à partir de l'état du portefeuille (rien si la base est vide).</summary>
    public static void SaveFrom(PortfolioService service, bool isEur)
    {
        try
        {
            if (service.Transactions.Count == 0) return;
            var updated = service.LastRefreshUtc ?? DateTime.UtcNow;
            Save(service.Result.TotalValueUsd, service.EurUsd, Change24h(service.Snapshots), updated, isEur);
        }
        catch (Exception) { }
    }

    /// <summary>
    /// Variation (en %) entre le dernier point d'historique et celui le plus proche de 24 h plus tôt
    /// (à 6 h près) ; null si l'historique ne le permet pas.
    /// </summary>
    public static double? Change24h(IReadOnlyList<PortfolioSnapshot> snapshots)
    {
        if (snapshots.Count < 2) return null;
        var last = snapshots[^1];
        if (last.ValueUsd <= 0) return null;
        var target = last.TimestampUtc.AddHours(-24);
        PortfolioSnapshot? best = null;
        var bestGap = TimeSpan.MaxValue;
        for (var i = 0; i < snapshots.Count - 1; i++)
        {
            var s = snapshots[i];
            if (s.ValueUsd <= 0) continue;
            var gap = (s.TimestampUtc - target).Duration();
            if (gap < bestGap) { bestGap = gap; best = s; }
        }
        if (best is null || bestGap > TimeSpan.FromHours(6)) return null;
        return (double)((last.ValueUsd / best.ValueUsd - 1) * 100);
    }

    public static State? Load()
    {
        try
        {
            lock (Gate)
                return File.Exists(FilePath) ? JsonSerializer.Deserialize<State>(File.ReadAllText(FilePath)) : null;
        }
        catch (Exception) { return null; }
    }

    /// <summary>Redessine tous les widgets posés sur l'écran d'accueil. Ne lève jamais d'exception.</summary>
    public static void UpdateWidgets()
    {
#if ANDROID
        try { Platforms.Android.PortfolioWidget.UpdateAll(global::Android.App.Application.Context); }
        catch (Exception) { }
#endif
    }
}

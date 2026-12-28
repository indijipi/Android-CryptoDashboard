using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Portfolio;
#if ANDROID
using Android.App;
using Android.Content;
using AndroidX.Core.App;
// Les liaisons AndroidX annotent leurs méthodes « fluides » comme pouvant renvoyer null (jamais le cas en pratique).
#pragma warning disable CS8602
#endif

namespace CryptoFolio.Mobile.Services;

/// <summary>
/// Notifications Android (canal « Alertes de prix ») : alertes de cours et paliers de vente atteints.
/// Utilisable depuis l'application comme depuis la tâche d'arrière-plan. Sans effet hors Android.
/// </summary>
public static class Notifier
{
    public const string ChannelId = "alerts";
    private const string AskedKey = "notif_permission_asked";

    /// <summary>
    /// Vérifie (et demande si besoin, Android 13+) l'autorisation d'afficher des notifications.
    /// Ne lève jamais d'exception : renvoie false si les notifications sont impossibles.
    /// </summary>
    public static async Task<bool> EnsurePermissionAsync()
    {
#if ANDROID
        try
        {
            EnsureChannel(global::Android.App.Application.Context);
            if (!OperatingSystem.IsAndroidVersionAtLeast(33))
                return NotificationManagerCompat.From(global::Android.App.Application.Context).AreNotificationsEnabled();
            var status = await MainThread.InvokeOnMainThreadAsync(() => Permissions.CheckStatusAsync<Permissions.PostNotifications>());
            if (status != PermissionStatus.Granted)
                status = await MainThread.InvokeOnMainThreadAsync(() => Permissions.RequestAsync<Permissions.PostNotifications>());
            return status == PermissionStatus.Granted;
        }
        catch (Exception)
        {
            return false;
        }
#else
        await Task.CompletedTask;
        return false;
#endif
    }

    /// <summary>Demande l'autorisation une seule fois (premier lancement), sans bloquer l'appelant.</summary>
    public static void RequestOnce()
    {
#if ANDROID
        try
        {
            if (Preferences.Default.Get(AskedKey, false)) return;
            Preferences.Default.Set(AskedKey, true);
            _ = EnsurePermissionAsync();
        }
        catch (Exception) { }
#endif
    }

    /// <summary>Une notification par alerte atteinte.</summary>
    public static void ShowAlerts(IEnumerable<AlertHit> hits)
    {
        foreach (var h in hits) Show(h.Title, h.Message, h.AlertId is { } a ? 500 + a : StableId(h.Title), h.AlertId);
    }

    /// <summary>
    /// Affiche une notification (un même <paramref name="id"/> remplace la précédente). Avec <paramref name="alertId"/>,
    /// elle porte un bouton « Supprimer l'alerte ». Ne lève jamais d'exception.
    /// </summary>
    public static void Show(string title, string message, int id, int? alertId = null)
    {
#if ANDROID
        try
        {
            var ctx = global::Android.App.Application.Context;
            EnsureChannel(ctx);
            var nm = NotificationManagerCompat.From(ctx);
            if (!nm.AreNotificationsEnabled()) return;

            var builder = new NotificationCompat.Builder(ctx, ChannelId)
                .SetSmallIcon(Resource.Drawable.ic_stat_cryptofolio)
                .SetContentTitle(title)
                .SetContentText(message)
                .SetStyle(new NotificationCompat.BigTextStyle().BigText(message))
                .SetPriority(NotificationCompat.PriorityHigh)
                .SetCategory(NotificationCompat.CategoryReminder)
                .SetAutoCancel(true);
            if (LaunchIntent(ctx, id) is { } pi) builder.SetContentIntent(pi);
            if (alertId is { } aid)
                builder.AddAction(Resource.Drawable.ic_stat_cryptofolio, Loc.T("Supprimer l'alerte"),
                    Platforms.Android.AlertActionReceiver.DeleteIntent(ctx, aid, id));
            nm.Notify(id, builder.Build());
        }
        catch (Exception) { /* autorisation retirée, canal désactivé… : rien à faire */ }
#endif
    }

    /// <summary>Identifiant stable (indépendant du processus) : une même alerte remplace sa notification.</summary>
    private static int StableId(string text)
    {
        unchecked
        {
            var h = 17;
            foreach (var c in text) h = h * 31 + c;
            return 1000 + (h & 0x3FFFFFFF);
        }
    }

#if ANDROID
    private static void EnsureChannel(Context ctx)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return;
        if (ctx.GetSystemService(Context.NotificationService) is not NotificationManager nm) return;
        // Recréer un canal existant ne change que son nom et sa description : ils suivent la langue choisie.
        var channel = new NotificationChannel(ChannelId, Loc.T("Alertes de prix"), NotificationImportance.High)
        {
            Description = Loc.T("Alertes de cours et paliers de vente atteints"),
        };
        nm.CreateNotificationChannel(channel);
    }

    /// <summary>Intention qui ouvre (ou ramène au premier plan) l'application.</summary>
    internal static PendingIntent? LaunchIntent(Context ctx, int requestCode)
    {
        var intent = ctx.PackageManager?.GetLaunchIntentForPackage(ctx.PackageName!);
        if (intent is null) return null;
        intent.SetFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ResetTaskIfNeeded);
        return PendingIntent.GetActivity(ctx, requestCode, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
    }
#endif
}

using Android.App;
using Android.Content;
using AndroidX.Core.App;
using CryptoFolio.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace CryptoFolio.Mobile.Platforms.Android;

/// <summary>
/// Bouton « Supprimer l'alerte » d'une notification : supprime l'alerte de prix dans la base, sans ouvrir l'application,
/// puis retire la notification. Si l'application est ouverte, elle recharge ses données.
/// </summary>
[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class AlertActionReceiver : BroadcastReceiver
{
    public const string ActionDelete = "com.cryptodashboard.app.DELETE_ALERT";
    public const string ExtraAlertId = "alert_id";
    public const string ExtraNotificationId = "notification_id";

    /// <summary>Une alerte vient d'être supprimée depuis une notification (identifiant).</summary>
    public static event Action<int>? AlertDeleted;

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent?.Action != ActionDelete) return;
        var id = intent.GetIntExtra(ExtraAlertId, 0);
        var notificationId = intent.GetIntExtra(ExtraNotificationId, 0);
        try
        {
            if (id > 0)
            {
                var dbPath = Path.Combine(FileSystem.AppDataDirectory, "cryptofolio.db");
                using var db = new AppDbContext(dbPath);
                db.PriceAlerts.Where(a => a.Id == id).ExecuteDelete();
            }
        }
        catch (Exception ex) { global::Android.Util.Log.Warn("CryptoFolio", "Suppression de l'alerte impossible : " + ex); }
        try { NotificationManagerCompat.From(context).Cancel(notificationId); } catch (Exception) { }
        try { if (id > 0) AlertDeleted?.Invoke(id); } catch (Exception) { }
    }

    /// <summary>Intention du bouton « Supprimer l'alerte ».</summary>
    public static PendingIntent DeleteIntent(Context ctx, int alertId, int notificationId)
    {
        var intent = new Intent(ctx, typeof(AlertActionReceiver)).SetAction(ActionDelete)
            .PutExtra(ExtraAlertId, alertId).PutExtra(ExtraNotificationId, notificationId);
        return PendingIntent.GetBroadcast(ctx, notificationId, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }
}

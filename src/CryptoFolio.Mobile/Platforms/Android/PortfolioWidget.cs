using Android.App;
using AColor = Android.Graphics.Color;
using Android.Appwidget;
using Android.Content;
using Android.Widget;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.Platforms.Android;

/// <summary>
/// Widget d'écran d'accueil (4 × 1, redimensionnable ; écran externe et écran interne du Z Fold) :
/// valeur du portefeuille, variation sur 24 h et heure de la dernière mise à jour. Un appui ouvre l'application.
/// Les données viennent de <see cref="WidgetData"/>, écrites par l'application et par la tâche d'arrière-plan.
/// </summary>
[BroadcastReceiver(Label = "@string/widget_description", Exported = true)]
[IntentFilter(new[] { AppWidgetManager.ActionAppwidgetUpdate })]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/portfolio_widget_info")]
public sealed class PortfolioWidget : AppWidgetProvider
{
    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds)
    {
        if (context is null || appWidgetManager is null || appWidgetIds is null) return;
        try
        {
            var views = Build(context);
            foreach (var id in appWidgetIds) appWidgetManager.UpdateAppWidget(id, views);
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Warn("CryptoFolio", "Widget : " + ex);
        }
    }

    /// <summary>Redessine toutes les instances du widget.</summary>
    public static void UpdateAll(Context context)
    {
        var manager = AppWidgetManager.GetInstance(context);
        if (manager is null) return;
        var ids = manager.GetAppWidgetIds(new ComponentName(context, Java.Lang.Class.FromType(typeof(PortfolioWidget))));
        if (ids is null || ids.Length == 0) return;
        manager.UpdateAppWidget(ids, Build(context));
    }

    private static RemoteViews Build(Context context)
    {
        BackgroundLocalization.Ensure();
        var views = new RemoteViews(context.PackageName, Resource.Layout.widget_portfolio);
        var data = WidgetData.Load();
        if (data is null)
        {
            views.SetTextViewText(Resource.Id.widget_value, "—");
            views.SetViewVisibility(Resource.Id.widget_change, global::Android.Views.ViewStates.Gone);
            views.SetTextViewText(Resource.Id.widget_updated, Loc.T("Ouvrez l'application"));
        }
        else
        {
            var useEur = data.IsEur && data.EurUsd is > 0;
            var value = useEur ? data.ValueUsd / data.EurUsd!.Value : data.ValueUsd;
            views.SetTextViewText(Resource.Id.widget_value, Fmt.Number(value, Math.Abs(value) >= 10_000 ? 0 : 2) + (useEur ? " €" : " $"));
            if (data.Change24hPct is { } pct)
            {
                views.SetViewVisibility(Resource.Id.widget_change, global::Android.Views.ViewStates.Visible);
                views.SetTextViewText(Resource.Id.widget_change, Fmt.RawPct(pct) + Loc.T(" (24 h)"));
                var color = Math.Round(pct, 2) switch { > 0 => "#4CD964", < 0 => "#FF6B6B", _ => "#B3FFFFFF" };
                views.SetTextColor(Resource.Id.widget_change, AColor.ParseColor(color));
            }
            else views.SetViewVisibility(Resource.Id.widget_change, global::Android.Views.ViewStates.Gone);
            views.SetTextViewText(Resource.Id.widget_updated, Loc.F("Mis à jour à {0}", data.UpdatedUtc.ToLocalTime().ToString(Loc.T("HH:mm"), Fmt.Culture)));
        }
        if (Notifier.LaunchIntent(context, 0) is { } pi) views.SetOnClickPendingIntent(Resource.Id.widget_root, pi);
        return views;
    }
}

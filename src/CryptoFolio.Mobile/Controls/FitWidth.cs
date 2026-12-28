namespace CryptoFolio.Mobile.Controls;

/// <summary>
/// Contraint le contenu d'un ScrollView vertical à la largeur visible. Sur Android, un ScrollView peut
/// mesurer son contenu sans limite de largeur : un élément large (rangée de boutons, long texte)
/// élargit alors toute la page et la fait déborder à droite de l'écran.
/// Usage XAML : &lt;ScrollView c:FitWidth.Enabled="True"&gt;
/// La largeur est appliquée en différé (jamais pendant le calcul de la mise en page en cours) :
/// modifier une taille pendant qu'Android dispose les éléments peut provoquer une boucle sans fin.
/// </summary>
public static class FitWidth
{
    public static readonly BindableProperty EnabledProperty = BindableProperty.CreateAttached("Enabled", typeof(bool), typeof(FitWidth), false,
        propertyChanged: (b, _, n) =>
        {
            if (b is not ScrollView sv || n is not true) return;
            sv.SizeChanged += (_, _) => Schedule(sv);
            sv.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ScrollView.Content)) Schedule(sv); };
        });

    private static readonly BindableProperty PendingProperty = BindableProperty.CreateAttached("Pending", typeof(bool), typeof(FitWidth), false);

    public static bool GetEnabled(BindableObject b) => (bool)b.GetValue(EnabledProperty);
    public static void SetEnabled(BindableObject b, bool v) => b.SetValue(EnabledProperty, v);

    private static void Schedule(ScrollView sv)
    {
        if ((bool)sv.GetValue(PendingProperty)) return;
        sv.SetValue(PendingProperty, true);
        sv.Dispatcher.Dispatch(() =>
        {
            sv.SetValue(PendingProperty, false);
            try
            {
                var w = Math.Round(sv.Width);
                if (sv.Content is View v && w > 0 && Math.Abs(v.WidthRequest - w) >= 1)
                    v.WidthRequest = w;
            }
            catch (Exception ex) { Services.CrashLog.Write(ex, "FitWidth"); }
        });
    }
}

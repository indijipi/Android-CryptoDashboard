using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.View;

namespace CryptoFolio.Mobile;

// ConfigChanges : plier / déplier le Z Fold ne recrée pas l'activité, l'état de l'écran est conservé
// et seule la mise en page s'adapte (barre d'onglets ↔ rail de navigation).
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout
                           | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // Icônes des barres d'état et de navigation adaptées au thème (claires sur fond sombre).
        if (Window is { } w && WindowCompat.GetInsetsController(w, w.DecorView) is { } controller)
        {
            var light = !CryptoFolio.App.Services.Themes.Current.IsDark;
            controller.AppearanceLightStatusBars = light;
            controller.AppearanceLightNavigationBars = light;
        }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Android.Content.Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        Platforms.Android.AndroidDocuments.OnActivityResult(requestCode, resultCode, data);
    }
}

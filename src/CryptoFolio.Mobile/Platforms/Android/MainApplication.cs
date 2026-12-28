using Android.App;
using Android.Runtime;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile;

[Application]
public class MainApplication : MauiApplication
{
    public MainApplication(IntPtr handle, JniHandleOwnership ownership)
        : base(handle, ownership)
    {
        // Toute erreur non gérée (côté .NET comme côté Java) est enregistrée
        // et affichée au lancement suivant (CrashPage).
        AndroidEnvironment.UnhandledExceptionRaiser += (_, e) => CrashLog.Write(e.Exception, "Android");
        CrashLog.Install();
        Java.Lang.Thread.DefaultUncaughtExceptionHandler = new JavaCrashHandler(Java.Lang.Thread.DefaultUncaughtExceptionHandler);
    }

    public override void OnCreate()
    {
        base.OnCreate();
        // Mise à jour des cours, alertes et widget en arrière-plan (toutes les 30 min, déjà planifiée = inchangée).
        Platforms.Android.PriceRefreshWorker.Schedule(this);
    }

    protected override MauiApp CreateMauiApp()
    {
        try
        {
            return MauiProgram.CreateMauiApp();
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "Initialisation");
            throw;
        }
    }

    private sealed class JavaCrashHandler(Java.Lang.Thread.IUncaughtExceptionHandler? previous)
        : Java.Lang.Object, Java.Lang.Thread.IUncaughtExceptionHandler
    {
        public void UncaughtException(Java.Lang.Thread t, Java.Lang.Throwable e)
        {
            CrashLog.WriteText($"Java ({t.Name})", Android.Util.Log.GetStackTraceString(e) ?? e.ToString());
            previous?.UncaughtException(t, e);
        }
    }
}

using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.WinUI;

/// <summary>Point d'entrée Windows, utilisé uniquement pour tester l'application mobile sur PC.</summary>
public partial class App : MauiWinUIApplication
{
    public App()
    {
        CrashLog.Install();
        UnhandledException += (_, e) => CrashLog.Write(e.Exception, "WinUI");
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}

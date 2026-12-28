using CryptoFolio.Core.Localization;

namespace CryptoFolio.Mobile.Services;

/// <summary>
/// Enregistre toute erreur non gérée dans un fichier. Au lancement suivant, l'application affiche
/// le rapport (au lieu de se fermer sans explication) et permet de le partager.
/// </summary>
public static class CrashLog
{
    private static string FilePath => Path.Combine(FileSystem.AppDataDirectory, "crash-report.txt");
    private static string StartupPath => Path.Combine(FileSystem.AppDataDirectory, "startup-steps.txt");
    private static string ErrorLogPath => Path.Combine(FileSystem.AppDataDirectory, "errors.log");
    private static bool _startupDone, _startupBegun;

    /// <summary>
    /// Début du lancement. Si le lancement précédent n'est jamais arrivé au bout sans laisser de rapport
    /// (fermeture brutale du processus : erreur native, débordement de pile…), on en fait un rapport
    /// avec la dernière étape atteinte, pour qu'il s'affiche au lieu d'une fermeture silencieuse.
    /// </summary>
    public static void BeginStartup()
    {
        // Une seule fois par processus (une fenêtre recréée, par exemple au dépliage, n'est pas un nouveau lancement).
        if (_startupBegun) return;
        _startupBegun = true;
        try
        {
            if (File.Exists(StartupPath))
            {
                var steps = File.ReadAllText(StartupPath);
                if (!File.Exists(FilePath))
                    WriteText("Fermeture au démarrage", "L'application s'est fermée pendant son lancement précédent.\nÉtapes atteintes :\n" + steps);
            }
            File.WriteAllText(StartupPath, $"{DateTime.Now:HH:mm:ss} Lancement\n");
        }
        catch { }
    }

    /// <summary>Étape du lancement (écrite immédiatement sur disque).</summary>
    public static void Step(string step)
    {
        if (_startupDone) return;
        try { File.AppendAllText(StartupPath, $"{DateTime.Now:HH:mm:ss.fff} {step}\n"); } catch { }
    }

    /// <summary>Lancement réussi : l'application est affichée et stable depuis quelques secondes.</summary>
    public static void EndStartup()
    {
        _startupDone = true;
        try { if (File.Exists(StartupPath)) File.Delete(StartupPath); } catch { }
    }

    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write(e.ExceptionObject as Exception, "AppDomain");
        // Tâche dont l'erreur n'a pas été lue : sans gravité (l'application continue). Notée à part, sans afficher
        // la page d'erreur au lancement suivant.
        TaskScheduler.UnobservedTaskException += (_, e) => { LogError(e.Exception, "Task"); e.SetObserved(); };
    }

    /// <summary>Erreur sans gravité : journal limité à 200 Ko, jamais affiché comme un plantage.</summary>
    public static void LogError(Exception? ex, string source)
    {
        if (ex is null) return;
        try
        {
            var f = new FileInfo(ErrorLogPath);
            if (f.Exists && f.Length > 200_000) f.Delete();
            File.AppendAllText(ErrorLogPath, $"{DateTime.Now:O} [{source}] {ex}\n\n");
        }
        catch { }
    }

    public static void Write(Exception? ex, string source)
    {
        if (ex is not null) WriteText(source, ex.ToString());
    }

    public static void WriteText(string source, string details)
    {
        try
        {
            var text = $"CryptoDashboard {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString}) · Android {DeviceInfo.Current.VersionString} · " +
                       $"{DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}\n{DateTime.Now:O} [{source}]\n\n{details}\n";
            File.AppendAllText(FilePath, text + "\n----------------\n");
        }
        catch { /* rien de plus à faire */ }
    }

    public static string? Read()
    {
        try { return File.Exists(FilePath) ? File.ReadAllText(FilePath) : null; }
        catch { return null; }
    }

    public static void Clear()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
    }
}

/// <summary>Page de secours, sans dépendance aux styles de l'application, qui affiche un rapport d'erreur.</summary>
public sealed class CrashPage : ContentPage
{
    public CrashPage(string report, Func<Page>? retry)
    {
        BackgroundColor = Color.FromArgb("#16181D");
        SafeAreaEdges = SafeAreaEdges.All;
        var text = new Editor { Text = report, IsReadOnly = true, TextColor = Colors.White, FontSize = 11, BackgroundColor = Color.FromArgb("#22252C"), AutoSize = EditorAutoSizeOption.TextChanges };
        var share = new Button { Text = Loc.T("Partager le rapport"), BackgroundColor = Color.FromArgb("#60CDFF"), TextColor = Color.FromArgb("#0B1022") };
        share.Clicked += async (_, _) => await Share.Default.RequestAsync(new ShareTextRequest { Title = Loc.T("Rapport d'erreur CryptoDashboard"), Text = report });
        var again = new Button { Text = Loc.T("Relancer l'application"), BackgroundColor = Color.FromArgb("#2C3038"), TextColor = Colors.White };
        again.Clicked += (_, _) =>
        {
            CrashLog.Clear();
            if (retry is null) { Application.Current?.Quit(); return; }
            try { Window.Page = retry(); }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "Relance");
                text.Text = CrashLog.Read();
            }
        };
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 20),
                Spacing = 12,
                Children =
                {
                    new Label { Text = Loc.T("CryptoDashboard a rencontré une erreur"), FontSize = 20, TextColor = Colors.White, FontAttributes = FontAttributes.Bold },
                    new Label { Text = Loc.T("Partagez ce rapport (par e-mail, message…) pour que le problème soit corrigé. Il ne contient aucune donnée personnelle ni clé API."),
                                TextColor = Color.FromArgb("#B0FFFFFF"), FontSize = 13 },
                    share, again, text,
                },
            },
        };
    }
}

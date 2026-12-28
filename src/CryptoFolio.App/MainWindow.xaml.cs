using System.ComponentModel;
using CryptoFolio.App.ViewModels;
using CryptoFolio.Core.Backup;
using Wpf.Ui.Controls;

namespace CryptoFolio.App;

public partial class MainWindow : FluentWindow
{
    private bool _closingDone;

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>Sauvegarde « à la fermeture de l'application » : la fenêtre se ferme une fois la sauvegarde terminée (20 s au plus).</summary>
    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_closingDone || DataContext is not MainViewModel vm || !vm.NeedsBackupOnClose) return;
        e.Cancel = true;
        IsEnabled = false;
        Title = Core.Localization.Loc.T("CryptoDashboard — sauvegarde en cours…");
        try { await Task.WhenAny(vm.Settings.RunAutoForEventAsync(BackupFrequency.OnClose), Task.Delay(TimeSpan.FromSeconds(20))); }
        catch (Exception) { /* la fermeture ne doit jamais être bloquée */ }
        _closingDone = true;
        Close();
    }
}

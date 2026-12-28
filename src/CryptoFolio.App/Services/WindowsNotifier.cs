using System.Windows;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Portfolio;
using Microsoft.Toolkit.Uwp.Notifications;

namespace CryptoFolio.App.Services;

/// <summary>
/// Notifications Windows des alertes (centre de notifications). Une alerte de prix porte un bouton « Supprimer l'alerte »
/// qui la supprime sans ouvrir l'application ; un clic sur la notification ouvre la fenêtre.
/// </summary>
public sealed class WindowsNotifier
{
    private readonly Func<int, Task> _deleteAlert;

    public WindowsNotifier(Func<int, Task> deleteAlert)
    {
        _deleteAlert = deleteAlert;
        // Clic sur la notification ou sur un de ses boutons (y compris quand l'application a été relancée par ce clic).
        ToastNotificationManagerCompat.OnActivated += e =>
        {
            var args = ToastArguments.Parse(e.Argument);
            Application.Current?.Dispatcher.Invoke(async () =>
            {
                if (args.TryGetValue("action", out var action) && action == "delete"
                    && args.TryGetValue("id", out var idText) && int.TryParse(idText, out var id))
                {
                    try { await _deleteAlert(id); } catch (Exception) { /* alerte déjà supprimée */ }
                    return;
                }
                ShowMainWindow();
            });
        };
    }

    private static void ShowMainWindow()
    {
        if (Application.Current?.MainWindow is not { } w) return;
        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
        w.Activate();
    }

    public void Show(AlertHit hit)
    {
        try
        {
            var b = new ToastContentBuilder()
                .AddArgument("action", "open")
                .AddText(hit.Title)
                .AddText(hit.Message);
            if (hit.AlertId is { } id)
                b.AddButton(new ToastButton()
                    .SetContent(Loc.T("Supprimer l'alerte"))
                    .AddArgument("action", "delete")
                    .AddArgument("id", id)
                    .SetBackgroundActivation());
            b.Show();
        }
        catch (Exception) { /* notifications indisponibles : l'alerte reste visible dans l'onglet Alertes */ }
    }

    public void Show(string title, string message) => Show(new AlertHit(title, message, 0));
}

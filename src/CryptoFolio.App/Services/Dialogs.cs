using System.Windows;
using CryptoFolio.Core.Localization;
using Wpf.Ui.Controls;
using MessageBox = Wpf.Ui.Controls.MessageBox;
using MessageBoxResult = Wpf.Ui.Controls.MessageBoxResult;

namespace CryptoFolio.App.Services;

public static class Dialogs
{
    public static async Task InfoAsync(string title, string message)
    {
        var box = new MessageBox { Title = title, Content = message, CloseButtonText = "OK", Owner = Application.Current.MainWindow };
        await box.ShowDialogAsync();
    }

    public static Task ErrorAsync(string message) => InfoAsync(Loc.T("Oups"), message);

    public static async Task<bool> ConfirmAsync(string title, string message, string? confirmText = null, bool danger = false)
    {
        var box = new MessageBox
        {
            Title = title,
            Content = message,
            PrimaryButtonText = confirmText ?? Loc.T("Confirmer"),
            PrimaryButtonAppearance = danger ? ControlAppearance.Danger : ControlAppearance.Primary,
            CloseButtonText = Loc.T("Annuler"),
            Owner = Application.Current.MainWindow,
        };
        return await box.ShowDialogAsync() == MessageBoxResult.Primary;
    }

    /// <summary>Choix à trois issues : 1 = bouton principal, 2 = bouton secondaire, 0 = annuler.</summary>
    public static async Task<int> ChoiceAsync(string title, string message, string primary, string secondary, bool danger = false)
    {
        var box = new MessageBox
        {
            Title = title,
            Content = message,
            PrimaryButtonText = primary,
            SecondaryButtonText = secondary,
            SecondaryButtonAppearance = danger ? ControlAppearance.Danger : ControlAppearance.Secondary,
            CloseButtonText = Loc.T("Annuler"),
            Owner = Application.Current.MainWindow,
        };
        return await box.ShowDialogAsync() switch
        {
            MessageBoxResult.Primary => 1,
            MessageBoxResult.Secondary => 2,
            _ => 0,
        };
    }
}

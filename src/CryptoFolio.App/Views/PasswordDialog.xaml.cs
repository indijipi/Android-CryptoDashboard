using System.Windows;
using CryptoFolio.Core.Localization;
using Wpf.Ui.Controls;

namespace CryptoFolio.App.Views;

public enum PasswordDialogResult { Cancel, Ok, Skip }

/// <summary>Saisie du mot de passe qui protège la clé API dans une sauvegarde.</summary>
public partial class PasswordDialog : FluentWindow
{
    private readonly bool _confirm;
    private readonly Func<string, string?>? _validate;

    /// <param name="confirm">Vrai à l'export : le mot de passe est demandé deux fois.</param>
    /// <param name="validate">Renvoie un message d'erreur, ou null si le mot de passe est accepté.</param>
    public PasswordDialog(string title, string message, bool confirm, string skipText, Func<string, string?>? validate = null)
    {
        InitializeComponent();
        Owner = Application.Current.MainWindow;
        Title = Bar.Title = title;
        Message.Text = message;
        _confirm = confirm;
        _validate = validate;
        ConfirmPanel.Visibility = confirm ? Visibility.Visible : Visibility.Collapsed;
        SkipButton.Content = skipText;
        Loaded += (_, _) => Pwd1.Focus();
    }

    public PasswordDialogResult Choice { get; private set; } = PasswordDialogResult.Cancel;
    public string Password => Pwd1.Password;

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        if (_confirm)
        {
            if (Pwd1.Password.Length < 8) { ErrorText.Text = Loc.T("Choisissez au moins 8 caractères."); return; }
            if (Pwd1.Password != Pwd2.Password) { ErrorText.Text = Loc.T("Les deux mots de passe sont différents."); return; }
        }
        else if (Pwd1.Password.Length == 0) { ErrorText.Text = Loc.T("Saisissez le mot de passe."); return; }

        if (_validate?.Invoke(Pwd1.Password) is { } error)
        {
            ErrorText.Text = error;
            Pwd1.Clear();
            Pwd1.Focus();
            return;
        }
        Choice = PasswordDialogResult.Ok;
        DialogResult = true;
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        Choice = PasswordDialogResult.Skip;
        DialogResult = true;
    }
}

using CryptoFolio.Core.Localization;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.Views;

public enum PasswordChoice { Cancel, Ok, Skip }

public sealed record PasswordResult(PasswordChoice Choice, string Password);

/// <summary>Saisie masquée du mot de passe qui protège la clé API dans une sauvegarde.</summary>
public sealed class PasswordPage : ContentPage
{
    private readonly TaskCompletionSource<PasswordResult> _tcs = new();

    public static async Task<PasswordResult> AskAsync(string title, string message, bool confirm, string skipText, Func<string, string?>? validate = null)
    {
        var page = new PasswordPage(title, message, confirm, skipText, validate);
        await Ui.Nav.PushModalAsync(page);
        return await page._tcs.Task;
    }

    private PasswordPage(string title, string message, bool confirm, string skipText, Func<string, string?>? validate)
    {
        SafeAreaEdges = SafeAreaEdges.All;
        var pwd1 = new Entry { IsPassword = true, Placeholder = Loc.T("Mot de passe") };
        var pwd2 = new Entry { IsPassword = true, Placeholder = Loc.T("Confirmer le mot de passe"), IsVisible = confirm };
        var error = new Label { TextColor = Ui.Negative, LineBreakMode = LineBreakMode.WordWrap };
        var ok = new Button { Text = Loc.T("Valider"), Style = (Style)Application.Current!.Resources["Primary"] };
        var skip = new Button { Text = skipText };
        var cancel = new Button { Text = Loc.T("Annuler") };

        ok.Clicked += async (_, _) =>
        {
            error.Text = "";
            if (confirm)
            {
                if ((pwd1.Text ?? "").Length < 8) { error.Text = Loc.T("Au moins 8 caractères."); return; }
                if (pwd1.Text != pwd2.Text) { error.Text = Loc.T("Les deux mots de passe sont différents."); return; }
            }
            else if (string.IsNullOrEmpty(pwd1.Text)) { error.Text = Loc.T("Saisissez le mot de passe."); return; }
            if (validate?.Invoke(pwd1.Text!) is { } msg) { error.Text = msg; pwd1.Text = ""; return; }
            await Close(new PasswordResult(PasswordChoice.Ok, pwd1.Text!));
        };
        skip.Clicked += async (_, _) => await Close(new PasswordResult(PasswordChoice.Skip, ""));
        cancel.Clicked += async (_, _) => await Close(new PasswordResult(PasswordChoice.Cancel, ""));

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(20, 28),
                Spacing = 12,
                MaximumWidthRequest = 520,
                Children =
                {
                    new Label { Text = title, Style = (Style)Application.Current.Resources["Title"], FontSize = 20 },
                    new Label { Text = message, Style = (Style)Application.Current.Resources["Caption"], FontSize = 13 },
                    pwd1, pwd2, error, ok,
                    new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = 10, Children = { skip } },
                },
            },
        };
        var row = (Grid)((VerticalStackLayout)((ScrollView)Content).Content).Children[^1];
        row.Add(cancel, 1);
        Loaded += (_, _) => pwd1.Focus();
    }

    private async Task Close(PasswordResult result)
    {
        await Navigation.PopModalAsync();
        _tcs.TrySetResult(result);
    }

    protected override bool OnBackButtonPressed()
    {
        _ = Close(new PasswordResult(PasswordChoice.Cancel, ""));
        return true;
    }
}

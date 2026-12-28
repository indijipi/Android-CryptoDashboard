using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.Views;

/// <summary>Écran de bienvenue d'un nouvel utilisateur : importer, saisir ou restaurer.</summary>
public partial class WelcomePage : ContentPage
{
    /// <summary>Choix fait : 0 passer, 1 importer, 2 saisir, 3 restaurer.</summary>
    private readonly TaskCompletionSource<int> _choice = new();

    public WelcomePage() => InitializeComponent();

    public static async Task<int> ShowAsync()
    {
        var page = new WelcomePage();
        await Ui.Nav.PushModalAsync(page);
        var choice = await page._choice.Task;
        await Ui.Nav.PopModalAsync();
        return choice;
    }

    private void OnImport(object? s, TappedEventArgs e) => _choice.TrySetResult(1);
    private void OnAdd(object? s, TappedEventArgs e) => _choice.TrySetResult(2);
    private void OnRestore(object? s, TappedEventArgs e) => _choice.TrySetResult(3);
    private void OnSkip(object? s, EventArgs e) => _choice.TrySetResult(0);

    protected override bool OnBackButtonPressed()
    {
        _choice.TrySetResult(0);
        return true;
    }
}

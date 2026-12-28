using CryptoFolio.Core.Localization;
using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class PositionDetailView : ContentView
{
    public PositionDetailView() => InitializeComponent();
}

/// <summary>Détail d'une position en plein écran (écran externe plié).</summary>
public sealed class PositionDetailPage : ContentPage
{
    /// <param name="closeOnUnfold">Ouverte depuis l'onglet Wallet : se ferme quand on déplie le téléphone (la liste et le détail sont alors côte à côte).</param>
    public PositionDetailPage(PortfolioVm vm, bool closeOnUnfold = true)
    {
        BindingContext = vm;
        SafeAreaEdges = SafeAreaEdges.All;
        var back = new Button { Text = Icons.Back, Style = (Style)Application.Current!.Resources["IconButton"] };
        back.Clicked += async (_, _) => await Navigation.PopModalAsync();
        SemanticProperties.SetDescription(back, Loc.T("Retour"));
        Content = new Grid
        {
            RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)],
            Children = { new HorizontalStackLayout { Padding = new Thickness(4, 8), Children = { back } } },
        };
        var detail = new PositionDetailView { BindingContext = vm };
        ((Grid)Content).Add(detail, 0, 1);

        if (!closeOnUnfold) return;
        // Si l'utilisateur déplie le téléphone pendant la consultation, on revient à la vue en deux panneaux.
        var state = vm.State;
        void OnLayout(object? s, EventArgs e)
        {
            if (state.IsTwoPane && Navigation.ModalStack.Contains(this)) _ = Navigation.PopModalAsync();
        }
        state.LayoutChanged += OnLayout;
        Disappearing += (_, _) => state.LayoutChanged -= OnLayout;
    }
}

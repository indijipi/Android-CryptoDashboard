using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class TransactionsView : ContentView
{
    public TransactionsView(TransactionsVm vm)
    {
        InitializeComponent();
        BindingContext = vm;
        // Plié : une colonne. Déplié : deux colonnes de cartes.
        void Apply() => ((GridItemsLayout)List.ItemsLayout).Span = vm.State.IsTwoPane ? 2 : 1;
        vm.State.LayoutChanged += (_, _) => Apply();
        Apply();
        vm.Rebuild();
    }
}

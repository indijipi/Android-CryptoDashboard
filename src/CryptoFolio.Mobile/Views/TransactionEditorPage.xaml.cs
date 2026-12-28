using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class TransactionEditorPage : ContentPage
{
    public TransactionEditorPage(EditorVm vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override bool OnBackButtonPressed()
    {
        ((EditorVm)BindingContext).CloseCommand.Execute(null);
        return true;
    }
}

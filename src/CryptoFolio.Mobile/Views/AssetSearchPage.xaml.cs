using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class AssetSearchPage : ContentPage
{
    public AssetSearchPage(AssetSearchVm vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override bool OnBackButtonPressed()
    {
        ((AssetSearchVm)BindingContext).CancelCommand.Execute(null);
        return true;
    }
}

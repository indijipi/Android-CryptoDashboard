using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class AssetListPage : ContentPage
{
    public AssetListPage(AssetListVm vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override bool OnBackButtonPressed()
    {
        ((AssetListVm)BindingContext).CloseCommand.Execute(null);
        return true;
    }
}

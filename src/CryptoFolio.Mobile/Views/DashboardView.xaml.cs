using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

public partial class DashboardView : ContentView
{
    private async void OnPositionTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is TopItem item) await DetailNavigation.ShowPositionAsync(item.AssetId);
    }

    private async void OnWalletTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is WalletBarItem item) await DetailNavigation.ShowWalletAsync(item.WalletId);
    }

    public DashboardView(DashboardVm vm)
    {
        InitializeComponent();
        BindingContext = vm;
        var buttons = new List<Button>();
        foreach (var (label, days) in vm.Ranges)
        {
            var b = new Button { Text = label, FontSize = 12, Padding = new Thickness(10, 2), MinimumHeightRequest = 32, HeightRequest = 32, CornerRadius = 16, Margin = new Thickness(0, 0, 6, 6) };
            b.Clicked += (_, _) => { vm.RangeDays = days; Highlight(); };
            buttons.Add(b);
            RangeBar.Children.Add(b);
        }
        void Highlight()
        {
            for (var i = 0; i < buttons.Count; i++)
            {
                var on = vm.Ranges[i].Days == vm.RangeDays;
                var t = Services.ThemeColors.Theme;
                buttons[i].BackgroundColor = Services.ThemeColors.Color(on ? t.Accent : t.SurfaceHigh);
                buttons[i].TextColor = Services.ThemeColors.Color(on ? t.AccentText : t.Text);
            }
        }
        Highlight();
        vm.Rebuild();
    }
}

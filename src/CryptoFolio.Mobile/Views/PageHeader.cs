using CryptoFolio.Core.Localization;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.Views;

/// <summary>En-tête commun : titre de l'écran, valeur du portefeuille, état des cours et bouton de mise à jour.</summary>
public sealed class PageHeader : ContentView
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(nameof(Title), typeof(string), typeof(PageHeader), "",
        propertyChanged: (b, _, n) => ((PageHeader)b)._title.Text = (string)n);

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    private readonly Label _title;

    public PageHeader()
    {
        var state = App.Services.GetRequiredService<AppState>();
        _title = new Label { Style = (Style)Application.Current!.Resources["Title"] };

        var status = new Label { Style = (Style)Application.Current.Resources["Caption"] };
        status.SetBinding(Label.TextProperty, new Binding(nameof(AppState.Status), source: state));

        var spinner = new ActivityIndicator { WidthRequest = 22, HeightRequest = 22, VerticalOptions = LayoutOptions.Center };
        spinner.SetBinding(ActivityIndicator.IsRunningProperty, new Binding(nameof(AppState.IsRefreshing), source: state));
        spinner.SetBinding(IsVisibleProperty, new Binding(nameof(AppState.IsRefreshing), source: state));

        var refresh = new Button { Text = Icons.Refresh, Style = (Style)Application.Current.Resources["IconButton"], Command = state.RefreshCommand };
        SemanticProperties.SetDescription(refresh, Loc.T("Mettre à jour les cours"));

        var currency = new Button { FontSize = 13, Padding = new Thickness(10, 4), MinimumHeightRequest = 34, HeightRequest = 34, CornerRadius = 17 };
        void UpdateCurrency() => currency.Text = state.IsEur ? "€ EUR" : "$ USD";
        UpdateCurrency();
        currency.Clicked += (_, _) => { state.IsEur = !state.IsEur; UpdateCurrency(); };
        state.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppState.IsEur)) UpdateCurrency(); };
        SemanticProperties.SetDescription(currency, Loc.T("Changer la devise d'affichage"));

        Content = new Grid
        {
            Padding = new Thickness(16, 12, 8, 8),
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto)],
            Children =
            {
                new VerticalStackLayout { Children = { _title, status } },
            },
        };
        var g = (Grid)Content;
        g.Add(currency, 1); currency.VerticalOptions = LayoutOptions.Center;
        g.Add(spinner, 2);
        g.Add(refresh, 3);
    }
}

public sealed class TextToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => !string.IsNullOrWhiteSpace(value as string);
    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

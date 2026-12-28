using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Mobile.Controls;
using CryptoFolio.Mobile.Services;

namespace CryptoFolio.Mobile.Views;

/// <summary>Guide d'utilisation (contenu partagé avec Windows : HelpContent).</summary>
public sealed class HelpPage : ContentPage
{
    public HelpPage()
    {
        SafeAreaEdges = SafeAreaEdges.All;
        var res = Application.Current!.Resources;
        var back = new Button { Text = Icons.Back, Style = (Style)res["IconButton"] };
        SemanticProperties.SetDescription(back, Loc.T("Retour"));
        back.Clicked += async (_, _) => await Ui.Nav.PopModalAsync();
        var title = new Label { Text = Loc.T("Guide d’utilisation"), Style = (Style)res["Section"], VerticalOptions = LayoutOptions.Center, Margin = new Thickness(4, 0, 0, 0) };
        var top = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, Padding = new Thickness(4, 8, 12, 0) };
        top.Add(back); top.Add(title, 1);

        var list = new VerticalStackLayout { Padding = new Thickness(14, 6, 14, 30), Spacing = 10 };
        list.Add(new Label { Text = AboutInfo.AppName + " · " + AboutInfo.VersionLine, Style = (Style)res["Caption"] });
        foreach (var s in HelpContent.Sections)
        {
            var body = new VerticalStackLayout { Spacing = 6 };
            body.Add(new Label { Text = s.Title, Style = (Style)res["Section"], Margin = new Thickness(0) });
            body.Add(new Label { Text = s.Body, FontSize = 14, LineHeight = 1.25 });
            list.Add(new Border { Style = (Style)res["Card"], Content = body });
        }
        var scroll = new ScrollView { Content = list };
        FitWidth.SetEnabled(scroll, true);

        var root = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        root.Add(top); root.Add(scroll, 0, 1);
        Content = root;
    }
}

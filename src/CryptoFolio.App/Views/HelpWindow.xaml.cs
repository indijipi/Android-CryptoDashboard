using CryptoFolio.App.Services;
using Wpf.Ui.Controls;

namespace CryptoFolio.App.Views;

/// <summary>Guide d'utilisation (contenu partagé avec Android : HelpContent).</summary>
public partial class HelpWindow : FluentWindow
{
    public HelpWindow()
    {
        InitializeComponent();
        Sections.ItemsSource = HelpContent.Sections;
        Version.Text = AboutInfo.AppName + " · " + AboutInfo.VersionLine;
        // Le fond suit le thème choisi (comme la fiche d'une crypto).
        Loaded += (_, _) => Background = (System.Windows.Media.Brush)FindResource("CfBgBrush");
    }
}

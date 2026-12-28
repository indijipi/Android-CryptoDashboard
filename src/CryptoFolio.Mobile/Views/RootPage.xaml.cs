using CryptoFolio.Core.Localization;
using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.ViewModels;

namespace CryptoFolio.Mobile.Views;

/// <summary>
/// Page principale. Sur l'écran externe du Z Fold (étroit) : barre d'onglets en bas.
/// Sur l'écran interne déplié (≥ 600 dp) : rail de navigation à gauche et contenus sur plusieurs colonnes.
/// Plier/déplier ne recrée pas l'activité (ConfigChanges) : l'état est conservé, seule la mise en page change.
/// </summary>
public partial class RootPage : ContentPage
{
    private sealed record Tab(string Title, string Icon, Func<View> Create)
    {
        public View? View { get; set; }
    }

    private readonly AppState _state;
    private readonly List<Tab> _tabs;
    private readonly List<(View rail, View bottom)> _buttons = [];
    private int _current = -1;
    private bool _started;

    public RootPage(AppState state, IServiceProvider sp)
    {
        CrashLog.Step("Page principale");
        InitializeComponent();
        _state = state;
        BindingContext = state;
        _tabs =
        [
            new("Tableau de bord", Icons.Dashboard, () => new DashboardView(sp.GetRequiredService<DashboardVm>())),
            new("Portefeuille", Icons.Wallet, () => new PortfolioView(sp.GetRequiredService<PortfolioVm>())),
            new("Marché", Icons.Market, () => new MarketView(sp.GetRequiredService<MarketVm>())),
            new("Opérations", Icons.Swap, () => new TransactionsView(sp.GetRequiredService<TransactionsVm>())),
            new("Simulateur", Icons.Calculate, () => new SimulatorView(sp.GetRequiredService<SimulatorVm>())),
            new("Alertes", Icons.Alert, () => new AlertsView(sp.GetRequiredService<AlertsVm>())),
            new("Paramètres", Icons.Settings, () => new SettingsView(sp.GetRequiredService<SettingsVm>())),
        ];
        for (var i = 0; i < _tabs.Count; i++)
        {
            var index = i;
            var rail = NavButton(_tabs[i], compact: false, () => Select(index));
            var bottom = NavButton(_tabs[i], compact: true, () => Select(index));
            RailItems.Children.Add(rail);
            Grid.SetColumn(bottom, i);
            BottomItems.Children.Add(bottom);
            _buttons.Add((rail, bottom));
        }
        // Changement de taille (pliage, rotation) : la mise en page est adaptée juste après le calcul en cours,
        // jamais pendant (modifier la grille en pleine mise en page peut boucler sur Android).
        SizeChanged += (_, _) =>
        {
            var w = Width;
            Dispatcher.Dispatch(() =>
            {
                try { _state.SetWidth(w); }
                catch (Exception ex) { CrashLog.Write(ex, "Mise en page"); }
            });
        };
        _state.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppState.IsWide)) ApplyNavLayout(); };
        // Changement de thème : les écrans sont recréés pour que les couleurs calculées par le code suivent.
        CryptoFolio.App.Services.Themes.Changed += () => Dispatcher.Dispatch(RebuildTabs);
        ApplyNavLayout();
        if (Environment.GetEnvironmentVariable("CF_LAYOUT_DEBUG") == "1")
            Dispatcher.StartTimer(TimeSpan.FromSeconds(14), () => { DumpLayout(); return false; });
        Select(0);
        CrashLog.Step("Page principale prête");
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_started) return;
        _started = true;
        try
        {
            CrashLog.Step("Chargement des données");
            await _state.InitializeAsync();
            CrashLog.Step($"Données chargées (largeur {Width:0})");
            if (_state.IsNewUser && Environment.GetEnvironmentVariable("CF_START_TAB") is null) await RunWelcomeAsync();
            // Test sur PC : onglet de départ imposé (CF_START_TAB=0..4).
            if (int.TryParse(Environment.GetEnvironmentVariable("CF_START_TAB"), out var startTab)) Select(startTab);
        }
        catch (Exception ex)
        {
            CrashLog.Step("Erreur : " + ex.Message);
            await Ui.Alert(Loc.T("Erreur au démarrage"), ex.Message);
        }
        // Lancement considéré comme réussi après quelques secondes d'affichage stable.
        Dispatcher.StartTimer(TimeSpan.FromSeconds(4), () => { CrashLog.EndStartup(); return false; });
    }

    /// <summary>Écran de bienvenue (aucune donnée) puis l'action choisie.</summary>
    private async Task RunWelcomeAsync()
    {
        var choice = await WelcomePage.ShowAsync();
        var sp = App.Services;
        switch (choice)
        {
            case 1:
                Select(6);
                if (await sp.GetRequiredService<SettingsVm>().ImportCsvAsync()) Select(0);
                break;
            case 2:
                Select(3);
                await sp.GetRequiredService<TransactionsVm>().AddCommand.ExecuteAsync("Buy");
                break;
            case 3:
                Select(6);
                await sp.GetRequiredService<SettingsVm>().RestoreCommand.ExecuteAsync(null);
                break;
        }
        _state.IsNewUser = false;
    }

    /// <summary>Déplié : rail de 92 dp à gauche. Plié : pas de rail, barre d'onglets en bas.</summary>
    private void ApplyNavLayout()
    {
        var wide = _state.IsWide;
        CrashLog.Step(wide ? "Mise en page déplié" : "Mise en page plié");
        RootGrid.ColumnDefinitions[0].Width = new GridLength(wide ? 92 : 0);
        Rail.IsVisible = wide;
        BottomBar.IsVisible = !wide;
    }

    private void RebuildTabs()
    {
        var current = Math.Max(0, _current);
        foreach (var tab in _tabs) tab.View = null;
        _current = -1;
        Select(current);
    }

    public void Select(int index)
    {
        if (index == _current) return;
        _current = index;
        var tab = _tabs[index];
        CrashLog.Step("Onglet " + tab.Title);
        tab.View ??= tab.Create();
        Host.Content = tab.View;
        // Écran affiché : lui seul suit les changements en direct, les autres se mettront à jour à leur ouverture.
        PageVm.Activate(tab.View is MarketView ? App.Services.GetService<MarketVm>() : tab.View.BindingContext as PageVm);
        if (tab.View is MarketView market) market.Shown();
        for (var i = 0; i < _buttons.Count; i++)
        {
            var on = i == index;
            foreach (var b in new[] { _buttons[i].rail, _buttons[i].bottom })
            {
                var t = ThemeColors.Theme;
                var color = ThemeColors.Color(on ? t.Accent : t.TextDim);
                foreach (var l in ((Layout)((Border)b).Content!).Children.OfType<Label>()) l.TextColor = color;
                ((Border)b).BackgroundColor = on ? ThemeColors.Color(t.AccentSoft) : Colors.Transparent;
            }
        }
    }

    private static View NavButton(Tab tab, bool compact, Action onTap)
    {
        var stack = new VerticalStackLayout
        {
            Spacing = 2,
            HorizontalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = tab.Icon, Style = (Style)Application.Current!.Resources["Icon"], FontSize = compact ? 22 : 26, FontAutoScalingEnabled = false },
                // Libellés courts sur une ligne, à taille fixe : la taille de police système agrandie
                // ne doit pas casser la navigation (« Portefeuill-e »).
                new Label { Text = compact ? Compact(tab.Title) : Short(tab.Title), FontSize = compact ? 9 : 12, HorizontalTextAlignment = TextAlignment.Center,
                            LineBreakMode = LineBreakMode.NoWrap, FontAutoScalingEnabled = false,
                            // Barre du bas à 7 onglets : le libellé peut déborder un peu sur les bords de sa colonne (« Opérations »).
                            Margin = compact ? new Thickness(-8, 0) : new Thickness(0) },
            },
        };
        var border = new Border
        {
            Content = stack,
            Stroke = Colors.Transparent,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Padding = compact ? new Thickness(0, 6) : new Thickness(4, 10),
            Margin = compact ? new Thickness(0) : new Thickness(8, 0),
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => onTap();
        border.GestureRecognizers.Add(tap);
        SemanticProperties.SetDescription(border, Loc.T(tab.Title));
        return border;
    }

    /// <summary>Libellés de la barre du bas (écran plié, 7 onglets) : 10 caractères au plus.</summary>
    private static string Compact(string title) => title switch
    {
        "Opérations" => Loc.IsEnglish ? Loc.T("Journal") : "Opérations",
        "Simulateur" => Loc.T("Simuler"),
        _ => Short(title),
    };

    /// <summary>Libellés du rail (écran déplié) ; en anglais, les titres traduits sont assez courts (sauf « Transactions » : « Activity »).</summary>
    private static string Short(string title) => Loc.IsEnglish ? Loc.T(title == "Opérations" ? "Journal" : title) : title switch
    {
        "Tableau de bord" => "Accueil",
        "Portefeuille" => "Positions",
        "Paramètres" => "Réglages",
        _ => title,
    };

    /// <summary>Diagnostic de mise en page (CF_LAYOUT_DEBUG=1) : largeur et position de chaque élément.</summary>
    private void DumpLayout()
    {
        var sb = new System.Text.StringBuilder($"Page {Width:0}x{Height:0}\n");
        void Walk(IVisualTreeElement e, int depth)
        {
            if (depth > 14) return;
            if (e is VisualElement v)
                sb.AppendLine($"{new string(' ', depth * 2)}{v.GetType().Name} x={v.X:0} y={v.Y:0} w={v.Width:0} h={v.Height:0} desired={v.DesiredSize.Width:0}x{v.DesiredSize.Height:0} {(v is Label l ? l.Text?.Split('\n')[0] : "")}");
            foreach (var c in e.GetVisualChildren()) Walk(c, depth + 1);
        }
        Walk(this, 0);
        File.WriteAllText(Path.Combine(FileSystem.AppDataDirectory, "layout-debug.txt"), sb.ToString());
    }

    protected override bool OnBackButtonPressed()
    {
        // Retour : revient au tableau de bord avant de quitter l'application.
        if (_current != 0) { Select(0); return true; }
        return base.OnBackButtonPressed();
    }
}

/// <summary>Nombre signé → couleur du thème (gain en vert, perte en rouge).</summary>
public sealed class ToneColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value switch
    {
        double d => Ui.Of(d),
        decimal m => Ui.Of(m),
        _ => Ui.Neutral,
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NotConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value is not true;
    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value is not true;
}

using Microsoft.Maui.Layouts;

namespace CryptoFolio.Mobile.Controls;

/// <summary>
/// Range ses enfants en colonnes de même largeur : autant de colonnes que la largeur le permet
/// (au moins <see cref="MinColumnWidth"/> chacune, au plus <see cref="MaxColumns"/>).
/// Écran externe du Z Fold → 1 ou 2 colonnes ; écran interne déplié → 2 à 4 colonnes.
/// La dernière ligne incomplète s'étire sur toute la largeur.
/// </summary>
/// <remarks>
/// Chaque enfant est mesuré une seule fois par passe, dans <c>Measure</c>, avec exactement la largeur
/// qu'il recevra ; <c>ArrangeChildren</c> ne fait que placer (aucune nouvelle mesure). Mesurer de nouveau
/// pendant le placement, avec une autre largeur, relançait la mise en page en boucle
/// (« Layout cycle detected » sous Windows, fermeture de l'application sous Android en 1.2.2).
/// </remarks>
public class ResponsiveColumns : Layout
{
    public static readonly BindableProperty MinColumnWidthProperty = BindableProperty.Create(nameof(MinColumnWidth), typeof(double), typeof(ResponsiveColumns), 300.0,
        propertyChanged: (b, _, _) => ((ResponsiveColumns)b).InvalidateMeasure());
    public static readonly BindableProperty MaxColumnsProperty = BindableProperty.Create(nameof(MaxColumns), typeof(int), typeof(ResponsiveColumns), 4,
        propertyChanged: (b, _, _) => ((ResponsiveColumns)b).InvalidateMeasure());
    public static readonly BindableProperty SpacingProperty = BindableProperty.Create(nameof(Spacing), typeof(double), typeof(ResponsiveColumns), 10.0,
        propertyChanged: (b, _, _) => ((ResponsiveColumns)b).InvalidateMeasure());

    public double MinColumnWidth { get => (double)GetValue(MinColumnWidthProperty); set => SetValue(MinColumnWidthProperty, value); }
    public int MaxColumns { get => (int)GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
    public double Spacing { get => (double)GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    protected override ILayoutManager CreateLayoutManager() => new Manager(this);

    private sealed class Manager(ResponsiveColumns layout) : ILayoutManager
    {
        private int Columns(double width, int count)
        {
            if (double.IsInfinity(width) || double.IsNaN(width) || width <= 0 || count <= 1) return 1;
            var n = (int)Math.Floor((width + layout.Spacing) / (layout.MinColumnWidth + layout.Spacing));
            n = Math.Clamp(n, 1, Math.Max(1, layout.MaxColumns));
            // Équilibre les lignes : 6 éléments sur 4 colonnes possibles → 3 + 3 plutôt que 4 + 2.
            var rows = (int)Math.Ceiling(count / (double)n);
            return Math.Max(1, Math.Min(n, (int)Math.Ceiling(count / (double)rows)));
        }

        private List<IView> Visible() => layout.Where(v => v.Visibility != Visibility.Collapsed).ToList();

        /// <summary>Largeur attribuée à chaque élément de la ligne qui commence à <paramref name="start"/>.</summary>
        private double ItemWidth(double width, int cols, int start, int count)
        {
            var inRow = Math.Min(cols, count - start);
            return Math.Max(0, (width - layout.Spacing * (inRow - 1)) / inRow);
        }

        public Size Measure(double widthConstraint, double heightConstraint)
        {
            var pad = layout.Padding;
            var children = Visible();
            // Largeur non contrainte (cas d'un ScrollView sur Android) : on ne réclame qu'une colonne minimale,
            // sinon le contenu le plus large (ex. une rangée de boutons) élargirait toute la page au-delà de l'écran.
            var width = double.IsInfinity(widthConstraint) || double.IsNaN(widthConstraint)
                ? layout.MinColumnWidth
                : Math.Max(0, widthConstraint - pad.HorizontalThickness);
            var cols = Columns(width, children.Count);
            double total = 0;
            for (var start = 0; start < children.Count; start += cols)
            {
                var w = ItemWidth(width, cols, start, children.Count);
                double rowH = 0;
                for (var i = start; i < Math.Min(start + cols, children.Count); i++)
                    rowH = Math.Max(rowH, children[i].Measure(w, double.PositiveInfinity).Height);
                total += rowH + (start > 0 ? layout.Spacing : 0);
            }
            return new Size(width + pad.HorizontalThickness, total + pad.VerticalThickness);
        }

        public Size ArrangeChildren(Rect bounds)
        {
            var pad = layout.Padding;
            var width = Math.Max(0, bounds.Width - pad.HorizontalThickness);
            var children = Visible();
            var cols = Columns(width, children.Count);
            var y = bounds.Y + pad.Top;
            for (var start = 0; start < children.Count; start += cols)
            {
                var w = ItemWidth(width, cols, start, children.Count);
                var end = Math.Min(start + cols, children.Count);
                double rowH = 0;
                for (var i = start; i < end; i++) rowH = Math.Max(rowH, children[i].DesiredSize.Height);
                for (var i = start; i < end; i++)
                    children[i].Arrange(new Rect(bounds.X + pad.Left + (i - start) * (w + layout.Spacing), y, w, rowH));
                y += rowH + layout.Spacing;
            }
            return new Size(bounds.Width, Math.Max(0, y - layout.Spacing - bounds.Y + pad.Bottom));
        }
    }
}

using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace CryptoFolio.App.Controls;

public sealed record ChartSlice(string Label, double Value, Color Color, string ValueText);

public sealed record ChartPoint(DateTime X, double Y);

public static class ChartPalette
{
    public static readonly Color[] Colors =
    [
        Color.FromRgb(0xF7, 0x93, 0x1A), // orange BTC
        Color.FromRgb(0x62, 0x7E, 0xEA), // bleu ETH
        Color.FromRgb(0x14, 0xF1, 0x95), // vert SOL
        Color.FromRgb(0x00, 0xB4, 0xD8),
        Color.FromRgb(0xE0, 0x5A, 0x9B),
        Color.FromRgb(0xF2, 0xC9, 0x4C),
        Color.FromRgb(0x9B, 0x6B, 0xF2),
        Color.FromRgb(0x4C, 0xC3, 0x8A),
        Color.FromRgb(0xEF, 0x6F, 0x6C),
        Color.FromRgb(0x8D, 0x99, 0xAE),
    ];

    public static Color At(int i) => Colors[i % Colors.Length];
}

internal static class ChartText
{
    private static readonly Typeface Face = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface Bold = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public static FormattedText Make(Visual v, string text, double size, Brush brush, bool bold = false) =>
        new(text, CryptoFolio.Core.Localization.Loc.Culture, FlowDirection.LeftToRight, bold ? Bold : Face, size, brush, VisualTreeHelper.GetDpi(v).PixelsPerDip);

    // Couleurs du thème actif (CryptoFolio.App.Services.Themes).
    public static Brush Primary => Services.ThemeManager.BrushOf(Services.Themes.Current.Text);
    public static Brush Secondary => Services.ThemeManager.BrushOf(Services.Themes.Current.TextDim);
    public static Brush Grid => Services.ThemeManager.BrushOf(Services.Themes.Current.Stroke);
    public static Brush Tooltip => Services.ThemeManager.BrushOf(Services.Themes.Current.SurfaceHigh);

    public static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }
}

/// <summary>Graphique en anneau (répartition du portefeuille). Le survol affiche le détail au centre.</summary>
public sealed class DonutChart : FrameworkElement
{
    public static readonly DependencyProperty SlicesProperty = DependencyProperty.Register(nameof(Slices), typeof(IReadOnlyList<ChartSlice>), typeof(DonutChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CenterTitleProperty = DependencyProperty.Register(nameof(CenterTitle), typeof(string), typeof(DonutChart),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CenterValueProperty = DependencyProperty.Register(nameof(CenterValue), typeof(string), typeof(DonutChart),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<ChartSlice>? Slices { get => (IReadOnlyList<ChartSlice>?)GetValue(SlicesProperty); set => SetValue(SlicesProperty, value); }
    public string CenterTitle { get => (string)GetValue(CenterTitleProperty); set => SetValue(CenterTitleProperty, value); }
    public string CenterValue { get => (string)GetValue(CenterValueProperty); set => SetValue(CenterValueProperty, value); }

    private int _hover = -1;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var idx = HitSlice(e.GetPosition(this));
        if (idx != _hover) { _hover = idx; InvalidateVisual(); }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _hover = -1;
        InvalidateVisual();
    }

    private (Point c, double r, double thickness) Geometry()
    {
        var r = Math.Max(0, Math.Min(ActualWidth, ActualHeight) / 2 - 6);
        return (new Point(ActualWidth / 2, ActualHeight / 2), r, Math.Max(14, r * 0.28));
    }

    private int HitSlice(Point p)
    {
        var slices = Slices;
        if (slices is null || slices.Count == 0) return -1;
        var (c, r, th) = Geometry();
        var dx = p.X - c.X; var dy = p.Y - c.Y;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < r - th - 4 || dist > r + 6) return -1;
        var angle = (Math.Atan2(dy, dx) * 180 / Math.PI + 90 + 360) % 360;
        var total = slices.Sum(s => s.Value);
        double acc = 0;
        for (var i = 0; i < slices.Count; i++)
        {
            acc += slices[i].Value / total * 360;
            if (angle <= acc) return i;
        }
        return -1;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // zone de survol
        var slices = Slices;
        var (c, r, th) = Geometry();
        if (r <= 0) return;
        var total = slices?.Sum(s => s.Value) ?? 0;

        if (slices is null || total <= 0)
        {
            dc.DrawEllipse(null, new Pen(ChartText.Grid, th), c, r - th / 2, r - th / 2);
        }
        else
        {
            double start = -90;
            for (var i = 0; i < slices.Count; i++)
            {
                var sweep = slices[i].Value / total * 360;
                var hovered = i == _hover;
                var radius = hovered ? r + 4 : r;
                DrawArc(dc, c, radius - th / 2, start, sweep, new SolidColorBrush(slices[i].Color) { Opacity = _hover < 0 || hovered ? 1 : 0.45 }, hovered ? th + 4 : th);
                start += sweep;
            }
        }

        string title = CenterTitle, value = CenterValue;
        if (_hover >= 0 && slices is not null && _hover < slices.Count)
        {
            var s = slices[_hover];
            title = s.Label;
            value = (s.Value / total).ToString("P1", CryptoFolio.Core.Localization.Loc.Culture) + "\n" + s.ValueText;
        }
        var t1 = ChartText.Make(this, title ?? "", 13, ChartText.Secondary);
        var t2 = ChartText.Make(this, value ?? "", Math.Clamp(r * 0.16, 13, 24), ChartText.Primary, bold: true);
        t2.TextAlignment = TextAlignment.Center;
        t1.TextAlignment = TextAlignment.Center;
        var h = t1.Height + t2.Height + 2;
        dc.DrawText(t1, new Point(c.X, c.Y - h / 2));
        dc.DrawText(t2, new Point(c.X, c.Y - h / 2 + t1.Height + 2));
    }

    private static void DrawArc(DrawingContext dc, Point c, double r, double startDeg, double sweepDeg, Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        if (sweepDeg >= 359.99)
        {
            dc.DrawEllipse(null, pen, c, r, r);
            return;
        }
        var gap = sweepDeg > 2 ? 0.8 : 0; // petit espace entre les parts
        double a0 = (startDeg + gap / 2) * Math.PI / 180, a1 = (startDeg + sweepDeg - gap / 2) * Math.PI / 180;
        var p0 = new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0));
        var p1 = new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1));
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(p0, false, false);
            ctx.ArcTo(p1, new Size(r, r), 0, sweepDeg - gap > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }
}

/// <summary>Courbe d'évolution (valeur du portefeuille et coût de revient). Le survol affiche la valeur du point le plus proche.</summary>
public sealed class LineChart : FrameworkElement
{
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(nameof(Points), typeof(IReadOnlyList<ChartPoint>), typeof(LineChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SecondaryPointsProperty = DependencyProperty.Register(nameof(SecondaryPoints), typeof(IReadOnlyList<ChartPoint>), typeof(LineChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(nameof(Unit), typeof(string), typeof(LineChart),
        new FrameworkPropertyMetadata("$", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EmptyTextProperty = DependencyProperty.Register(nameof(EmptyText), typeof(string), typeof(LineChart),
        new FrameworkPropertyMetadata(CryptoFolio.Core.Localization.Loc.T("Pas encore d'historique."), FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<ChartPoint>? Points { get => (IReadOnlyList<ChartPoint>?)GetValue(PointsProperty); set => SetValue(PointsProperty, value); }
    public IReadOnlyList<ChartPoint>? SecondaryPoints { get => (IReadOnlyList<ChartPoint>?)GetValue(SecondaryPointsProperty); set => SetValue(SecondaryPointsProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string EmptyText { get => (string)GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }

    private static Color Line => Services.ThemeManager.ColorOf(Services.Themes.Current.Accent);
    private static Brush SecondaryBrush => Services.ThemeManager.BrushOf(Services.Themes.Current.Warning);
    private Point? _mouse;

    protected override void OnMouseMove(MouseEventArgs e) { _mouse = e.GetPosition(this); InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { _mouse = null; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var pts = Points;
        if (pts is null || pts.Count < 2)
        {
            var t = ChartText.Make(this, EmptyText, 13, ChartText.Secondary);
            t.TextAlignment = TextAlignment.Center;
            dc.DrawText(t, new Point(ActualWidth / 2, ActualHeight / 2 - t.Height / 2));
            return;
        }
        var sec = SecondaryPoints ?? [];

        const double left = 70, right = 12, top = 10, bottom = 26;
        var plot = new Rect(left, top, Math.Max(10, ActualWidth - left - right), Math.Max(10, ActualHeight - top - bottom));

        var all = pts.Concat(sec).ToList();
        double minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
        var pad = Math.Max((maxY - minY) * 0.08, Math.Abs(maxY) * 0.01 + 1e-9);
        minY -= pad; maxY += pad;
        var minX = pts.Min(p => p.X).Ticks; var maxX = pts.Max(p => p.X).Ticks;
        if (maxX == minX) maxX = minX + TimeSpan.TicksPerDay;

        Point Map(ChartPoint p) => new(plot.Left + (p.X.Ticks - minX) / (double)(maxX - minX) * plot.Width,
                                        plot.Bottom - (p.Y - minY) / (maxY - minY) * plot.Height);

        // Grille horizontale + étiquettes
        var gridPen = new Pen(ChartText.Grid, 1);
        for (var i = 0; i <= 4; i++)
        {
            var y = plot.Top + plot.Height * i / 4;
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            var v = maxY - (maxY - minY) * i / 4;
            var label = ChartText.Make(this, Short(v), 11, ChartText.Secondary);
            dc.DrawText(label, new Point(plot.Left - label.Width - 8, y - label.Height / 2));
        }
        // Dates : début, milieu, fin
        foreach (var (frac, align) in new[] { (0.0, TextAlignment.Left), (0.5, TextAlignment.Center), (1.0, TextAlignment.Right) })
        {
            var d = new DateTime(minX + (long)((maxX - minX) * frac));
            var label = ChartText.Make(this, d.ToLocalTime().ToString(CryptoFolio.Core.Localization.Loc.T("dd MMM yy"), CryptoFolio.Core.Localization.Loc.Culture), 11, ChartText.Secondary);
            label.TextAlignment = align;
            dc.DrawText(label, new Point(plot.Left + plot.Width * frac, plot.Bottom + 6));
        }

        // Coût de revient (pointillés)
        if (sec.Count >= 2)
            dc.DrawGeometry(null, new Pen(SecondaryBrush, 1.5) { DashStyle = DashStyles.Dash }, Polyline(sec.Select(Map).ToList(), false, plot));

        // Valeur : zone dégradée + ligne
        var mapped = pts.Select(Map).ToList();
        var fill = new LinearGradientBrush(Color.FromArgb(0x55, Line.R, Line.G, Line.B), Color.FromArgb(0x00, Line.R, Line.G, Line.B), 90);
        dc.DrawGeometry(fill, null, Polyline(mapped, true, plot));
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Line), 2) { LineJoin = PenLineJoin.Round }, Polyline(mapped, false, plot));

        // Survol
        if (_mouse is { } m && plot.Contains(m))
        {
            var i = Enumerable.Range(0, mapped.Count).MinBy(k => Math.Abs(mapped[k].X - m.X));
            var p = mapped[i];
            dc.DrawLine(new Pen(ChartText.Secondary, 1) { DashStyle = DashStyles.Dot }, new Point(p.X, plot.Top), new Point(p.X, plot.Bottom));
            dc.DrawEllipse(new SolidColorBrush(Line), new Pen(Brushes.White, 1.5), p, 4.5, 4.5);
            var text = pts[i].X.ToLocalTime().ToString(CryptoFolio.Core.Localization.Loc.T("dd/MM/yyyy HH:mm"), CryptoFolio.Core.Localization.Loc.Culture) + $"\n{pts[i].Y.ToString("N2", CryptoFolio.Core.Localization.Loc.Culture)} {Unit}";
            var secNear = sec.Count > 0 ? sec.MinBy(s => Math.Abs((s.X - pts[i].X).Ticks)) : null;
            if (secNear is not null) text += "\n" + CryptoFolio.Core.Localization.Loc.F("Coût : {0} {1}", secNear.Y.ToString("N2", CryptoFolio.Core.Localization.Loc.Culture), Unit);
            var ft = ChartText.Make(this, text, 12, ChartText.Primary);
            var box = new Rect(p.X + 10, Math.Max(plot.Top, p.Y - ft.Height - 14), ft.Width + 16, ft.Height + 10);
            if (box.Right > ActualWidth) box.X = p.X - box.Width - 10;
            dc.DrawRoundedRectangle(ChartText.Tooltip, new Pen(ChartText.Grid, 1), box, 6, 6);
            dc.DrawText(ft, new Point(box.X + 8, box.Y + 5));
        }
    }

    private static StreamGeometry Polyline(IReadOnlyList<Point> pts, bool closeToBottom, Rect plot)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(closeToBottom ? new Point(pts[0].X, plot.Bottom) : pts[0], closeToBottom, closeToBottom);
            if (closeToBottom) ctx.LineTo(pts[0], true, true);
            ctx.PolyLineTo(pts.Skip(1).ToList(), true, true);
            if (closeToBottom) ctx.LineTo(new Point(pts[^1].X, plot.Bottom), true, true);
        }
        g.Freeze();
        return g;
    }

    private string Short(double v)
    {
        var a = Math.Abs(v);
        var s = a >= 1_000_000 ? (v / 1_000_000).ToString("0.##", CryptoFolio.Core.Localization.Loc.Culture) + " M"
              : a >= 10_000 ? (v / 1000).ToString("0.#", CryptoFolio.Core.Localization.Loc.Culture) + " k"
              : v.ToString(a >= 100 ? "N0" : "N2", CryptoFolio.Core.Localization.Loc.Culture);
        return s + " " + Unit;
    }
}

/// <summary>Mini-courbe (7 jours) d'une ligne du classement : verte si la période finit en hausse, rouge sinon.</summary>
public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(nameof(Values), typeof(IReadOnlyList<double>), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Values { get => (IReadOnlyList<double>?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var v = Values;
        if (v is null || v.Count < 2 || ActualWidth < 4 || ActualHeight < 4) return;
        double min = v.Min(), max = v.Max();
        if (max - min < 1e-12) max = min + 1;
        var up = v[^1] >= v[0];
        var brush = up ? ViewModels.Tone.Positive : ViewModels.Tone.Negative;
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            for (var i = 0; i < v.Count; i++)
            {
                var p = new Point(i * (ActualWidth - 1) / (v.Count - 1), (ActualHeight - 2) - (v[i] - min) / (max - min) * (ActualHeight - 4) + 1);
                if (i == 0) ctx.BeginFigure(p, false, false); else ctx.LineTo(p, true, true);
            }
        }
        g.Freeze();
        dc.DrawGeometry(null, new Pen(brush, 1.4) { LineJoin = PenLineJoin.Round }, g);
    }
}
using System.Globalization;
using Microsoft.Maui.Graphics;
using T = CryptoFolio.Mobile.Services.ThemeColors;

namespace CryptoFolio.Mobile.Controls;

public sealed record ChartSlice(string Label, double Value, Color Color, string ValueText);

public sealed record ChartPoint(DateTime X, double Y);

/// <summary>Graphique en anneau (répartition). Toucher une part affiche son détail au centre.</summary>
public sealed class DonutChart : GraphicsView, IDrawable
{
    public static readonly BindableProperty SlicesProperty = BindableProperty.Create(nameof(Slices), typeof(IReadOnlyList<ChartSlice>), typeof(DonutChart), null,
        propertyChanged: (b, _, _) => { var c = (DonutChart)b; c._selected = -1; c.Invalidate(); });
    public static readonly BindableProperty CenterValueProperty = BindableProperty.Create(nameof(CenterValue), typeof(string), typeof(DonutChart), "",
        propertyChanged: (b, _, _) => ((DonutChart)b).Invalidate());

    public IReadOnlyList<ChartSlice>? Slices { get => (IReadOnlyList<ChartSlice>?)GetValue(SlicesProperty); set => SetValue(SlicesProperty, value); }
    public string CenterValue { get => (string)GetValue(CenterValueProperty); set => SetValue(CenterValueProperty, value); }

    private int _selected = -1;
    private RectF _last;

    public DonutChart()
    {
        Drawable = this;
        StartInteraction += (_, e) =>
        {
            var idx = Hit(e.Touches[0]);
            _selected = idx == _selected ? -1 : idx;
            Invalidate();
        };
    }

    private (PointF c, float r, float th) Geo(RectF rect)
    {
        var r = Math.Min(rect.Width, rect.Height) / 2f - 6;
        return (new PointF(rect.Center.X, rect.Center.Y), r, Math.Max(16, r * 0.28f));
    }

    private int Hit(PointF p)
    {
        var slices = Slices;
        if (slices is null || slices.Count == 0) return -1;
        var (c, r, th) = Geo(_last);
        var dx = p.X - c.X; var dy = p.Y - c.Y;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < r - th - 10 || dist > r + 14) return -1;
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

    public void Draw(ICanvas canvas, RectF rect)
    {
        // Android refuse les zones de texte de largeur négative : pendant la mise en page initiale
        // la vue peut être minuscule. On ne dessine qu'à partir d'une taille raisonnable, et jamais
        // une erreur de dessin ne doit fermer l'application.
        if (rect.Width < 120 || rect.Height < 120) return;
        try { DrawCore(canvas, rect); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    private void DrawCore(ICanvas canvas, RectF rect)
    {
        _last = rect;
        var slices = Slices;
        var (c, r, th) = Geo(rect);
        if (r <= th + 8) return;
        var total = slices?.Sum(s => s.Value) ?? 0;
        canvas.StrokeLineCap = LineCap.Butt;

        if (slices is null || total <= 0)
        {
            canvas.StrokeColor = T.Color(T.Theme.Stroke);
            canvas.StrokeSize = th;
            canvas.DrawCircle(c, r - th / 2);
        }
        else
        {
            float start = 0; // MAUI : 0° = 3 h, sens antihoraire → on part de 12 h en sens horaire
            for (var i = 0; i < slices.Count; i++)
            {
                var sweep = (float)(slices[i].Value / total * 360);
                var sel = i == _selected;
                var rr = (sel ? r + 4 : r) - th / 2;
                canvas.StrokeColor = slices[i].Color.WithAlpha(_selected < 0 || sel ? 1f : 0.4f);
                canvas.StrokeSize = sel ? th + 4 : th;
                var gap = sweep > 2 ? 0.8f : 0f;
                if (sweep >= 359.9f) canvas.DrawCircle(c, rr);
                else
                {
                    // DrawArc : angles en degrés, 0 = droite, positif = antihoraire.
                    var a0 = 90 - start - gap / 2;
                    var a1 = 90 - (start + sweep) + gap / 2;
                    canvas.DrawArc(c.X - rr, c.Y - rr, rr * 2, rr * 2, a0, a1, true, false);
                }
                start += sweep;
            }
        }

        string title = "Total", value = CenterValue;
        if (_selected >= 0 && slices is not null && _selected < slices.Count)
        {
            title = slices[_selected].Label;
            value = (slices[_selected].Value / total).ToString("P1", CultureInfo.CurrentCulture) + "\n" + slices[_selected].ValueText;
        }
        canvas.FontColor = T.Color(T.Theme.TextDim);
        canvas.FontSize = 13;
        canvas.DrawString(title, c.X - r, c.Y - 34, r * 2, 20, HorizontalAlignment.Center, VerticalAlignment.Center);
        canvas.FontColor = T.Color(T.Theme.Text);
        canvas.FontSize = Math.Clamp(r * 0.15f, 13, 22);
        canvas.Font = new Microsoft.Maui.Graphics.Font("OpenSansSemibold");
        canvas.DrawString(value, c.X - r + th, c.Y - 14, (r - th) * 2, 56, HorizontalAlignment.Center, VerticalAlignment.Top);
        canvas.Font = Microsoft.Maui.Graphics.Font.Default;
    }
}

/// <summary>Courbe d'évolution. Glisser le doigt affiche la valeur du point le plus proche.</summary>
public sealed class LineChart : GraphicsView, IDrawable
{
    public static readonly BindableProperty PointsProperty = BindableProperty.Create(nameof(Points), typeof(IReadOnlyList<ChartPoint>), typeof(LineChart), null,
        propertyChanged: (b, _, _) => ((LineChart)b).Invalidate());
    public static readonly BindableProperty SecondaryPointsProperty = BindableProperty.Create(nameof(SecondaryPoints), typeof(IReadOnlyList<ChartPoint>), typeof(LineChart), null,
        propertyChanged: (b, _, _) => ((LineChart)b).Invalidate());
    public static readonly BindableProperty UnitProperty = BindableProperty.Create(nameof(Unit), typeof(string), typeof(LineChart), "$",
        propertyChanged: (b, _, _) => ((LineChart)b).Invalidate());

    public IReadOnlyList<ChartPoint>? Points { get => (IReadOnlyList<ChartPoint>?)GetValue(PointsProperty); set => SetValue(PointsProperty, value); }
    public IReadOnlyList<ChartPoint>? SecondaryPoints { get => (IReadOnlyList<ChartPoint>?)GetValue(SecondaryPointsProperty); set => SetValue(SecondaryPointsProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }

    /// <summary>Texte affiché quand il n'y a pas assez de points.</summary>
    public string EmptyText { get; set; } = Core.Localization.Loc.T("L'historique se construit à chaque mise à jour des cours.");

    private static Color Line => T.Color(T.Theme.Accent);
    private PointF? _touch;

    public LineChart()
    {
        Drawable = this;
        StartInteraction += (_, e) => { _touch = e.Touches[0]; Invalidate(); };
        DragInteraction += (_, e) => { _touch = e.Touches[0]; Invalidate(); };
        EndInteraction += (_, _) => { _touch = null; Invalidate(); };
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        if (rect.Width < 160 || rect.Height < 80) return; // voir DonutChart.Draw
        try { DrawCore(canvas, rect); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    private void DrawCore(ICanvas canvas, RectF rect)
    {
        var pts = Points;
        var dim = T.Color(T.Theme.TextDim);
        if (pts is null || pts.Count < 2)
        {
            canvas.FontColor = dim;
            canvas.FontSize = 13;
            canvas.DrawString(EmptyText, rect, HorizontalAlignment.Center, VerticalAlignment.Center);
            return;
        }
        var sec = SecondaryPoints ?? [];
        const float left = 58, right = 8, top = 8, bottom = 22;
        var plot = new RectF(rect.X + left, rect.Y + top, Math.Max(10, rect.Width - left - right), Math.Max(10, rect.Height - top - bottom));

        var all = pts.Concat(sec).ToList();
        double minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
        var pad = Math.Max((maxY - minY) * 0.08, Math.Abs(maxY) * 0.01 + 1e-9);
        minY -= pad; maxY += pad;
        long minX = pts.Min(p => p.X).Ticks, maxX = pts.Max(p => p.X).Ticks;
        if (maxX == minX) maxX = minX + TimeSpan.TicksPerDay;

        PointF Map(ChartPoint p) => new((float)(plot.Left + (p.X.Ticks - minX) / (double)(maxX - minX) * plot.Width),
                                        (float)(plot.Bottom - (p.Y - minY) / (maxY - minY) * plot.Height));

        canvas.FontSize = 10;
        canvas.FontColor = dim;
        canvas.StrokeColor = T.Color(T.Theme.Stroke);
        canvas.StrokeSize = 1;
        for (var i = 0; i <= 3; i++)
        {
            var y = plot.Top + plot.Height * i / 3;
            canvas.DrawLine(plot.Left, y, plot.Right, y);
            var v = maxY - (maxY - minY) * i / 3;
            canvas.DrawString(Short(v), rect.X, y - 8, left - 6, 16, HorizontalAlignment.Right, VerticalAlignment.Center);
        }
        var d0 = new DateTime(minX).ToLocalTime().ToString("dd MMM", CultureInfo.CurrentCulture);
        var d1 = new DateTime(maxX).ToLocalTime().ToString("dd MMM", CultureInfo.CurrentCulture);
        canvas.DrawString(d0, plot.Left, plot.Bottom + 4, 80, 16, HorizontalAlignment.Left, VerticalAlignment.Top);
        canvas.DrawString(d1, plot.Right - 80, plot.Bottom + 4, 80, 16, HorizontalAlignment.Right, VerticalAlignment.Top);

        if (sec.Count >= 2)
        {
            canvas.StrokeColor = T.Color(T.Theme.Warning).WithAlpha(0.75f);
            canvas.StrokeSize = 1.5f;
            canvas.StrokeDashPattern = [4, 3];
            var sp = new PathF();
            var ms = sec.Select(Map).ToList();
            sp.MoveTo(ms[0]);
            foreach (var p in ms.Skip(1)) sp.LineTo(p);
            canvas.DrawPath(sp);
            canvas.StrokeDashPattern = null;
        }

        var mapped = pts.Select(Map).ToList();
        var area = new PathF();
        area.MoveTo(mapped[0].X, plot.Bottom);
        foreach (var p in mapped) area.LineTo(p);
        area.LineTo(mapped[^1].X, plot.Bottom);
        area.Close();
        canvas.SetFillPaint(new LinearGradientPaint([new PaintGradientStop(0, Line.WithAlpha(0.35f)), new PaintGradientStop(1, Line.WithAlpha(0f))],
            new Point(0, 0), new Point(0, 1)), plot);
        canvas.FillPath(area);

        var line = new PathF();
        line.MoveTo(mapped[0]);
        foreach (var p in mapped.Skip(1)) line.LineTo(p);
        canvas.StrokeColor = Line;
        canvas.StrokeSize = 2;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.DrawPath(line);

        if (_touch is { } t)
        {
            var i = Enumerable.Range(0, mapped.Count).MinBy(k => Math.Abs(mapped[k].X - t.X));
            var p = mapped[i];
            canvas.StrokeColor = dim;
            canvas.StrokeSize = 1;
            canvas.DrawLine(p.X, plot.Top, p.X, plot.Bottom);
            canvas.FillColor = Line;
            canvas.FillCircle(p, 5);
            var text = $"{pts[i].X.ToLocalTime().ToString(Core.Localization.Loc.T("dd/MM/yyyy"), CultureInfo.CurrentCulture)}  {pts[i].Y.ToString("N2", CultureInfo.CurrentCulture)} {Unit}";
            var w = 210f;
            var x = Math.Clamp(p.X - w / 2, rect.X, rect.Right - w);
            canvas.FillColor = T.Color(T.Theme.SurfaceHigh).WithAlpha(0.95f);
            canvas.FillRoundedRectangle(x, rect.Y, w, 24, 6);
            canvas.FontColor = T.Color(T.Theme.Text);
            canvas.FontSize = 12;
            canvas.DrawString(text, x, rect.Y, w, 24, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }

    private string Short(double v)
    {
        var a = Math.Abs(v);
        var s = a >= 1_000_000 ? (v / 1_000_000).ToString("0.##", CultureInfo.CurrentCulture) + " M"
              : a >= 10_000 ? (v / 1000).ToString("0.#", CultureInfo.CurrentCulture) + " k"
              : v.ToString(a >= 100 ? "N0" : "N2", CultureInfo.CurrentCulture);
        return s + " " + Unit;
    }
}

/// <summary>Mini-courbe 7 jours d'une ligne du classement (verte si la période finit en hausse).</summary>
public sealed class Sparkline : GraphicsView, IDrawable
{
    public static readonly BindableProperty ValuesProperty = BindableProperty.Create(nameof(Values), typeof(IReadOnlyList<double>), typeof(Sparkline), null,
        propertyChanged: (b, _, _) => ((Sparkline)b).Invalidate());

    public IReadOnlyList<double>? Values { get => (IReadOnlyList<double>?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }

    public Sparkline()
    {
        Drawable = this;
        InputTransparent = true;
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var v = Values;
        if (v is null || v.Count < 2 || rect.Width < 8 || rect.Height < 8) return;
        try
        {
            double min = v.Min(), max = v.Max();
            if (max - min < 1e-12) max = min + 1;
            var path = new PathF();
            for (var i = 0; i < v.Count; i++)
            {
                var x = rect.X + (float)(i * (rect.Width - 1) / (v.Count - 1));
                var y = rect.Y + (float)(rect.Height - 2 - (v[i] - min) / (max - min) * (rect.Height - 4)) + 1;
                if (i == 0) path.MoveTo(x, y); else path.LineTo(x, y);
            }
            canvas.StrokeColor = T.Color(v[^1] >= v[0] ? T.Theme.Positive : T.Theme.Negative);
            canvas.StrokeSize = 1.5f;
            canvas.StrokeLineJoin = LineJoin.Round;
            canvas.DrawPath(path);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }
}
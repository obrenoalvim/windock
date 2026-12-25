using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WinDock.Views;

public enum LensMode { None, Scale, Magnify }

public sealed class LensPanel : Panel
{
    const double ScaleCap = 0.3;

    public static readonly DependencyProperty PointerProperty = Value(nameof(Pointer), double.NaN, FrameworkPropertyMetadataOptions.AffectsArrange);
    public static readonly DependencyProperty AmplitudeProperty = Value(nameof(Amplitude), 0.0, FrameworkPropertyMetadataOptions.AffectsArrange);
    public static readonly DependencyProperty MagnificationProperty = Value(nameof(Magnification), 1.75, FrameworkPropertyMetadataOptions.AffectsArrange);
    public static readonly DependencyProperty RadiusProperty = Value(nameof(Radius), 130.0, FrameworkPropertyMetadataOptions.AffectsArrange);
    public static readonly DependencyProperty GapProperty = Value(nameof(Gap), 8.0, FrameworkPropertyMetadataOptions.AffectsMeasure);
    public static readonly DependencyProperty CornerProperty = Value(nameof(Corner), 22.0, FrameworkPropertyMetadataOptions.AffectsRender);
    public static readonly DependencyProperty StrokeWidthProperty = Value(nameof(StrokeWidth), 1.0, FrameworkPropertyMetadataOptions.AffectsRender);

    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(nameof(Mode), typeof(LensMode), typeof(LensPanel),
        new FrameworkPropertyMetadata(LensMode.Magnify, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty InsetProperty = DependencyProperty.Register(nameof(Inset), typeof(Thickness), typeof(LensPanel),
        new FrameworkPropertyMetadata(new Thickness(12, 10, 12, 12), FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty EdgeProperty = DependencyProperty.Register(nameof(Edge), typeof(DockEdge), typeof(LensPanel),
        new FrameworkPropertyMetadata(DockEdge.Bottom, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty BarBrushProperty = Paint(nameof(BarBrush));
    public static readonly DependencyProperty BarStrokeProperty = Paint(nameof(BarStroke));
    public static readonly DependencyProperty GlowBrushProperty = Paint(nameof(GlowBrush));
    public static readonly DependencyProperty IndicatorBrushProperty = Paint(nameof(IndicatorBrush));
    public static readonly DependencyProperty FocusBrushProperty = Paint(nameof(FocusBrush));
    public static readonly DependencyProperty ShadowBrushProperty = Paint(nameof(ShadowBrush));

    public static readonly DependencyProperty LensProperty = DependencyProperty.RegisterAttached("Lens", typeof(bool), typeof(LensPanel),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static readonly DependencyProperty IndicatorProperty = DependencyProperty.RegisterAttached("Indicator", typeof(int), typeof(LensPanel),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    static readonly Brush Catcher = Frozen(new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)));

    readonly Dictionary<UIElement, ScaleTransform> transforms = [];
    readonly List<(Point Center, int Kind)> indicators = [];

    public double Pointer { get => (double)GetValue(PointerProperty); set => SetValue(PointerProperty, value); }
    public double Amplitude { get => (double)GetValue(AmplitudeProperty); set => SetValue(AmplitudeProperty, value); }
    public double Magnification { get => (double)GetValue(MagnificationProperty); set => SetValue(MagnificationProperty, value); }
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
    public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }
    public double Corner { get => (double)GetValue(CornerProperty); set => SetValue(CornerProperty, value); }
    public double StrokeWidth { get => (double)GetValue(StrokeWidthProperty); set => SetValue(StrokeWidthProperty, value); }
    public LensMode Mode { get => (LensMode)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }
    public Thickness Inset { get => (Thickness)GetValue(InsetProperty); set => SetValue(InsetProperty, value); }
    public DockEdge Edge { get => (DockEdge)GetValue(EdgeProperty); set => SetValue(EdgeProperty, value); }
    public Brush? BarBrush { get => (Brush?)GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }
    public Brush? BarStroke { get => (Brush?)GetValue(BarStrokeProperty); set => SetValue(BarStrokeProperty, value); }
    public Brush? GlowBrush { get => (Brush?)GetValue(GlowBrushProperty); set => SetValue(GlowBrushProperty, value); }
    public Brush? IndicatorBrush { get => (Brush?)GetValue(IndicatorBrushProperty); set => SetValue(IndicatorBrushProperty, value); }
    public Brush? FocusBrush { get => (Brush?)GetValue(FocusBrushProperty); set => SetValue(FocusBrushProperty, value); }
    public Brush? ShadowBrush { get => (Brush?)GetValue(ShadowBrushProperty); set => SetValue(ShadowBrushProperty, value); }

    public static bool GetLens(DependencyObject o) => (bool)o.GetValue(LensProperty);
    public static void SetLens(DependencyObject o, bool value) => o.SetValue(LensProperty, value);
    public static int GetIndicator(DependencyObject o) => (int)o.GetValue(IndicatorProperty);
    public static void SetIndicator(DependencyObject o, int value) => o.SetValue(IndicatorProperty, value);

    public Rect Bar { get; private set; }
    public double BaseLength { get; private set; }

    public event EventHandler? Arranged;

    protected override Size MeasureOverride(Size available)
    {
        var free = new Size(double.PositiveInfinity, double.PositiveInfinity);
        var vertical = DockGeometry.Vertical(Edge);
        double length = 0, thickness = 0;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(free);
            length += Length(child);
            thickness = Math.Max(thickness, Thick(child));
        }
        var inset = Inset;
        length += Gap * Math.Max(0, InternalChildren.Count - 1) + (vertical ? inset.Top + inset.Bottom : inset.Left + inset.Right);
        thickness += vertical ? inset.Left + inset.Right : inset.Top + inset.Bottom;
        BaseLength = length;
        return vertical ? new Size(thickness, length) : new Size(length, thickness);
    }

    double Length(UIElement child) => DockGeometry.Vertical(Edge) ? child.DesiredSize.Height : child.DesiredSize.Width;

    double Thick(UIElement child) => DockGeometry.Vertical(Edge) ? child.DesiredSize.Width : child.DesiredSize.Height;

    protected override Size ArrangeOverride(Size final)
    {
        var children = InternalChildren.Cast<UIElement>().ToList();
        var n = children.Count;
        indicators.Clear();
        if (n == 0)
        {
            Bar = Rect.Empty;
            InvalidateVisual();
            return final;
        }

        var inset = Inset;
        var vertical = DockGeometry.Vertical(Edge);
        var extent = vertical ? final.Width : final.Height;
        var room = vertical ? final.Height : final.Width;
        var (before, after) = vertical ? (inset.Top, inset.Bottom) : (inset.Left, inset.Right);
        var lengths = children.Select(Length).ToArray();
        var lens = children.Select(GetLens).ToArray();
        var baseTotal = lengths.Sum() + Gap * (n - 1);
        var start = Math.Round((room - baseTotal) / 2);
        var barThickness = children.Max(Thick) + (vertical ? inset.Left + inset.Right : inset.Top + inset.Bottom);
        var barStart = DockGeometry.BarStart(Edge, extent, barThickness);
        var anchor = DockGeometry.Anchor(Edge, extent, inset);
        var amplitude = Mode == LensMode.None ? 0 : Amplitude;
        var pointer = Pointer - start;

        var layout = LensMath.Layout(lengths, lens, Gap, pointer, Mode == LensMode.Magnify ? amplitude : 0, Magnification, Radius);
        var hovered = -1;
        if (Mode == LensMode.Scale && amplitude > 0)
            for (var i = 0; i < n; i++)
                if (lens[i] && pointer >= layout.Left[i] && pointer < layout.Left[i] + lengths[i] + Gap) hovered = i;

        for (var i = 0; i < n; i++)
        {
            var child = children[i];
            var length = lengths[i];
            var thick = Thick(child);
            var scale = i == hovered ? 1 + Math.Min(Magnification - 1, ScaleCap) * amplitude : layout.Scale[i];
            var slot = Mode == LensMode.Magnify ? length * layout.Scale[i] : length;
            var at = start + layout.Left[i];
            var across = DockGeometry.Inward(Edge) > 0 ? anchor : anchor - thick;
            child.Arrange(DockGeometry.Oriented(Edge, at + (slot - length) / 2, across, length, thick));
            Transform(child, scale);

            var kind = GetIndicator(child);
            if (kind <= 0) continue;
            var dot = DockGeometry.Dot(Edge, barStart, barThickness, inset);
            indicators.Add((vertical ? new Point(dot, at + slot / 2) : new Point(at + slot / 2, dot), kind));
        }

        var last = n - 1;
        var first = start + layout.Left[0];
        var end = start + layout.Left[last] + (Mode == LensMode.Magnify ? lengths[last] * layout.Scale[last] : lengths[last]);
        Bar = DockGeometry.Oriented(Edge, first - before, barStart, end - first + before + after, barThickness);
        InvalidateVisual();
        Arranged?.Invoke(this, EventArgs.Empty);
        return final;
    }

    void Transform(UIElement child, double scale)
    {
        if (!transforms.TryGetValue(child, out var t))
        {
            t = new ScaleTransform();
            transforms[child] = t;
            child.RenderTransform = t;
        }
        var origin = DockGeometry.Origin(Edge);
        if (child.RenderTransformOrigin != origin) child.RenderTransformOrigin = origin;
        if (t.ScaleX != scale) t.ScaleX = t.ScaleY = scale;
    }

    protected override void OnVisualChildrenChanged(DependencyObject? added, DependencyObject? removed)
    {
        base.OnVisualChildrenChanged(added, removed);
        if (removed is UIElement gone) transforms.Remove(gone);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Bar.IsEmpty) return;
        var bar = Bar;
        var vertical = DockGeometry.Vertical(Edge);
        var corner = Math.Min(Corner, (vertical ? bar.Width : bar.Height) / 2);

        if (Amplitude > 0.01 && Mode != LensMode.None)
            dc.DrawRectangle(Catcher, null, DockGeometry.Catcher(Edge, bar, RenderSize, (bar.Width - Inset.Left - Inset.Right) * (Magnification - 1) + 48));

        if (ShadowBrush is { } shadow)
            for (var k = 1; k <= 3; k++)
            {
                var r = bar;
                r.Inflate(k * 1.5, k * 1.5);
                r.Offset(DockGeometry.ShadowOffset(Edge, k));
                dc.DrawRoundedRectangle(shadow, null, r, corner + k * 1.5, corner + k * 1.5);
            }

        var pen = BarStroke is { } stroke ? new Pen(stroke, StrokeWidth) : null;
        var inner = bar;
        inner.Inflate(-StrokeWidth / 2, -StrokeWidth / 2);
        dc.DrawRoundedRectangle(BarBrush, pen, inner, corner, corner);
        if (GlowBrush is { } glow) dc.DrawRoundedRectangle(glow, null, inner, corner, corner);

        foreach (var (center, kind) in indicators)
        {
            if (kind == 2 && FocusBrush is { } focus)
            {
                var pill = vertical ? new Rect(center.X - 2, center.Y - 7, 4, 14) : new Rect(center.X - 7, center.Y - 2, 14, 4);
                dc.DrawRoundedRectangle(focus, null, pill, 2, 2);
            }
            else if (IndicatorBrush is { } dot)
                dc.DrawEllipse(dot, null, center, 2.2, 2.2);
        }
    }

    static DependencyProperty Value(string name, double value, FrameworkPropertyMetadataOptions options) =>
        DependencyProperty.Register(name, typeof(double), typeof(LensPanel), new FrameworkPropertyMetadata(value, options));

    static DependencyProperty Paint(string name) =>
        DependencyProperty.Register(name, typeof(Brush), typeof(LensPanel), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    static Brush Frozen(Brush b)
    {
        b.Freeze();
        return b;
    }
}

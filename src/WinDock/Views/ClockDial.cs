using System.Windows;
using System.Windows.Media;

namespace WinDock.Views;

public sealed class ClockDial : FrameworkElement
{
    public static readonly DependencyProperty TimeProperty = DependencyProperty.Register(nameof(Time), typeof(DateTime), typeof(ClockDial),
        new FrameworkPropertyMetadata(DateTime.MinValue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty InkProperty = DependencyProperty.Register(nameof(Ink), typeof(Brush), typeof(ClockDial),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowSecondsProperty = DependencyProperty.Register(nameof(ShowSeconds), typeof(bool), typeof(ClockDial),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public DateTime Time
    {
        get => (DateTime)GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    public Brush? Ink
    {
        get => (Brush?)GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    public bool ShowSeconds
    {
        get => (bool)GetValue(ShowSecondsProperty);
        set => SetValue(ShowSecondsProperty, value);
    }

    public static double HourAngle(DateTime time) => (time.Hour % 12 + time.Minute / 60.0) * 30;

    public static double MinuteAngle(DateTime time) => time.Minute * 6.0;

    public static double SecondAngle(DateTime time) => time.Second * 6.0;

    protected override void OnRender(DrawingContext dc)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (Ink is null || size <= 0) return;

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var radius = size / 2 - 0.5;
        dc.DrawEllipse(null, Stroke(0.8), center, radius, radius);

        for (var i = 0; i < 12; i++)
        {
            var main = i % 3 == 0;
            var angle = i * 30.0;
            dc.DrawLine(Stroke(main ? 1.6 : 0.9), Polar(center, radius * (main ? 0.62 : 0.78), angle), Polar(center, radius * 0.9, angle));
        }

        dc.DrawLine(Stroke(2.6), center, Polar(center, radius * 0.5, HourAngle(Time)));
        dc.DrawLine(Stroke(1.6), center, Polar(center, radius * 0.78, MinuteAngle(Time)));
        if (ShowSeconds) dc.DrawLine(Stroke(0.7), center, Polar(center, radius * 0.88, SecondAngle(Time)));
        dc.DrawEllipse(Ink, null, center, 1.8, 1.8);
    }

    Pen Stroke(double width)
    {
        var pen = new Pen(Ink, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    }

    static Point Polar(Point center, double length, double degrees)
    {
        var radians = degrees * Math.PI / 180;
        return new Point(center.X + length * Math.Sin(radians), center.Y - length * Math.Cos(radians));
    }
}

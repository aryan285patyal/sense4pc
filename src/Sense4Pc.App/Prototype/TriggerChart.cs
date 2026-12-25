using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>
/// PROTOTYPE. A Trigger Effect as bars over the trigger's 10 zones of travel: free, hard point and, for
/// Automatic, ticking. The borders can be dragged, and a marker shows how far the trigger is pulled.
/// </summary>
internal sealed class TriggerChart : Control
{
    public static readonly IBrush Ticks = Brush.Parse("#C9A0FF");
    private static readonly IBrush Marker = Brush.Parse("#FFC857");
    private const double Top = 34, Bottom = 26, Side = 10;
    private readonly FakeEffect _e;
    private readonly Session _s;
    private readonly Action _changed;
    private readonly DispatcherTimer _tick = new();
    private bool _beat;
    private int _drag, _hover; // 0 none, 1 start, 2 end

    public TriggerChart(Session session, FakeEffect effect, Action changed)
    {
        (_s, _e, _changed) = (session, effect, changed);
        _tick.Tick += (_, _) => { _beat = !_beat; InvalidateVisual(); };
        session.Pulled += Update;
        AttachedToVisualTree += (_, _) => Update();
        DetachedFromVisualTree += (_, _) => _tick.Stop();
    }

    public bool Ticking => _tick.IsEnabled;

    private bool HasEnd => _e.Kind is Kind.WeaponClick or Kind.Automatic;
    private double X(double zone) => Side + (Bounds.Width - 2 * Side) * zone / 10;

    /// <summary>What the ranges are for each type; the controller can't do anything outside them.</summary>
    public static (int Min, int Max) StartRange(FakeEffect e) => e.Kind switch { Kind.WeaponClick => (2, 7), Kind.Automatic => (1, 8), _ => (0, 9) };
    public static (int Min, int Max) EndRange(FakeEffect e) => (e.Start + 1, e.Kind == Kind.Automatic ? 9 : 8);

    public static void SetStart(FakeEffect e, double zone)
    {
        var (min, max) = StartRange(e);
        e.Start = Math.Clamp((int)Math.Round(zone), min, max);
        SetEnd(e, e.End);
    }

    public static void SetEnd(FakeEffect e, double zone)
    {
        if (e.Kind == Kind.Resistance) return;
        var (min, max) = EndRange(e);
        e.End = Math.Clamp((int)Math.Round(zone), min, max);
    }

    public void Update()
    {
        var past = _e.Kind == Kind.Automatic && _s.Pull * 10 > _e.End;
        _tick.Interval = TimeSpan.FromSeconds(60.0 / _e.RoundsPerMinute / 2);
        if (past != _tick.IsEnabled) _tick.IsEnabled = past;
        if (!past) _beat = false;
        InvalidateVisual();
    }

    private int Near(Point p)
    {
        var start = Math.Abs(p.X - X(_e.Start));
        var end = HasEnd ? Math.Abs(p.X - X(_e.End)) : double.MaxValue;
        return Math.Min(start, end) > 14 ? 0 : start <= end ? 1 : 2;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs a)
    {
        if ((_drag = Near(a.GetPosition(this))) != 0) a.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs a)
    {
        var p = a.GetPosition(this);
        if (_drag == 0)
        {
            _hover = Near(p);
            Cursor = new Cursor(_hover == 0 ? StandardCursorType.Arrow : StandardCursorType.SizeWestEast);
        }
        else
        {
            var before = (_e.Start, _e.End);
            var zone = (p.X - Side) / (Bounds.Width - 2 * Side) * 10;
            if (_drag == 1) SetStart(_e, zone); else SetEnd(_e, zone);
            if (before != (_e.Start, _e.End)) _changed();
            Update();
        }
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs a) { _drag = 0; a.Pointer.Capture(null); }

    public override void Render(DrawingContext g)
    {
        var (w, h) = (Bounds.Width, Bounds.Height);
        var room = h - Top - Bottom;
        g.FillRectangle(Surface, new Rect(Bounds.Size), 6);
        var hardEnd = HasEnd ? _e.End : 10;
        for (var zone = 0; zone < 10; zone++)
        {
            double left = X(zone) + 3, width = X(zone + 1) - X(zone) - 6;
            if (zone < _e.Start || (zone >= hardEnd && _e.Kind != Kind.Automatic))
                g.FillRectangle(Line, new Rect(left, h - Bottom - 3, width, 3), 2);
            else if (zone < hardEnd)
                Bar(g, Accent, left, width, room * _e.Strength / 8, h);
            else
                for (var stripe = 0; stripe < 3; stripe++)
                    Bar(g, Ticks, left + stripe * width / 3, width / 3 - 4, room * _e.TickStrength / 8 * (_beat ? .55 : 1), h);
        }

        Region(g, "Free", 0, _e.Start, Dim);
        Region(g, "Hard point", _e.Start, hardEnd, Accent);
        if (_e.Kind == Kind.WeaponClick) Region(g, "Gives way", hardEnd, 10, Dim);
        if (_e.Kind == Kind.Automatic) Region(g, "Ticks", hardEnd, 10, Ticks);
        Border(g, 1, _e.Start);
        if (HasEnd) Border(g, 2, _e.End);

        Label(g, "Released", Side + 2, h - 20, Dim);
        Label(g, "Fully pulled", w - Side - 68, h - 20, Dim);
        if (_s.Connected) Position(g);
    }

    /// <summary>Where the trigger is right now, always shown: a line through the bars, named by the zone it is in.</summary>
    private void Position(DrawingContext g)
    {
        var travel = _s.Pull * 10;
        var past = HasEnd && travel > _e.End;
        var where = _s.Pull <= 0 ? "Released" : travel <= _e.Start ? "Free" : !past ? "Hard point" : _e.Kind == Kind.Automatic ? "Ticking" : "Past the click";
        var x = X(travel) + (_beat ? -4 : 0);
        var foot = Bounds.Height - Bottom;
        g.DrawLine(new Pen(Marker, 3), new Point(x, Top), new Point(x, foot));
        g.DrawEllipse(Marker, new Pen(Back, 2), new Point(x, foot), 8, 8);
        var label = Format($"{_e.Where}: {where}, {_s.Pull:0%}", Back);
        var left = Math.Clamp(x - label.Width / 2 - 8, 2, Bounds.Width - label.Width - 18);
        g.FillRectangle(Marker, new Rect(left, Top + 6, label.Width + 16, 22), 6);
        g.DrawText(label, new Point(left + 8, Top + 9));
    }

    private static void Bar(DrawingContext g, IBrush brush, double x, double width, double height, double h) =>
        g.FillRectangle(brush, new Rect(x, h - Bottom - height, width, height), 3);

    private void Border(DrawingContext g, int which, int zone)
    {
        var active = _drag == which || (_drag == 0 && _hover == which);
        var x = X(zone);
        g.DrawLine(new Pen(active ? Ink : Dim, 1, DashStyle.Dash), new Point(x, 8), new Point(x, Bounds.Height - Bottom));
        g.FillRectangle(active ? Ink : Dim, new Rect(x - 4, 8, 8, 18), 3);
    }

    private void Region(DrawingContext g, string text, int from, int to, IBrush brush)
    {
        var label = Format(text, brush);
        var width = X(to) - X(from);
        if (width > label.Width + 12) g.DrawText(label, new Point(X(from) + (width - label.Width) / 2, 10));
    }

    private static void Label(DrawingContext g, string text, double x, double y, IBrush brush) => g.DrawText(Format(text, brush), new Point(x, y));

    private static FormattedText Format(string text, IBrush brush) => new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Inter"), 12, brush);
}

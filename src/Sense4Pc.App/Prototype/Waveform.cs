using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>
/// PROTOTYPE. The Haptic Effect's shape, with handles to drag: strength, fades and length, plus the
/// start for a Sound. Sliders beside it show and set the same values.
/// </summary>
internal sealed class Waveform : Control
{
    private enum Handle { None, Start, End, FadeIn, FadeOut, Strength }

    private const double Top = 30, Bottom = 22;
    private readonly FakeEffect _e;
    private readonly bool _editable;
    private readonly Action _changed;
    private double _span;
    private Handle _drag, _hover;

    public Waveform(FakeEffect effect, bool editable, Action changed)
    {
        (_e, _editable, _changed) = (effect, editable, changed);
        ClipToBounds = true;
        FitSpan();
    }

    private bool IsSound => _e.Kind == Kind.Sound;
    private double Middle => Top + (Bounds.Height - Top - Bottom) / 2;
    private double Reach => (Bounds.Height - Top - Bottom) / 2;
    private double X(double ms) => 8 + (Bounds.Width - 16) * ms / _span;
    private double Ms(double x) => Math.Clamp((x - 8) / (Bounds.Width - 16) * _span, 0, _span);
    private double Peak => Middle - Reach * _e.Amplitude;

    /// <summary>A Sound shows whole. A pulse leaves room to drag it longer, and rescales only between drags.</summary>
    public void FitSpan()
    {
        if (_drag == Handle.None)
            _span = IsSound ? _e.Sound!.LengthMs : new double[] { 100, 200, 400, 800, 1600, 3000, 5000 }.First(s => s >= Math.Min(5000, _e.DurationMs * 1.2));
        InvalidateVisual();
    }

    private Point At(Handle handle) => handle switch
    {
        Handle.Start => new(X(_e.StartMs), Middle),
        Handle.End => new(X(_e.StartMs + _e.DurationMs), Middle),
        Handle.FadeIn => new(X(_e.StartMs + _e.AttackMs), Peak),
        Handle.FadeOut => new(X(_e.StartMs + _e.DurationMs - _e.ReleaseMs), Peak),
        _ => new(X(_e.StartMs + (_e.AttackMs + _e.DurationMs - _e.ReleaseMs) / 2), Peak),
    };

    private Handle Near(Point p)
    {
        Handle[] handles = IsSound ? [Handle.FadeIn, Handle.FadeOut, Handle.Start, Handle.End, Handle.Strength] : [Handle.FadeIn, Handle.FadeOut, Handle.End, Handle.Strength];
        var best = handles.Select(h => (h, d: Point.Distance(At(h), p))).MinBy(x => x.d);
        if (best.d < 18) return best.h;
        return Math.Abs(p.Y - Peak) < 8 && p.X > X(_e.StartMs) && p.X < X(_e.StartMs + _e.DurationMs) ? Handle.Strength : Handle.None;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs a)
    {
        if (_editable && (_drag = Near(a.GetPosition(this))) != Handle.None)
            a.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs a)
    {
        var p = a.GetPosition(this);
        if (_drag == Handle.None)
        {
            var hover = _editable ? Near(p) : Handle.None;
            if (hover != _hover) { _hover = hover; InvalidateVisual(); }
            Cursor = new Cursor(hover switch { Handle.None => StandardCursorType.Arrow, Handle.Strength => StandardCursorType.SizeNorthSouth, _ => StandardCursorType.SizeWestEast });
            return;
        }
        var ms = Math.Round(Ms(p.X));
        var end = _e.StartMs + _e.DurationMs;
        switch (_drag)
        {
            case Handle.Strength: _e.Amplitude = Math.Round(Math.Clamp((Middle - p.Y) / Reach, 0, 1), 2); break;
            case Handle.FadeIn: _e.AttackMs = Math.Clamp(ms - _e.StartMs, 0, _e.DurationMs - _e.ReleaseMs); break;
            case Handle.FadeOut: _e.ReleaseMs = Math.Clamp(end - ms, 0, _e.DurationMs - _e.AttackMs); break;
            case Handle.Start: SetStart(_e, ms); break;
            case Handle.End: SetEnd(_e, ms); break;
        }
        InvalidateVisual();
        _changed();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs a)
    {
        if (_drag == Handle.None) return;
        _drag = Handle.None;
        a.Pointer.Capture(null);
        FitSpan();
    }

    /// <summary>Moves the start and leaves the end, unless that would play more than 5 seconds.</summary>
    public static void SetStart(FakeEffect e, double ms)
    {
        var end = e.StartMs + e.DurationMs;
        e.StartMs = Math.Clamp(ms, 0, end - 10);
        SetLength(e, Math.Min(end - e.StartMs, FakeEffect.MaxPlayMs));
    }

    public static void SetEnd(FakeEffect e, double ms) => SetLength(e, ms - e.StartMs);

    public static void SetLength(FakeEffect e, double ms)
    {
        var most = e.Sound is { } sound ? Math.Min(FakeEffect.MaxPlayMs, sound.LengthMs - e.StartMs) : FakeEffect.MaxPlayMs;
        e.DurationMs = Math.Clamp(ms, Math.Min(10, most), most);
        e.ReleaseMs = Math.Min(e.ReleaseMs, e.DurationMs);
        e.AttackMs = Math.Min(e.AttackMs, e.DurationMs - e.ReleaseMs);
    }

    private double Envelope(double ms)
    {
        var t = ms - _e.StartMs;
        if (t < 0 || t > _e.DurationMs) return 0;
        return _e.Amplitude * Math.Min(1, Math.Min(_e.AttackMs > 0 ? t / _e.AttackMs : 1, _e.ReleaseMs > 0 ? (_e.DurationMs - t) / _e.ReleaseMs : 1));
    }

    public override void Render(DrawingContext g)
    {
        g.FillRectangle(Surface, new Rect(Bounds.Size), 6);
        g.DrawLine(new Pen(Line), new Point(8, Middle), new Point(Bounds.Width - 8, Middle));
        if (IsSound) DrawSound(g); else DrawPulse(g);

        double from = X(_e.StartMs), to = X(_e.StartMs + _e.DurationMs);
        var outline = new Pen(Ink, 1.5);
        g.DrawLine(outline, new Point(from, Middle), At(Handle.FadeIn));
        g.DrawLine(outline, At(Handle.FadeIn), At(Handle.FadeOut));
        g.DrawLine(outline, At(Handle.FadeOut), new Point(to, Middle));
        if (_editable)
        {
            foreach (var h in new[] { Handle.Start, Handle.End, Handle.Strength, Handle.FadeIn, Handle.FadeOut })
            {
                if (h == Handle.Start && !IsSound) continue;
                var active = h == _drag || (_drag == Handle.None && h == _hover);
                var p = At(h);
                if (h is Handle.Start or Handle.End) g.FillRectangle(active ? Accent : Ink, new Rect(p.X - 3, p.Y - 16, 6, 32), 3);
                else if (h == Handle.Strength) g.FillRectangle(active ? Accent : Ink, new Rect(p.X - 14, p.Y - 3, 28, 6), 3);
                else g.DrawEllipse(active ? Accent : Ink, null, p, 6, 6);
            }
        }
        var naming = _drag != Handle.None ? _drag : _hover;
        Label(g, naming switch
        {
            Handle.Start => $"Starts at {_e.StartMs / 1000:0.00} s",
            Handle.End => $"Length {Time(_e.DurationMs)}{(_e.DurationMs >= FakeEffect.MaxPlayMs ? ", the longest allowed" : "")}",
            Handle.FadeIn => $"Fade in {Time(_e.AttackMs)}",
            Handle.FadeOut => $"Fade out {Time(_e.ReleaseMs)}",
            Handle.Strength => $"Strength {_e.Amplitude:0%}",
            _ => _editable ? "Drag the handles to shape it" : "",
        }, 12, 7, naming == Handle.None ? Dim : Ink);
        Label(g, "0", 8, Bounds.Height - 19, Dim);
        Label(g, Time(_span), Bounds.Width - 54, Bounds.Height - 19, Dim);
    }

    private static string Time(double ms) => ms >= 1000 ? $"{ms / 1000:0.0#} s" : $"{ms:0} ms";

    private void DrawPulse(DrawingContext g)
    {
        var pen = new Pen(Accent, 1.6);
        Point? last = null;
        double from = X(0), to = X(_e.DurationMs);
        for (var x = from; x <= to; x += .5)
        {
            var ms = (x - 8) / (Bounds.Width - 16) * _span;
            var next = new Point(x, Middle - Reach * Envelope(ms) * Math.Sin(2 * Math.PI * _e.Hertz * ms / 1000));
            if (last is { } l) g.DrawLine(pen, l, next);
            last = next;
        }
    }

    private void DrawSound(DrawingContext g)
    {
        var sound = _e.Sound!;
        var split = sound.Stereo && _e.Parts.Count == 2;
        for (var x = 8.0; x < Bounds.Width - 8; x += 3)
        {
            var i = Math.Min(sound.Left.Length - 1, (int)((x - 8) / (Bounds.Width - 16) * sound.Left.Length));
            var (up, down) = split ? (sound.Left[i], sound.Right[i]) : ((sound.Left[i] + sound.Right[i]) / 2, (sound.Left[i] + sound.Right[i]) / 2);
            var level = Envelope(Ms(x));
            g.FillRectangle(Line, new Rect(x, Middle - Reach * up, 2, Reach * (up + down)));
            if (level > 0) g.FillRectangle(Accent, new Rect(x, Middle - Reach * up * level, 2, Reach * (up + down) * level));
        }
        if (split)
        {
            Label(g, "Left grip", Bounds.Width - 70, Top - 4, Dim);
            Label(g, "Right grip", Bounds.Width - 70, Bounds.Height - Bottom - 18, Dim);
        }
    }

    private static void Label(DrawingContext g, string text, double x, double y, IBrush brush) =>
        g.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Inter"), 12, brush), new Point(x, y));
}

/// <summary>PROTOTYPE. A Trigger Effect as bars: how hard the trigger pushes back in each of its 10 zones.</summary>
internal sealed class TriggerChart(FakeEffect e) : Control
{
    public override void Render(DrawingContext g)
    {
        var (w, h) = (Bounds.Width, Bounds.Height);
        g.FillRectangle(Surface, new Rect(0, 0, w, h), 6);
        for (var zone = 0; zone < 10; zone++)
        {
            var on = zone >= e.Start && (e.Kind == Kind.Resistance || zone < e.End);
            var bar = on ? (h - 40) * e.Strength / 8 : 3;
            g.FillRectangle(on ? Accent : Line, new Rect(8 + (w - 16) * zone / 10 + 3, h - 24 - bar, (w - 16) / 10 - 6, bar), 3);
        }
        void Label(string text, double x) => g.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Inter"), 12, Dim), new Point(x, h - 19));
        Label("Released", 12);
        Label("Fully pulled", w - 76);
        if (e.Kind == Kind.WeaponClick) Label("gives way", 8 + (w - 16) * e.End / 10 + 4);
    }
}

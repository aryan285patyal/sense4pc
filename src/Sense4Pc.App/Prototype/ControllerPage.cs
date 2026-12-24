using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static Sense4Pc.App.Prototype.Shared;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE. One game: the controller, the game's Links, and the editor for the picked one.</summary>
internal static class ControllerPage
{
    private const string Body = "M 118,72 C 150,52 190,54 206,64 L 314,64 C 330,54 370,52 402,72 C 440,98 478,206 482,280 C 484,326 436,336 412,298 C 394,270 380,242 352,242 L 168,242 C 140,242 126,270 108,298 C 84,336 36,326 38,280 C 42,206 80,98 118,72 Z";
    private static readonly IBrush Lit = Brush.Parse("#FFC857");

    public static Control Build(Session s, Window window)
    {
        var top = new Border { Background = Surface, Padding = new Thickness(24, 10), Child = Top(s) };
        if (s.State == FakeState.Loading)
            return Grid_("*", "Auto,*", top.At(0, 0), Loading("Loading GTA V…").Pad(40, 40, 40).At(0, 1));

        // Left: everything the game does. Right: what is picked, next to a small controller, over a wide editor.
        var left = new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = Links(s) };
        var map = new Viewbox { Child = Map(s), Width = 320, Height = 204, VerticalAlignment = VerticalAlignment.Top };
        Control about = s.Adding is { } draft ? Add(s, draft, window) : s.Link is { } picked ? About(s, picked)
            : Text("Pick something on the left to change it, or a part of the controller to see only what it does.", 14, Dim);
        if (about is TextBlock) about.VerticalAlignment = VerticalAlignment.Top;
        var right = Grid_("*", "Auto,*", Grid_("*,Auto", "Auto", about.At(0), map.Pad(28).At(1)).At(0, 0));
        if (s.Adding is null && s.Link is { } link)
            right.Children.Add(Editor(s, link).Pad(0, 18, 0, 0).At(0, 1));
        return Grid_("*", "Auto,Auto,*", top.At(0, 0), Notices(s).At(0, 1), Grid_("400,*", "*", left.At(0), right.Pad(26, 18, 24, 18).At(1)).At(0, 2));
    }

    private static Grid Top(Session s)
    {
        var save = Row(8);
        void Fill()
        {
            save.Children.Clear();
            save.Children.Add(Text(s.Dirty ? "Unsaved changes" : s.Customized ? "Saved" : "Built-in", 13, Dim).Pad(0, 0, 6));
            if (s.Customized && !s.Dirty) save.Children.Add(Button("Reset to Built-in", s.ResetToBuiltIn));
            if (s.Dirty) save.Children.Add(Button("Revert", s.Revert));
            save.Children.Add(Button("Save", () => s.TrySave(), primary: true, enabled: s.Dirty));
        }
        Fill();
        s.Touched += Fill;
        return Grid_("Auto,*,Auto", "Auto",
            Row(16, Button("← All games", () => s.Go(Page.Games)), Text("GTA V", 20, weight: FontWeight.SemiBold)).At(0),
            Row(12, Status(s), SettingsButton(s)).Pad(24).At(1), save.At(2));
    }

    // The controller

    private static Canvas Map(Session s)
    {
        var canvas = new Canvas { Width = 520, Height = 330 };
        void Put(Control shape, double x, double y) { Canvas.SetLeft(shape, x); Canvas.SetTop(shape, y); canvas.Children.Add(shape); }
        canvas.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(Body), Fill = Surface, Stroke = s.Connected ? Dim : Line, StrokeThickness = 2 });
        Border Detail(double w, double h, double r) => new() { Width = w, Height = h, CornerRadius = new CornerRadius(r), BorderBrush = Line, BorderThickness = new Thickness(2) };
        Put(Detail(116, 66, 10), 202, 76);
        Put(Detail(50, 50, 25), 178, 166);
        Put(Detail(50, 50, 25), 292, 166);
        Put(Detail(50, 50, 12), 116, 98);
        Put(Detail(54, 54, 27), 352, 96);

        var timers = new Dictionary<Part, DispatcherTimer>();
        void Spot(Part part, double x, double y, double w, double h, CornerRadius radius)
        {
            var count = s.Links.Count(l => l.Effect.Parts.Contains(part));
            var on = s.Link?.Effect.Parts.Contains(part) ?? s.Part == part;
            var text = new TextBlock { Text = part is Part.L2 or Part.R2 ? $"{part}: {count}" : $"{FakeEffect.PartName(part).Replace(" grip", "")}\n{count}", FontSize = 21, LineHeight = 24, FontWeight = FontWeight.Medium, TextAlignment = TextAlignment.Center, Foreground = on ? Back : Ink };
            // A panel inside the button carries the colours, so hover styling can't hide what is lit.
            var face = new Border { Background = on ? Accent : Line, CornerRadius = radius, BorderThickness = new Thickness(2), BorderBrush = s.Part == part ? Ink : Brushes.Transparent, Child = text };
            text.VerticalAlignment = VerticalAlignment.Center;
            var spot = new Button { Width = w, Height = h, Padding = new Thickness(0), Background = Brushes.Transparent, CornerRadius = radius, Content = face, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
            ToolTip.SetTip(spot, $"{FakeEffect.PartName(part)}: {(count == 1 ? "1 Link" : $"{count} Links")}");
            spot.Click += (_, _) => s.Pick(part);
            var timer = timers[part] = new DispatcherTimer();
            timer.Tick += (_, _) => { timer.Stop(); (face.Background, text.Foreground) = (on ? Accent : Line, on ? Back : Ink); };
            s.Fired += (effect, _) =>
            {
                if (!effect.Parts.Contains(part)) return;
                timer.Stop();
                (face.Background, text.Foreground) = (Lit, Back);
                timer.Interval = TimeSpan.FromMilliseconds(effect.IsHaptic ? Math.Max(250, effect.DurationMs) : 900);
                timer.Start();
            };
            Put(spot, x, y);
        }
        Spot(Part.L2, 104, 0, 92, 52, new CornerRadius(18, 18, 6, 6));
        Spot(Part.R2, 324, 0, 92, 52, new CornerRadius(18, 18, 6, 6));
        Spot(Part.LeftGrip, 52, 200, 72, 92, new CornerRadius(30, 18, 34, 34));
        Spot(Part.RightGrip, 396, 200, 72, 92, new CornerRadius(18, 30, 34, 34));
        return canvas;
    }

    // The game's Links

    private static Grid Links(Session s)
    {
        var title = s.Part is { } part ? FakeEffect.PartName(part) : "Everything GTA V does";
        var actions = Row(8);
        if (s.Part is { } p) actions.Children.Add(Button("Show all", () => s.Pick(p)));
        actions.Children.Add(Button("Add", s.StartAdding, primary: true));
        var head = Grid_("*,Auto", "Auto", Text(title, 18, weight: FontWeight.SemiBold).At(0), actions.At(1)).Pad(20, 14, 20, 8);

        var list = Column(0);
        if (s.Links.Count == 0)
            list.Children.Add(Text("Nothing yet. Press Add to make something happen, like a boom when a shotgun is fired.", 14, Dim).Pad(20, 8, 20));
        else
            foreach (var group in Enum.GetValues<Group>())
                AddGroup(s, list, group);

        var test = Row(10, Button(s.Testing ? "Stop" : "Test with a Recording", () => { s.Testing = !s.Testing; s.Refresh(); }, enabled: s.Links.Count > 0 && (s.Connected || s.Testing)),
            Text(s.Testing ? "Playing. The game is ignored." : s.Connected ? "Feel a session without the game" : "Connect a controller to test", 12, Dim)).Pad(20, 10, 20, 10);
        return Grid_("*", "Auto,*,Auto", head.At(0, 0), new ScrollViewer { Content = list }.At(0, 1), test.At(0, 2));
    }

    private static void AddGroup(Session s, StackPanel list, Group group)
    {
        var links = s.Shown.Where(l => l.Event.Group == group).ToList();
        var closed = s.Collapsed.Contains(group);
        var header = new Button
        {
            Background = Surface, CornerRadius = new CornerRadius(0), Padding = new Thickness(20, 7, 16, 7), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = Grid_("*,Auto,24", "Auto", Text(group.ToString(), 15, weight: FontWeight.SemiBold).At(0), Text($"{links.Count}", 13, Dim).At(1), Text(closed ? "+" : "−", 15, Dim).Pad(12).At(2)),
        };
        header.Click += (_, _) => { if (!s.Collapsed.Remove(group)) s.Collapsed.Add(group); s.Refresh(); };
        list.Children.Add(header.Pad(0, 0, 0, 2));
        if (closed) return;
        if (links.Count == 0)
            list.Children.Add(Text(s.Part is null ? "Nothing yet" : "Nothing here on this part", 13, Dim).Pad(20, 6, 0, 10));
        foreach (var subject in links.GroupBy(l => l.Event.Subject))
        {
            if (subject.Key != "") list.Children.Add(Text(subject.Key, 13, Dim, FontWeight.Medium).Pad(20, 8, 0, 2));
            foreach (var link in subject) list.Children.Add(LinkRow(s, link));
        }
    }

    private static Button LinkRow(Session s, FakeLink link)
    {
        var e = link.Effect;
        var on = s.Link == link;
        TextBlock name = Text(e.Name, 14, Accent, FontWeight.Medium), summary = Text(e.Summary, 12, Dim);
        name.TextTrimming = summary.TextTrimming = TextTrimming.CharacterEllipsis;
        name.TextWrapping = summary.TextWrapping = TextWrapping.NoWrap;
        s.Touched += () => (name.Text, summary.Text) = (e.Name, e.Summary);
        var bar = new Border { Width = 4, Background = on ? Accent : Brushes.Transparent };
        var row = new Button
        {
            Background = on ? Line : Brushes.Transparent, CornerRadius = new CornerRadius(0), Padding = new Thickness(0, 5, 16, 5), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = Grid_("4,122,*,Auto", "Auto", bar.At(0), Text(link.Event.Short, 14).Pad(16).At(1), Column(0, name, summary).At(2), Text(e.Where, 12, Dim).Pad(8).At(3)),
        };
        row.Click += (_, _) => s.Pick(on ? null : link);
        if (on) row.AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => row.BringIntoView(), DispatcherPriority.Background);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += (_, _) => { timer.Stop(); bar.Background = on ? Accent : Brushes.Transparent; };
        s.Fired += (_, fired) => { if (fired != link) return; bar.Background = Lit; timer.Stop(); timer.Start(); };
        return row;
    }

    private static Control Add(Session s, Draft draft, Window window)
    {
        var steps = Column(12, Grid_("*,Auto", "Auto", Text("Add a Link", 18, weight: FontWeight.SemiBold).At(0), Button("Cancel", s.StopAdding).At(1)));
        if (draft.Part is not { } part)
        {
            steps.Children.Add(Text("Pick a part of the controller first.", 14, Dim));
            var parts = Row(8);
            foreach (var p in Enum.GetValues<Part>()) parts.Children.Add(Button(FakeEffect.PartName(p), () => s.Pick(p)));
            steps.Children.Add(parts);
            return steps;
        }
        var haptic = part is Part.LeftGrip or Part.RightGrip;
        steps.Children.Add(Text($"On the {FakeEffect.PartName(part)}, when", 14, Dim));
        steps.Children.Add(Pick(Session.EventsFor(part), draft.Event, e => e.Name, e => { draft.Event = e; s.Refresh(); }, "Choose what happens in the game…"));
        if (draft.Event is null)
            return steps;
        steps.Children.Add(Text("play", 14, Dim));
        steps.Children.Add(Pick(s.Effects.Where(e => e.Editable && e.Parts.Contains(part)), null, e => $"{e.Name}  ({e.Where.ToLowerInvariant()})", s.Add, "One you already have…"));
        var make = Row(8, Button(haptic ? "New haptic" : "New trigger feel", () => s.Add(s.NewEffect(part)), primary: true));
        if (haptic)
            make.Children.Add(Button("Upload a Sound…", async () =>
            {
                var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Upload a Sound", FileTypeFilter = [new FilePickerFileType("WAV sounds") { Patterns = ["*.wav", "*.WAV"] }, FilePickerFileTypes.All] });
                if (files.Count > 0 && files[0].TryGetLocalPath() is { } path && s.Adding == draft) s.AddSound(path);
            }));
        steps.Children.Add(make);
        if (haptic) steps.Children.Add(Text("Sounds are WAV files. Up to 5 seconds plays; you choose which part.", 12, Dim));
        return steps;
    }

    // The editor

    private static StackPanel About(Session s, FakeLink link)
    {
        var e = link.Effect;
        if (!e.Editable)
            return Column(8, Text(e.Name, 19, weight: FontWeight.SemiBold), Text("Runs for as long as the engine does and follows its speed. This kind can't be changed in the App yet.", 14, Dim));

        var name = new TextBox { Text = e.Name, FontSize = 19, BorderThickness = new Thickness(0, 0, 0, 1), Background = Brushes.Transparent, Padding = new Thickness(0, 3) };
        name.TextChanged += (_, _) => { if (!string.IsNullOrWhiteSpace(name.Text) && name.Text != e.Name) { e.Name = name.Text; s.Touch(); } };
        var choices = Row(6);
        if (e.IsHaptic)
        {
            void Choice(string label, params Part[] parts) => choices.Children.Add(Button(label, () => { if (!e.Parts.SetEquals(parts)) s.SetParts(link, parts); }, e.Parts.SetEquals(parts)));
            Choice("Both", Part.LeftGrip, Part.RightGrip); Choice("Left", Part.LeftGrip); Choice("Right", Part.RightGrip);
        }
        else
        {
            void Choice(string label, Kind kind) => choices.Children.Add(Button(label, () => s.Change(() => { e.Kind = kind; TriggerChart.SetStart(e, e.Start); }), e.Kind == kind));
            Choice("Resistance", Kind.Resistance); Choice("Gun click", Kind.WeaponClick); Choice("Automatic", Kind.Automatic);
        }
        var about = Column(10, name,
            Grid_("52,*", "Auto", Text("When", 13, Dim).At(0), Pick(Session.Events.Where(x => x.IsState != e.IsHaptic), link.Event, x => x.Name, x => s.SetEvent(link, x)).At(1)),
            Grid_("52,*", "Auto", Text(e.IsHaptic ? "Grips" : "Type", 13, Dim).At(0), choices.At(1)));
        var used = s.Links.Count(l => l.Effect == e);
        if (used > 1)
            about.Children.Add(Row(10, Text($"Used by {used} Links", 13, Dim), Button("Make separate", () => s.Separate(link))));
        return about;
    }

    private static Grid Editor(Session s, FakeLink link)
    {
        var e = link.Effect;
        if (!e.Editable) return new Grid();
        Control chart;
        Action redraw;
        Action sync = () => { };
        void Dragged() { sync(); s.Touch(); }
        if (e.IsHaptic)
        {
            var wave = new Waveform(e, true, Dragged);
            (chart, redraw) = (wave, wave.FitSpan);
        }
        else
        {
            var bars = new TriggerChart(s, e, Dragged);
            (chart, redraw) = (bars, bars.Update);
        }
        chart.MinHeight = 170;
        chart.MaxHeight = 320;
        var sliders = Sliders(s, e, redraw, out sync);
        var hint = !s.CanFeel(e) ? "" : e.IsHaptic ? "Plays the unsaved version" : $"Then pull {e.Where}. Uses the unsaved version";
        var buttons = Grid_("Auto,*,Auto", "Auto", Button("Feel it", () => s.Fired?.Invoke(e, null), primary: true, enabled: s.CanFeel(e)).At(0), Text(hint, 12, Dim).Pad(12).At(1),
            Row(8, Button("Remove Link", () => s.RemoveLink(link)), Button("Delete Effect", () => s.DeleteEffect(e))).At(2));
        return Grid_("*", "*,Auto,Auto", chart.At(0, 0), sliders.Pad(0, 16, 0, 0).At(0, 1), buttons.Pad(0, 12, 0, 0).At(0, 2));
    }

    private static Control Sliders(Session s, FakeEffect e, Action redraw, out Action sync)
    {
        var rows = new Avalonia.Controls.Primitives.UniformGrid { Columns = 2 };
        var updates = new List<Action>();
        var syncing = false;
        void SyncAll() { syncing = true; foreach (var update in updates) update(); syncing = false; }
        void Add(string label, Func<(double Min, double Max)> range, Func<double> get, Action<double> set, Func<double, string> show)
        {
            var text = Text("", 13);
            var slider = new Slider { TickFrequency = 1, IsSnapToTickEnabled = true };
            updates.Add(() => { (slider.Minimum, slider.Maximum) = range(); slider.Value = get(); text.Text = show(get()); });
            slider.ValueChanged += (_, a) => { if (syncing) return; set(a.NewValue); SyncAll(); redraw(); s.Touch(); };
            rows.Children.Add(Grid_("118,*,62", "Auto", Text(label, 13, Dim).At(0), slider.Pad(0, -8, 10, -8).At(1), text.At(2)).Pad(0, 0, 18, 0));
        }
        static string Time(double ms) => ms >= 1000 ? $"{ms / 1000:0.00} s" : $"{ms:0} ms";

        if (e.IsHaptic)
        {
            Add("Strength", () => (0, 100), () => e.Amplitude * 100, v => e.Amplitude = v / 100, v => $"{v:0}%");
            if (e.Sound is { } sound) Add("Starts at", () => (0, Math.Max(0, sound.LengthMs - 10)), () => e.StartMs, v => { e.StartMs = v; Waveform.SetLength(e, e.DurationMs); }, Time);
            else Add("Frequency", () => (10, 1000), () => e.Hertz, v => e.Hertz = v, v => $"{v:0} Hz");
            Add("Length", () => (10, e.Sound is { } x ? Math.Min(FakeEffect.MaxPlayMs, x.LengthMs - e.StartMs) : FakeEffect.MaxPlayMs), () => e.DurationMs, v => Waveform.SetLength(e, v), Time);
            Add("Fade in", () => (0, e.DurationMs - e.ReleaseMs), () => e.AttackMs, v => e.AttackMs = v, Time);
            Add("Fade out", () => (0, e.DurationMs - e.AttackMs), () => e.ReleaseMs, v => e.ReleaseMs = v, Time);
        }
        else
        {
            (double, double) Doubles((int Min, int Max) range) => range;
            var auto = e.Kind == Kind.Automatic;
            Add(e.Kind == Kind.Resistance ? "Strength" : "Hard point", () => (1, 8), () => e.Strength, v => e.Strength = (int)v, v => $"{v:0} of 8");
            if (auto) Add("Ticks", () => (1, 8), () => e.TickStrength, v => e.TickStrength = (int)v, v => $"{v:0} of 8");
            Add(e.Kind == Kind.Resistance ? "Starts at" : "Hard point starts", () => Doubles(TriggerChart.StartRange(e)), () => e.Start, v => TriggerChart.SetStart(e, v), v => $"{v * 10:0}%");
            if (e.Kind != Kind.Resistance) Add(auto ? "Ticks start" : "Gives way at", () => Doubles(TriggerChart.EndRange(e)), () => e.End, v => TriggerChart.SetEnd(e, v), v => $"{v * 10:0}%");
            // Steps of 60: the controller ticks a whole number of times a second.
            if (auto) Add("Fire rate", () => (5, 20), () => e.RoundsPerMinute / 60.0, v => e.RoundsPerMinute = (int)v * 60, v => $"{v * 60:0}/min");
        }
        SyncAll();
        sync = SyncAll;
        return rows;
    }
}

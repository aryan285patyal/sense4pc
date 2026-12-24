using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using static Sense4Pc.App.Prototype.Shared;
using static Sense4Pc.App.Prototype.Ui;

namespace Sense4Pc.App.Prototype;

/// <summary>PROTOTYPE. Statuses and the raw log, for when something doesn't work.</summary>
internal static class DiagnosticsPage
{
    private static readonly string[] Log =
    [
        "21:14:31.702  ← {\"schemaVersion\":1,\"type\":\"equippedWeapon\",\"weaponClass\":\"shotgun\"}",
        "21:14:33.120  ← {\"schemaVersion\":1,\"type\":\"weaponFired\",\"weaponClass\":\"shotgun\"}",
        "21:14:39.018  ← {\"schemaVersion\":1,\"type\":\"equippedWeapon\",\"weaponClass\":\"pistol\"}",
        "21:14:41.377  ✗ ignored packet: Unknown Game Event type 'teleported'.",
        "21:14:52.310  ← {\"schemaVersion\":1,\"type\":\"equippedWeapon\",\"weaponClass\":\"rifle\"}",
    ];

    public static Control Build(Session s)
    {
        var top = Row(16, Button("← All games", () => s.Go(Page.Games)), Text("Diagnostics", 20, weight: FontWeight.SemiBold)).Pad(24, 14);
        var listening = s.State != FakeState.PortInUse;
        Control Line_(string name, string status, bool good) => Grid_("110,Auto,*", "Auto", Text(name, 14).At(0), Dot(good ? Good : Bad).At(1), Text(status, 14, Dim).Pad(10).At(2));
        var statuses = Column(8,
            Line_("Controller", s.ControllerStatus, s.Connected),
            Line_("Haptics", s.HapticsStatus, s.Connected && s.State != FakeState.HapticsUnavailable),
            Line_("Game", listening ? "Listening on 127.0.0.1:49650" : "Not listening", listening)).Pad(24, 8, 24, 20);
        var log = Column(4);
        if (listening) foreach (var line in Log) log.Children.Add(Mono(line, 12, line.Contains('✗') ? Bad : Ink));
        else log.Children.Add(Text("Nothing can arrive until the port is free.", 13, Dim));
        var head = Grid_("*,Auto", "Auto", Text("Game Events", 16, weight: FontWeight.SemiBold).At(0),
            Button(s.Recording ? "Stop recording" : "Start recording", () => { s.Recording = !s.Recording; s.Refresh(); }, primary: s.Recording, enabled: listening).At(1)).Pad(24, 0, 24, 8);
        return Grid_("*", "Auto,Auto,Auto,Auto,*", Notices(s).At(0, 0), top.At(0, 1), statuses.At(0, 2), head.At(0, 3),
            new Border { Background = Surface, Padding = new Thickness(24, 14), Child = new ScrollViewer { Content = log } }.At(0, 4));
    }
}

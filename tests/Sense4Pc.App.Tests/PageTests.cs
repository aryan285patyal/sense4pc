using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Sense4Pc.Engine;
using Sense4Pc.Engine.Tests;
using Sense4Pc.Contracts;

namespace Sense4Pc.App.Tests;

public sealed class PageTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Launch_opens_the_game_list_and_the_controller_page_has_a_way_back()
    {
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont().SetupWithoutStarting();
        using var store = new ProfileStore(_folder, "gta-v-enhanced");
        var window = new MainWindow();
        window.Show();
        Assert.Contains("Loading games…", Text(window));
        window.ShowStatus("No USB DualSense found.");
        window.ShowHapticsStatus("Haptics unavailable");
        window.ShowReceiverError("Address already in use");
        window.MouseMove(new Point(5, 5));
        Assert.Contains("No USB DualSense found.", Text(window));
        Assert.Contains("Haptics unavailable", Text(window));
        Assert.Contains("Address already in use", Text(window));
        Click(window, "Controller settings");
        var settings = window.GetVisualDescendants().OfType<CheckBox>().Single();
        settings.IsChecked = true;
        Assert.True(window.ExclusiveHaptics);
        Click(window, "Controller settings");
        var engine = new EffectEngine(new FakeController(), new FakeHapticOutput(), store.Current.Profile);
        using var session = new RecordingSession(engine, window.Log);
        window.ShowGames([store], engine);
        window.ConnectRecordingButtons(session);
        window.UpdateLayout();
        Assert.Contains("Built-in", Text(window));
        Click(window, "GTA V Enhanced");
        Assert.Contains("Weapons", Text(window));
        Click(window, "Controller settings");
        Assert.True(settings.IsChecked);
        Click(window, "Controller settings");
        Click(window, "Game Events");
        Assert.Contains("Start recording", Text(window));
        Click(window, "Game Events");
        Assert.Contains("Vehicles", Text(window));
        Assert.Contains("Other", Text(window));
        Click(window, "Weapons");
        Assert.DoesNotContain("Rifle equipped", Text(window));
        Click(window, "Weapons");
        Click(window, "R2");
        Assert.Contains("Rifle equipped", Text(window));
        Assert.DoesNotContain("Rifle fired", Text(window));
        Click(window, "R2");
        Assert.Contains("Rifle fired", Text(window));
        Click(window, "Left grip");
        Assert.Contains("Rifle fired", Text(window));
        Assert.DoesNotContain("Rifle equipped", Text(window));
        Click(window, "Left grip");
        Click(window, "Rifle equipped");
        Assert.Contains("600 RPM", Text(window));
        Assert.True(Part(window, "R2").IsChecked);
        Assert.False(Part(window, "L2").IsChecked);
        Assert.DoesNotContain("Reset to Built-in", Text(window));
        Assert.Contains("Test with a Recording", Text(window));
        session.Receive(new WeaponFired(WeaponClass.Shotgun));
        window.MouseMove(new Point(5, 5));
        Assert.Equal("#ffffc857", Color(window, "Left grip"));
        Assert.Equal("#ffffc857", Color(window, "Right grip"));
        Assert.True(Part(window, "R2").IsChecked);
        var path = Path.Combine(_folder, "test.jsonl");
        File.WriteAllText(path, """
            {"schemaVersion":1}
            {"atMs":0,"event":{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"pistol"}}
            {"atMs":60000,"event":{"schemaVersion":1,"type":"equippedWeapon","weaponClass":"rifle"}}
            """);
        var replay = session.ReplayAsync(path);
        Assert.True(SpinWait.SpinUntil(() =>
        {
            window.MouseMove(new Point(5, 5));
            return Color(window, "R2") == "#ffffc857";
        }, TimeSpan.FromSeconds(3)));
        Click(window, "Stop replay");
        Assert.True(SpinWait.SpinUntil(() =>
        {
            window.MouseMove(new Point(5, 5));
            return replay.IsCompleted;
        }, TimeSpan.FromSeconds(3)));
        Assert.False(session.IsReplaying);
        Click(window, "All games");
        Assert.Contains("Built-in", Text(window));
        CheckSmallWindow(store);
        CheckCustomizedProfile();
        CheckExternalChangesDuringReset();
    }

    private static void CheckSmallWindow(ProfileStore store)
    {
        var window = new MainWindow();
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        window.ShowGames([store]);
        window.Show();
        window.ShowStatus("Connected: DualSense over USB (/dev/hidraw1)");
        window.ShowHapticsStatus("Haptics on (shared, PipeWire)");
        Click(window, "GTA V Enhanced");
        Click(window, "Game Events");
        Click(window, "Controller settings");
        var grip = Part(window, "Left grip");
        grip.BringIntoView();
        Click(window, "Left grip");
        Assert.True(grip.IsChecked);
        Assert.DoesNotContain("Rifle equipped", Text(window));
    }

    private void CheckExternalChangesDuringReset()
    {
        var path = Path.Combine(_folder, "gta-v-enhanced.json");
        File.WriteAllText(path, Profile.BuiltInJson("gta-v-enhanced"));
        using var store = new ProfileStore(_folder, "gta-v-enhanced");
        var window = new MainWindow();
        window.ShowGames([store]);
        window.Show();
        store.Start();
        Click(window, "GTA V Enhanced");
        Click(window, "Reset to Built-in");

        File.WriteAllText(path, "{");
        WaitFor(() => store.Current.Errors.Count > 0);
        var error = Assert.Single(store.Current.Errors);
        WaitFor(() => Text(window).Contains(error));
        Assert.Contains("Reopen Profile", Text(window));
        Assert.True(File.Exists(path));

        File.Delete(path);
        WaitFor(() => Text(window).Contains("Built-in"));
        Assert.DoesNotContain("Reset to Built-in", Text(window));
        Assert.DoesNotContain("Reset", Text(window));
        Assert.DoesNotContain(error, Text(window));

        void WaitFor(Func<bool> ready)
        {
            Assert.True(SpinWait.SpinUntil(() =>
            {
                window.MouseMove(new Point(5, 5));
                return ready();
            }, TimeSpan.FromSeconds(5)));
        }
    }

    private void CheckCustomizedProfile()
    {
        using var store = new ProfileStore(_folder, "gta-v-enhanced");
        var draft = store.OpenDraft();
        while (draft.Links.Count > 1)
            Assert.Null(draft.RemoveLink(0));
        Assert.Empty(draft.Save());
        var window = new MainWindow();
        window.ShowGames([store]);
        window.Show();
        Assert.Contains(Text(window), t => t?.StartsWith("Customized  ·  Changed") == true);
        Click(window, "GTA V Enhanced");
        Assert.Contains("Engine speed", Text(window));
        Click(window, "L2");
        Assert.Contains("No Links", Text(window));
        Click(window, "L2");
        Assert.DoesNotContain("No Links", Text(window));
        Click(window, "Reset to Built-in");
        Assert.True(File.Exists(store.UserProfilePath));
        Click(window, "Cancel");
        Assert.True(File.Exists(store.UserProfilePath));
        Click(window, "Reset to Built-in");
        File.AppendAllText(store.UserProfilePath, "\n");
        Click(window, "Reset");
        Assert.True(File.Exists(store.UserProfilePath));
        Click(window, "Reopen Profile");
        Click(window, "Reset to Built-in");
        Click(window, "Reset");
        Assert.False(File.Exists(store.UserProfilePath));
        Assert.Contains("Rifle fired", Text(window));
        Assert.DoesNotContain("Reset to Built-in", Text(window));
        Click(window, "All games");
        Assert.Contains("Built-in", Text(window));
        File.WriteAllText(store.UserProfilePath, "{");
        using var broken = new ProfileStore(_folder, "gta-v-enhanced");
        var failure = new MainWindow();
        failure.ShowGames([broken]);
        failure.Show();
        Assert.Contains(Assert.Single(broken.Current.Errors), Text(failure));
        Click(failure, "GTA V Enhanced");
        Assert.Contains(Assert.Single(broken.Current.Errors), Text(failure));
    }

    private static string? Color(Window window, string name) => ((Border)Part(window, name).Content!).Background?.ToString();

    private static ToggleButton Part(Window window, string name) =>
        window.GetVisualDescendants().OfType<ToggleButton>().Single(b => b.Content is Border { Child: TextBlock text } && text.Text == name);

    private static IEnumerable<string?> Text(Window window) =>
        window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text);

    private static void Click(Window window, string label)
    {
        window.UpdateLayout();
        var text = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == label);
        var point = text.TranslatePoint(text.Bounds.Center - text.Bounds.Position, window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        window.UpdateLayout();
    }
}

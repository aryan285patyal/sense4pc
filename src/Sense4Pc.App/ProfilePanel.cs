using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Sense4Pc.Engine;

namespace Sense4Pc.App;

/// <summary>Shows which Profile is active and what is wrong with the user's one, with a button to start customizing.</summary>
internal sealed class ProfilePanel : StackPanel
{
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _customize = new() { Content = "Customize" };

    public ProfilePanel()
    {
        Spacing = 4;
        Margin = new Avalonia.Thickness(0, 8, 0, 0);
        Children.Add(new TextBlock { Text = "Profile", Opacity = 0.7 });
        Children.Add(_status);
        Children.Add(_customize);
    }

    /// <summary>Shows <paramref name="store"/> from now on, and logs its changes.</summary>
    public void Connect(ProfileStore store, Action<string> log)
    {
        store.Changed += status =>
        {
            Report(status);
            Dispatcher.UIThread.Post(() => Show(store));
        };
        Report(store.Current);
        Show(store);

        _customize.Click += (_, _) =>
        {
            try
            {
                log($"Your User Profile is {store.Customize()}. Edit and save it; changes apply at once.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log($"✗ can't customize the Profile: {ex.Message}");
            }
        };

        void Report(ProfileStatus status)
        {
            log($"Profile: {Describe(status)}");
            foreach (var error in status.Errors)
                log($"✗ {error}");
        }
    }

    private void Show(ProfileStore store)
    {
        var status = store.Current;
        _status.Text = string.Join('\n', [Describe(status), .. status.Errors.Select(error => $"✗ {error}")]);
        _customize.IsVisible = status.IsBuiltIn && status.Errors.Count == 0;
    }

    private static string Describe(ProfileStatus status) => (status.IsBuiltIn, status.Errors.Count) switch
    {
        (true, 0) => $"{status.Profile.Game}, Built-in Profile",
        (false, 0) => $"{status.Profile.Game}, your User Profile",
        (true, _) => $"{status.Profile.Game}, Built-in Profile, because your User Profile has a problem:",
        (false, _) => $"{status.Profile.Game}, the last working version of your User Profile, because the saved one has a problem:",
    };
}

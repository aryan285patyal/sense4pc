using Avalonia;

namespace Sense4Pc.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
#if DEBUG
        // PROTOTYPE: main-screen layouts, see Prototype/README.md. Remove with that folder.
        if (args.Contains("--prototype"))
            return AppBuilder.Configure<Prototype.PrototypeApp>().UsePlatformDetect().WithInterFont()
                .StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
#endif
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();
}

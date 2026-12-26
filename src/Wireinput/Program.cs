using Avalonia;
using Wireinput.Input.Linux;

namespace Wireinput;

internal static class Program
{
    /// <summary>Draws without the graphics card, for computers whose driver has a problem with it.</summary>
    private const string Software = "--software";

    [STAThread]
    public static int Main(string[] args) => args switch
    {
        // As root, for a moment: opens a device for the program that runs as the user
        [DeviceOpener.HandOverCommand, .. var rest] => DeviceOpener.HandOver(rest),
        [] or [Software] => BuildAvaloniaApp(args is [Software]).StartWithClassicDesktopLifetime(args),
        _ => CommandLine.Run(args),
    };

    public static AppBuilder BuildAvaloniaApp() => BuildAvaloniaApp(false);

    private static AppBuilder BuildAvaloniaApp(bool isSoftware)
    {
        AppBuilder builder = AppBuilder.Configure<App>()
                                       .UsePlatformDetect()
                                       .WithInterFont()
                                       .LogToTrace();
        return isSoftware
            ? builder.With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
                     .With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Software] })
            : builder;
    }
}

using Avalonia;
using System;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;

namespace PassKeeper;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        ExceptionHandling.SetUnhandledExceptionHandler(IsDBusShutdownRace);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// On Linux, a D-Bus message that arrives while the app is closing cannot be delivered, because the UI
    /// thread has already stopped. Tmds.DBus throws that from an async void method, which would crash the
    /// process. Nothing is lost by ignoring it. Still present in Avalonia 11.3.24.
    /// </summary>
    private static bool IsDBusShutdownRace(Exception exception) =>
        // The UI thread cancels what D-Bus sends to it only when it shuts down.
        exception is TaskCanceledException { StackTrace: { } trace }
        && trace.Contains("Avalonia.Threading.DispatcherOperation.Wait")
        && trace.Contains("Tmds.DBus.Protocol.DBusConnection");

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
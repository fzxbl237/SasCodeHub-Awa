using AwA.Arc;
using AwAUI;
using AwAUI.Desktop;
using AwAUI.Platform;
using AwAUI.UI;
using SasCodeHub.Views;

namespace SasCodeHub;

/// <summary>Application entry point (composition root).</summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += static (_, e) =>
            CrashLog.Write("UnhandledException", e.ExceptionObject as Exception, e.IsTerminating);
        TaskScheduler.UnobservedTaskException += static (_, e) =>
        {
            CrashLog.Write("UnobservedTaskException", e.Exception);
            e.SetObserved();
        };

        try
        {
            return AwAppBuilder.Create()
                .ConfigureFonts(static fonts =>
                {
                    fonts.SetGenericFamily("sans-serif", "Segoe UI", "Microsoft YaHei UI", "Microsoft YaHei");
                    fonts.SetGenericFamily("monospace", "Cascadia Mono", "Consolas", "Microsoft YaHei");
                })
                .Run<App>(args);
        }
        catch (Exception e)
        {
            CrashLog.Write("Startup", e, terminating: true);
            throw;
        }
    }
}

public sealed class App : Application
{
    public override void Initialize()
    {
        ArcControls.Register();
        ArcEditorControls.Register();
        ArcTheme.Register();
        // Arc takes over the app appearance, so the desktop builder does not apply the default Fluent theme.
        AppTheme.Use("arc");
    }

    protected override Node CreateMainView() => new Shell();

    protected override void ConfigureMainWindow(WindowOptions options)
    {
        options.Title = "SAS Code Hub · SAS 代码仓库";
        var (width, height, minWidth, minHeight) = ResolveInitialSize();
        options.Size = new Size(width, height);
        options.MinWidth = minWidth;
        options.MinHeight = minHeight;
        options.StartupLocation = WindowStartupLocation.CenterScreen;
        options.Decorations = WindowDecorations.ExtendClientArea;
    }

    private (float Width, float Height, double MinWidth, double MinHeight) ResolveInitialSize()
    {
        AwAUI.Rect? workArea = null;
        try
        {
            if (Platform.Screens?.Primary is { } screen)
            {
                workArea = screen.WorkingArea;
            }
        }
        catch (Exception)
        {
        }

        return Settings.WindowSizing.Resolve(workArea);
    }
}

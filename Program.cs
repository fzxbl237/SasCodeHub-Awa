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
    public static int Main(string[] args) =>
        AwAppBuilder.Create()
            .ConfigureFonts(static fonts =>
            {
                fonts.SetGenericFamily("sans-serif", "Segoe UI", "Microsoft YaHei UI", "Microsoft YaHei");
                fonts.SetGenericFamily("monospace", "Cascadia Mono", "Consolas", "Microsoft YaHei");
            })
            .Run<App>(args);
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
        options.Size = new Size(1440, 900);
        options.MinWidth = 1120;
        options.MinHeight = 720;
        options.StartupLocation = WindowStartupLocation.CenterScreen;
        options.Decorations = WindowDecorations.ExtendClientArea;
    }
}

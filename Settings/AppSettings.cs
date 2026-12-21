using System.Text.Json;
using System.Text.Json.Serialization;

namespace SasCodeHub.Settings;

/// <summary>
/// The preferences kept between runs in <c>settings.json</c> under the user's application data folder.
/// The shape matches the original Avalonia build so both apps can share the same settings file.
/// </summary>
public sealed class AppSettings
{
    private static AppSettings? s_current;
    private ISettingsStore _store = null!;

    /// <summary>The settings of this run, read from <see cref="Store"/> on first use.</summary>
    public static AppSettings Current => s_current ??= Load(Store);

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "SasCodeHub",
        "settings.json");

    public static ISettingsStore Store { get; set; } = new FileSettingsStore(DefaultPath);

    /// <summary>Light, dark, or following the system: <c>System</c>, <c>Light</c> or <c>Dark</c>.</summary>
    public string Appearance { get; set; } = "System";

    /// <summary>The accent seed (<c>#AARRGGBB</c>), or null for the default violet accent.</summary>
    public string? Accent { get; set; }

    /// <summary>Whether the sidebar is folded to its icon rail.</summary>
    public bool IsSidebarCollapsed { get; set; }

    /// <summary>The main window's size and position when it was last closed, or null before the first close.</summary>
    public WindowPlacement? Window { get; set; }

    public static AppSettings Load(ISettingsStore store)
    {
        AppSettings? settings = null;
        try
        {
            if (store.Read() is { Length: > 0 } json)
            {
                settings = JsonSerializer.Deserialize(json, AppSettingsJsonContext.Default.AppSettings);
            }
        }
        catch (JsonException)
        {
            // Damaged settings must not stop the app: start from the defaults and overwrite them on the next save.
        }
        settings ??= new AppSettings();
        settings._store = store;
        return settings;
    }

    /// <summary>Writes the settings to their store. Failures are ignored: preferences are a convenience.</summary>
    public void Save()
    {
        try
        {
            _store.Write(JsonSerializer.Serialize(this, AppSettingsJsonContext.Default.AppSettings));
        }
        catch (Exception)
        {
            // Preferences are a convenience; never let them break the app.
        }
    }
}

/// <summary>A window's size, position and maximized state.</summary>
public sealed class WindowPlacement
{
    public int X { get; set; }

    public int Y { get; set; }

    public double Width { get; set; }

    public double Height { get; set; }

    public bool IsMaximized { get; set; }
}

/// <summary>The settings file's serializer, generated at build time (no reflection, trimming and AOT safe).</summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class AppSettingsJsonContext : JsonSerializerContext
{
}

using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;

namespace SasCodeHub.Settings;

/// <summary>Keeps the window at one logical (DPI-independent) size, fitted into the current work area when needed.</summary>
public static class WindowSizing
{
    public const double PreferredWidth = 1280;
    public const double PreferredHeight = 800;
    public const double BaseMinWidth = 960;
    public const double BaseMinHeight = 580;

    private const double WorkAreaMargin = 24;

    public static (float Width, float Height, double MinWidth, double MinHeight) Resolve(Rect? workArea)
    {
        var width = PreferredWidth;
        var height = PreferredHeight;
        if (workArea is { Width: > 0, Height: > 0 } area)
        {
            var maxWidth = Math.Max(320, area.Width - WorkAreaMargin * 2);
            var maxHeight = Math.Max(240, area.Height - WorkAreaMargin * 2);
            width = Math.Floor(Math.Min(PreferredWidth, maxWidth));
            height = Math.Floor(Math.Min(PreferredHeight, maxHeight));
        }
        return ((float)width, (float)height, Math.Min(BaseMinWidth, width), Math.Min(BaseMinHeight, height));
    }

    /// <summary>Restores the saved position when it still fits; otherwise centers the fixed-size window in the work area.</summary>
    public static AwAUI.UI.WindowPlacement NormalizePlacement(Screens? screens, WindowPlacement saved, WindowState state)
    {
        var (width, height, _, _) = Resolve(screens?.Primary?.WorkingArea);
        var x = (double)saved.X;
        var y = (double)saved.Y;
        if (screens?.Primary is { } screen)
        {
            var area = screen.WorkingArea;
            var fits = x >= area.X && y >= area.Y && x + width <= area.Right && y + height <= area.Bottom;
            if (!fits)
            {
                x = area.X + Math.Floor((area.Width - width) / 2);
                y = area.Y + Math.Floor((area.Height - height) / 2);
            }
        }
        return new AwAUI.UI.WindowPlacement(
            new Point((float)x, (float)y),
            new Size(width, height),
            state);
    }
}

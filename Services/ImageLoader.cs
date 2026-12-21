using SkiaSharp;

namespace SasCodeHub.Services;

/// <summary>Small UI helpers shared by the pages.</summary>
public static class ImageLoader
{
    /// <summary>Checks that <paramref name="data"/> is an image the app can display (PNG, JPEG, WebP, BMP or GIF).</summary>
    public static bool IsValidImage(byte[]? data)
    {
        if (data is null || data.Length == 0)
        {
            return false;
        }
        try
        {
            using var bitmap = SKBitmap.Decode(data);
            return bitmap is not null && bitmap.Width > 0 && bitmap.Height > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Pixel size of an encoded image, or null when it cannot be decoded.</summary>
    public static (int Width, int Height)? TryGetSize(byte[]? data)
    {
        if (data is null || data.Length == 0)
        {
            return null;
        }
        try
        {
            using var bitmap = SKBitmap.Decode(data);
            return bitmap is null ? null : (bitmap.Width, bitmap.Height);
        }
        catch
        {
            return null;
        }
    }

    public static string RelativeTime(DateTime value, DateTime? now = null)
    {
        var current = now ?? DateTime.Now;
        var span = current - value;
        if (span.TotalSeconds < 0)
        {
            return value.ToString("yyyy-MM-dd");
        }
        if (span.TotalMinutes < 1)
        {
            return "刚刚";
        }
        if (span.TotalHours < 1)
        {
            return $"{(int)span.TotalMinutes} 分钟前";
        }
        if (span.TotalDays < 1)
        {
            return $"{(int)span.TotalHours} 小时前";
        }
        if (span.TotalDays < 7)
        {
            return $"{(int)span.TotalDays} 天前";
        }
        return value.ToString("yyyy-MM-dd");
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        return $"{bytes / 1024.0 / 1024.0:0.00} MB";
    }
}

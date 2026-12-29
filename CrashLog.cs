using System.Text;
using SasCodeHub.Data;

namespace SasCodeHub;

/// <summary>Appends unhandled startup/runtime exceptions to crash.log next to the executable.</summary>
internal static class CrashLog
{
    private static readonly object Gate = new();

    public static string LogPath => Path.Combine(AppContext.BaseDirectory, "crash.log");

    public static void Write(string source, Exception? exception, bool terminating = false)
    {
        try
        {
            var builder = new StringBuilder();
            builder.Append("===== ")
                   .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
                   .Append(' ')
                   .Append(source)
                   .Append(terminating ? " (terminating)" : string.Empty)
                   .AppendLine(" =====");
            builder.Append("OS: ").AppendLine(Environment.OSVersion.ToString());
            builder.Append("BaseDirectory: ").AppendLine(AppContext.BaseDirectory);
            builder.Append("DataDirectory: ").AppendLine(AppPaths.DataDirectory);
            if (exception is not null)
            {
                builder.AppendLine(exception.ToString());
            }
            builder.AppendLine();

            lock (Gate)
            {
                File.AppendAllText(LogPath, builder.ToString(), Encoding.UTF8);
            }
        }
        catch (Exception)
        {
            // Logging must never mask the original failure.
        }
    }
}

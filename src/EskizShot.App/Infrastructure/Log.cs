using System.Globalization;

namespace EskizShot.App.Infrastructure;

/// <summary>Minimal thread-safe file log: one file per day, files older than <see cref="KeepDays"/> are removed.</summary>
internal static class Log
{
    private const int KeepDays = 7;
    private static readonly Lock Sync = new();
    private static bool _initialized;

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message, Exception? ex = null) => Write("WARN", message, ex);

    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        try
        {
            lock (Sync)
            {
                if (!_initialized)
                {
                    Directory.CreateDirectory(AppPaths.LogDirectory);
                    DeleteOldFiles();
                    _initialized = true;
                }

                var now = DateTime.Now;
                var line = $"{now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} [{level}] {message}";
                if (ex is not null)
                    line += Environment.NewLine + ex;
                var file = Path.Combine(AppPaths.LogDirectory, $"eskizshot-{now:yyyyMMdd}.log");
                File.AppendAllText(file, line + Environment.NewLine);
            }
        }
        catch (IOException)
        {
            // Logging must never take the app down.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void DeleteOldFiles()
    {
        var cutoff = DateTime.Now.AddDays(-KeepDays);
        foreach (var file in Directory.EnumerateFiles(AppPaths.LogDirectory, "eskizshot-*.log"))
        {
            if (File.GetLastWriteTime(file) < cutoff)
                File.Delete(file);
        }
    }
}

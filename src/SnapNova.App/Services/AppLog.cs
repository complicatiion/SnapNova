using System.Text;

namespace SnapNova.App.Services;

/// <summary>
/// Local log in %LocalAppData%\SnapNova\logs (nothing is sent anywhere). Unexpected errors (crashes) are always written,
/// because without them a crash cannot be explained; warnings and info only with *Settings › General › Diagnostic log*.
/// One file per day, at most 2 MB each, kept for 7 days.
/// </summary>
public static class AppLog
{
    private const long MaxFileBytes = 2 * 1024 * 1024;
    private const int KeepDays = 7;
    private static readonly Lock Gate = new();
    private static bool _cleaned;

    /// <summary>Diagnostic log switch (warnings and info).</summary>
    public static bool Detailed { get; set; }

    public static string Folder => Path.Combine(AppEnvironment.DataDirectory, "logs");

    public static void Info(string message)
    {
        if (Detailed)
        {
            Write("INFO", message);
        }
    }

    public static void Warn(string message)
    {
        if (Detailed)
        {
            Write("WARN", message);
        }
    }

    /// <summary>An error that SnapNova caught and handled – written with the diagnostic log only.</summary>
    public static void Error(string context, Exception? e)
    {
        if (Detailed)
        {
            Write("ERROR", $"{context}: {e}");
        }
    }

    /// <summary>An unexpected error (would have ended SnapNova or got lost) – always written.</summary>
    public static void Crash(string context, Exception? e) => Write("CRASH", $"{context}: {e}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                if (!_cleaned)
                {
                    _cleaned = true;
                    CleanUp();
                }

                var file = Path.Combine(Folder, $"snapnova-{DateTime.Now:yyyy-MM-dd}.log");
                if (File.Exists(file) && new FileInfo(file).Length > MaxFileBytes)
                {
                    return; // a runaway loop must not fill the disk
                }

                var line = $"{DateTime.Now:HH:mm:ss.fff} {level,-5} [{Environment.CurrentManagedThreadId}] {message}{Environment.NewLine}";
                File.AppendAllText(file, line, Encoding.UTF8);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Logging must never cause a second error.
        }
    }

    private static void CleanUp()
    {
        foreach (var file in Directory.EnumerateFiles(Folder, "snapnova-*.log"))
        {
            if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-KeepDays))
            {
                File.Delete(file);
            }
        }
    }
}

/// <summary>Fire-and-forget with a trace: a failing background task is logged instead of disappearing silently.</summary>
public static class TaskExtensions
{
    public static void Forget(this Task task, [System.Runtime.CompilerServices.CallerMemberName] string context = "")
    {
        if (task.IsCompleted)
        {
            Observe(task, context);
            return;
        }

        task.ContinueWith(t => Observe(t, context), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private static void Observe(Task task, string context)
    {
        if (task.IsFaulted && task.Exception is { } e)
        {
            AppLog.Crash($"Background task ({context})", e.GetBaseException());
        }
    }
}

namespace SnapNova.App.Services;

/// <summary>
/// At the start (only one SnapNova runs, so nothing is in use): leftovers of cancelled or crashed video cuts and other
/// temporary files go. Unfinished recordings (temp\rec-*) stay – <see cref="RecordingRecovery"/> offers to rescue them.
/// </summary>
public static class StartupCleanup
{
    public static void Run()
    {
        var temp = AppEnvironment.TempDirectory;
        if (!Directory.Exists(temp))
        {
            return;
        }

        foreach (var entry in Directory.EnumerateFileSystemEntries(temp).ToList())
        {
            if (Path.GetFileName(entry).StartsWith("rec-", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                if (Directory.Exists(entry))
                {
                    Directory.Delete(entry, recursive: true);
                }
                else
                {
                    File.Delete(entry);
                }

                AppLog.Info($"Removed temporary leftover: {entry}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                AppLog.Warn($"Temporary leftover not removed: {entry} ({e.Message})");
            }
        }
    }
}

using Avalonia.Threading;

namespace SnapNova.App.Services;

/// <summary>
/// One watcher set for the capture folders, shared by the gallery and the recycle bin page (before: each page watched
/// the same folders itself and both refreshed on every change). Created, deleted, renamed and overwritten files count;
/// a buffer overflow (many files at once) also raises <see cref="Changed"/> and the watchers are created again.
/// </summary>
public sealed class LibraryWatcher : IDisposable
{
    private readonly UiSettings _settings;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private string _watched = "";

    public LibraryWatcher(UiSettings settings)
    {
        _settings = settings;
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            Changed?.Invoke();
        };
        _settings.Changed += OnSettingsChanged;
        Watch();
    }

    /// <summary>Something changed in a capture folder – raised on the UI thread, at most every 600 ms.</summary>
    public event Action? Changed;

    /// <summary>A change made by SnapNova itself (save, import): same path as a file system change.</summary>
    public void Notify() => Dispatcher.UIThread.Post(Restart);

    private void Restart()
    {
        // Stop + Start: the 600 ms start again with every event, so a file that is still being written refreshes once.
        _debounce.Stop();
        _debounce.Start();
    }

    private void OnSettingsChanged() => Dispatcher.UIThread.Post(() => Watch());

    private void Watch(bool force = false)
    {
        var folders = _settings.LibraryFolders;
        var key = string.Join('|', folders);
        if (key == _watched && !force)
        {
            return;
        }

        _watched = key;
        DisposeWatchers();
        foreach (var folder in folders)
        {
            try
            {
                Directory.CreateDirectory(folder);
                var watcher = new FileSystemWatcher(folder)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                    InternalBufferSize = 64 * 1024
                };
                watcher.Created += (_, _) => Notify();
                watcher.Deleted += (_, _) => Notify();
                watcher.Renamed += (_, _) => Notify();
                watcher.Changed += (_, _) => Notify();
                watcher.Error += (_, _) => Dispatcher.UIThread.Post(() =>
                {
                    // Overflow or the folder went away (network drive): refresh once and watch again.
                    Restart();
                    Watch(force: true);
                });
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Folder not reachable (network drive offline): manual refresh still works.
                AppLog.Warn($"Folder not watched: {folder} ({e.Message})");
            }
        }
    }

    private void DisposeWatchers()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        _watchers.Clear();
    }

    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _debounce.Stop();
        DisposeWatchers();
    }
}

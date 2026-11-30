using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Media.Imaging;
using SnapNova.Core.Annotations;
using SnapNova.Core.Library;
using SnapNova.Core.Media;

namespace SnapNova.App.Services;

/// <summary>
/// Gallery previews: .snova → stored thumbnail, images → decoded at 320 px, videos → one frame via FFmpeg (only when
/// the user has FFmpeg; cached in %LocalAppData%\SnapNova\thumbs). Max. two decodes at a time. Large images are cached
/// as a small PNG as well, so scrolling back does not decode a 4K screenshot again. The cache is kept below 200 MB.
/// </summary>
public sealed class ThumbnailService(FfmpegProvisioner ffmpeg)
{
    private const int Width = 320;
    private readonly SemaphoreSlim _gate = new(2);

    private const long CacheLimitBytes = 200L * 1024 * 1024;
    private const long ImageCacheThreshold = 400 * 1024;

    /// <returns>The preview, or null (no preview possible, or cancelled because the card scrolled out of view).</returns>
    public async Task<Bitmap?> LoadAsync(LibraryItem item, CancellationToken ct = default)
    {
        try
        {
            await _gate.WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        try
        {
            if (ct.IsCancellationRequested)
            {
                return null;
            }

            return await Task.Run(async () => item.Kind switch
            {
                LibraryItemKind.Project => Decode(SnovaFile.ReadThumbnail(item.Path)),
                LibraryItemKind.Image => ImageThumbnail(item),
                LibraryItemKind.Video => await VideoAsync(item),
                _ => null
            }, ct);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            AppLog.Warn($"Thumbnail failed: {item.Path} ({e.Message})");
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static Bitmap? Decode(byte[]? data)
    {
        if (data is null)
        {
            return null;
        }

        using var stream = new MemoryStream(data);
        return Bitmap.DecodeToWidth(stream, Width, BitmapInterpolationMode.MediumQuality);
    }

    private static Bitmap? DecodeFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Bitmap.DecodeToWidth(stream, Width, BitmapInterpolationMode.MediumQuality);
    }

    /// <summary>Small images are decoded directly; larger ones once, then from the cache.</summary>
    private static Bitmap? ImageThumbnail(LibraryItem item)
    {
        if (item.Size < ImageCacheThreshold)
        {
            return DecodeFile(item.Path);
        }

        var cache = CachePath(item, ".png");
        if (File.Exists(cache))
        {
            try
            {
                return DecodeFile(cache);
            }
            catch (Exception e) when (e is IOException or ArgumentException or InvalidOperationException)
            {
                File.Delete(cache); // damaged cache file: decode the original again
            }
        }

        var bitmap = DecodeFile(item.Path);
        if (bitmap is not null)
        {
            try
            {
                Directory.CreateDirectory(AppEnvironment.ThumbnailDirectory);
                var temp = cache + ".tmp";
                bitmap.Save(temp);
                File.Move(temp, cache, overwrite: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // No cache this time – the preview itself is fine.
            }
        }

        return bitmap;
    }

    /// <summary>At the start: keeps the preview cache below 200 MB (oldest files go first) and removes leftovers.</summary>
    public static void PruneCache()
    {
        try
        {
            var folder = new DirectoryInfo(AppEnvironment.ThumbnailDirectory);
            if (!folder.Exists)
            {
                return;
            }

            var files = folder.GetFiles().OrderByDescending(f => f.LastAccessTimeUtc > f.LastWriteTimeUtc ? f.LastAccessTimeUtc : f.LastWriteTimeUtc).ToList();
            long total = 0;
            foreach (var file in files)
            {
                total += file.Length;
                if (total > CacheLimitBytes || file.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                {
                    file.Delete();
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn($"Thumbnail cache cleanup: {e.Message}");
        }
    }

    private async Task<Bitmap?> VideoAsync(LibraryItem item)
    {
        var cache = CachePath(item);
        if (!File.Exists(cache))
        {
            if (ffmpeg.ResolveExecutable() is not { } exe)
            {
                return null;
            }

            Directory.CreateDirectory(AppEnvironment.ThumbnailDirectory);

            // Frame at 1 s; very short clips have none there – then the first frame.
            if (!await RunAsync(exe, RecordingArguments.Thumbnail(item.Path, cache)) || !File.Exists(cache))
            {
                await RunAsync(exe, RecordingArguments.ThumbnailFirstFrame(item.Path, cache));
            }
        }

        return File.Exists(cache) ? DecodeFile(cache) : null;
    }

    private static string CachePath(LibraryItem item, string extension = ".jpg")
    {
        var key = $"{item.Path}|{item.Size}|{item.Modified.Ticks}";
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();
        return Path.Combine(AppEnvironment.ThumbnailDirectory, hash + extension);
    }

    private static async Task<bool> RunAsync(string exe, IReadOnlyList<string> args)
    {
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        try
        {
            using var process = Process.Start(info);
            if (process is null)
            {
                return false;
            }

            SnapNova.Platform.Windows.Recording.JobObject.Shared.Add(process);
            _ = process.StandardError.ReadToEndAsync();
            _ = process.StandardOutput.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                // Hanging FFmpeg (damaged file, network drive): end it instead of leaving it running.
                AppLog.Warn($"FFmpeg thumbnail timed out: {string.Join(' ', args)}");
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }

                return false;
            }

            return process.ExitCode == 0;
        }
        catch (Exception e) when (e is OperationCanceledException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}

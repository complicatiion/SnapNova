using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SnapNova.App.Localization;
using SnapNova.App.ViewModels;

namespace SnapNova.App.Views;

/// <summary>Video editor window: draws the preview frames into a WriteableBitmap, drives the timeline.</summary>
public partial class VideoEditorWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly DispatcherTimer _fit = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private WriteableBitmap? _bitmap;
    private bool _dragging;

    public VideoEditorWindow()
    {
        InitializeComponent();
        Services.WindowChrome.Apply(this, maximize: false);
    }

    public VideoEditorWindow(VideoEditorViewModel vm) : this()
    {
        DataContext = vm;
        vm.PickTarget = PickTargetAsync;
        // Only the newest frame is shown; while the UI is busy, older frames are simply replaced (no queue).
        vm.Player.FrameAvailable += () => Dispatcher.UIThread.Post(() => Show(vm), DispatcherPriority.Render);
        _fit.Tick += async (_, _) =>
        {
            _fit.Stop();
            await vm.FitPreviewAsync(PreviewPixels());
        };
        FrameHost.SizeChanged += (_, _) =>
        {
            _fit.Stop();
            _fit.Start();
        };
        _timer.Tick += (_, _) =>
        {
            if (!_dragging)
            {
                vm.Tick();
            }
        };
        _timer.Start();

        Timeline.Edit = vm.Edit;
        vm.TimelineChanged += () =>
        {
            Timeline.Position = vm.Position;
            Timeline.SelectedRemoved = vm.SelectedRemoved;
            Timeline.InvalidateVisual();
        };
        Timeline.RemovedSelected += vm.SelectRemoved;
        Timeline.EditChanged += vm.RaiseCut;
        Timeline.SeekRequested += async (time, final) =>
        {
            _dragging = !final;
            await vm.SeekAsync(time, final);
        };

        Opened += async (_, _) =>
        {
            var screen = Screens.ScreenFromPoint(Position) ?? Screens.Primary;
            if (screen is not null)
            {
                var area = screen.WorkingArea;
                var scale = screen.Scaling;
                Width = Math.Max(MinWidth, area.Width / scale * 0.7);
                Height = Math.Max(MinHeight, area.Height / scale * 0.75);
                Position = new PixelPoint(area.X + (int)((area.Width - Width * scale) / 2), area.Y + (int)((area.Height - Height * scale) / 2));
            }

            // Decoded in the size the preview really has on screen (sharp, but no more data than needed); resizing the window
            // or going full screen decodes in the new size.
            await Task.Yield();
            var (maxWidth, maxHeight) = PreviewPixels();
            if (!await vm.OpenAsync(maxWidth, maxHeight))
            {
                vm.Status = Loc.T("VedOpenFailed");
            }
        };
        // Closing during an export: ask, then cancel it (FFmpeg kept writing the file before).
        var confirmed = false;
        Closing += async (_, e) =>
        {
            if (!vm.IsBusy || confirmed)
            {
                return;
            }

            e.Cancel = true;
            if (await DialogWindow.ShowAsync(this, Loc.T("VedCloseBusyTitle"), Loc.T("VedCloseBusyText"), Loc.T("VedCloseBusyYes"), danger: true))
            {
                confirmed = true;
                vm.CancelRunningExport();
                Close();
            }
        };

        Closed += (_, _) =>
        {
            _timer.Stop();
            _fit.Stop();
            vm.Dispose();
        };
    }

    /// <summary>Visible preview area in device pixels.</summary>
    private (int Width, int Height) PreviewPixels()
    {
        var scale = RenderScaling;
        var width = (int)((FrameHost.Bounds.Width - 24) * scale);
        var height = (int)((FrameHost.Bounds.Height - 24) * scale);
        return width < 64 || height < 64 ? (1280, 720) : (width, height);
    }

    private void Show(VideoEditorViewModel vm)
    {
        if (vm.Player.TakeFrame() is not { } frame)
        {
            return;
        }

        var w = vm.Player.FrameWidth;
        var h = vm.Player.FrameHeight;
        if (frame.Length != w * h * 4)
        {
            return;
        }

        if (_bitmap is null || _bitmap.PixelSize.Width != w || _bitmap.PixelSize.Height != h)
        {
            _bitmap = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        }

        using (var buffer = _bitmap.Lock())
        {
            for (var y = 0; y < h; y++)
            {
                Marshal.Copy(frame, y * w * 4, buffer.Address + y * buffer.RowBytes, w * 4);
            }
        }

        vm.Player.ReturnFrame(frame);
        if (!ReferenceEquals(Frame.Source, _bitmap))
        {
            Frame.Source = _bitmap;
        }

        // Same bitmap, new pixels: a redraw is enough (setting Source again would re-measure the layout every frame).
        Frame.InvalidateVisual();
    }

    private async Task<string?> PickTargetAsync(string name, string ext)
    {
        var fileType = ext switch
        {
            ".gif" => new FilePickerFileType("GIF") { Patterns = ["*.gif"] },
            ".webm" => new FilePickerFileType("WebM") { Patterns = ["*.webm"] },
            ".mkv" => new FilePickerFileType("MKV") { Patterns = ["*.mkv"] },
            _ => new FilePickerFileType("MP4") { Patterns = ["*.mp4"] }
        };
        var vm = (VideoEditorViewModel)DataContext!;
        var folder = await StorageProvider.TryGetFolderFromPathAsync(Path.GetDirectoryName(vm.File)!);
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T("VedExportTitle"),
            SuggestedFileName = name,
            DefaultExtension = ext.TrimStart('.'),
            SuggestedStartLocation = folder,
            FileTypeChoices = [fileType]
        });
        return file?.TryGetLocalPath();
    }
}

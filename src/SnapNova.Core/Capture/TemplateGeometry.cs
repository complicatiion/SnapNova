namespace SnapNova.Core.Capture;

/// <summary>Areas of saved multi-recordings on a monitor whose resolution may have changed since.</summary>
public static class TemplateGeometry
{
    private const int MinSize = 16;

    /// <summary>
    /// Maps an area saved on a monitor of savedWidth × savedHeight onto the monitor size now: proportionally when the size
    /// changed (a 1920×1080 area on 1080p stays "the whole monitor" on 1440p), otherwise unchanged; always inside the
    /// monitor and even-sized. savedWidth/savedHeight 0 (templates of 0.0.8): only clamped.
    /// </summary>
    public static ScreenRect Map(ScreenRect area, int savedWidth, int savedHeight, int width, int height)
    {
        if (savedWidth > 0 && savedHeight > 0 && (savedWidth != width || savedHeight != height))
        {
            var sx = (double)width / savedWidth;
            var sy = (double)height / savedHeight;
            area = new ScreenRect((int)Math.Round(area.X * sx), (int)Math.Round(area.Y * sy),
                (int)Math.Round(area.Width * sx), (int)Math.Round(area.Height * sy));
        }

        var x = Math.Clamp(area.X, 0, Math.Max(0, width - MinSize));
        var y = Math.Clamp(area.Y, 0, Math.Max(0, height - MinSize));
        var w = Math.Clamp(area.Width, MinSize, width - x);
        var h = Math.Clamp(area.Height, MinSize, height - y);
        return new ScreenRect(x, y, w, h).EvenSize();
    }
}

namespace SnapNova.Core.Media;

/// <summary>Size of the decoded preview in the video editor.</summary>
public static class PreviewGeometry
{
    /// <summary>Largest even size with the video's aspect ratio inside max (never larger than the video).</summary>
    public static (int Width, int Height) FitSize(int videoWidth, int videoHeight, int maxWidth, int maxHeight)
    {
        var scale = Math.Min(1.0, Math.Min((double)maxWidth / Math.Max(1, videoWidth), (double)maxHeight / Math.Max(1, videoHeight)));
        return (Math.Max(2, (int)(videoWidth * scale) & ~1), Math.Max(2, (int)(videoHeight * scale) & ~1));
    }
}

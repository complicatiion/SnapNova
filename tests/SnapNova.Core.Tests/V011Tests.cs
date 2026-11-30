using SnapNova.Core.Media;
using SnapNova.Core.Theming;
using Xunit;

namespace SnapNova.Core.Tests;

public class V011Tests
{
    [Theory]
    [InlineData(null, true, ThemeCatalog.MicaDark)]
    [InlineData("unknown", false, ThemeCatalog.MicaDark)]
    [InlineData("system", true, ThemeCatalog.MicaDark)]
    [InlineData("system", false, ThemeCatalog.MicaLight)]
    [InlineData("LIGHT", true, ThemeCatalog.SnapNovaLight)]
    [InlineData("mica-light", true, ThemeCatalog.MicaLight)]
    public void ThemesResolve(string? theme, bool systemDark, string expected) =>
        Assert.Equal(expected, ThemeCatalog.Resolve(theme, systemDark));

    [Fact]
    public void AccentTextIsReadableOnCards()
    {
        foreach (var accent in new[] { 0xFFFF8C00u, 0xFF0078D4u, 0xFFFFB900u, 0xFF107C10u })
        {
            Assert.True(ColorMath.Contrast(ColorMath.ReadableOn(accent, 0xFF2B2B2B), 0xFF2B2B2B) >= 4.5);
            Assert.True(ColorMath.Contrast(ColorMath.ReadableOn(accent, 0xFFFBFBFB), 0xFFFBFBFB) >= 4.5);
        }
    }

    [Fact]
    public void TextOnAccentPicksTheBetterContrast()
    {
        Assert.Equal(0xFF1E1E1Eu, ColorMath.OnAccent(0xFFFF8C00)); // orange: dark text
        Assert.Equal(0xFFFFFFFFu, ColorMath.OnAccent(0xFF0050A0)); // dark blue: white text
    }

    [Theory]
    [InlineData("frame=  120 fps= 30 q=-1.0 size=    2048KiB time=00:01:23.45 bitrate= 201.0kbits/s speed=2.1x", 83.45)]
    [InlineData("size=N/A time=00:00:02.00 bitrate=N/A speed=1x", 2.0)]
    public void ProgressIsReadFromFfmpegLines(string line, double seconds) =>
        Assert.Equal(seconds, RecordingArguments.ProgressSeconds(line)!.Value, 2);

    [Theory]
    [InlineData("time=N/A bitrate=N/A")]
    [InlineData("Stream mapping:")]
    public void OtherLinesHaveNoProgress(string line) => Assert.Null(RecordingArguments.ProgressSeconds(line));
}

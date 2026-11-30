using SnapNova.Core.Annotations;
using SnapNova.Core.Capture;
using SnapNova.Core.Media;
using Xunit;

namespace SnapNova.Core.Tests;

public class V009Tests
{
    [Fact]
    public void UndoHistoryDropsTheOldestSteps()
    {
        var stack = new BoundedStack<int>(3);
        for (var i = 1; i <= 5; i++)
        {
            stack.Push(i);
        }

        Assert.Equal(3, stack.Count);
        Assert.Equal(5, stack.Pop());
        Assert.Equal(4, stack.Pop());
        Assert.Equal(3, stack.Pop());
        Assert.Throws<InvalidOperationException>(() => stack.Pop());
    }

    [Fact]
    public void TemplateAreaFollowsAChangedResolution()
    {
        // Whole 1080p monitor stays the whole monitor on 1440p.
        Assert.Equal(new ScreenRect(0, 0, 2560, 1440), TemplateGeometry.Map(new ScreenRect(0, 0, 1920, 1080), 1920, 1080, 2560, 1440));
        // Right half stays the right half.
        Assert.Equal(new ScreenRect(1280, 0, 1280, 1440), TemplateGeometry.Map(new ScreenRect(960, 0, 960, 1080), 1920, 1080, 2560, 1440));
    }

    [Fact]
    public void TemplateAreaWithoutSavedSizeIsOnlyClamped()
    {
        var mapped = TemplateGeometry.Map(new ScreenRect(1800, 900, 800, 600), 0, 0, 1920, 1080);
        Assert.Equal(new ScreenRect(1800, 900, 120, 180), mapped);
        Assert.True(mapped.X + mapped.Width <= 1920 && mapped.Y + mapped.Height <= 1080);
    }

    [Fact]
    public void PreviewIsDecodedInTheVisibleSizeButNeverLarger()
    {
        Assert.Equal((1280, 720), PreviewGeometry.FitSize(2560, 1440, 1280, 900));
        Assert.Equal((1920, 1080), PreviewGeometry.FitSize(1920, 1080, 3840, 2160));
        var (w, h) = PreviewGeometry.FitSize(1919, 1079, 999, 999);
        Assert.True(w % 2 == 0 && h % 2 == 0);
    }
}

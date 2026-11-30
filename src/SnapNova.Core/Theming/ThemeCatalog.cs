namespace SnapNova.Core.Theming;

/// <summary>Theme keys stored in the settings and what they resolve to.</summary>
public static class ThemeCatalog
{
    public const string MicaDark = "mica-dark";
    public const string MicaLight = "mica-light";
    public const string SnapNovaDark = "dark";
    public const string SnapNovaLight = "light";
    public const string System = "system";

    /// <summary>Default for new installs and after the 0.1.1 migration.</summary>
    public const string Default = MicaDark;

    public static IReadOnlyList<string> All { get; } = [MicaDark, MicaLight, SnapNovaDark, SnapNovaLight, System];

    /// <summary>"system" follows the Windows app mode with the Mica themes; unknown keys fall back to the default.</summary>
    public static string Resolve(string? theme, bool systemIsDark) => theme?.ToLowerInvariant() switch
    {
        System => systemIsDark ? MicaDark : MicaLight,
        MicaDark or MicaLight or SnapNovaDark or SnapNovaLight => theme.ToLowerInvariant(),
        _ => Default
    };

    public static bool IsDark(string resolved) => resolved is MicaDark or SnapNovaDark;

    public static bool IsMica(string resolved) => resolved is MicaDark or MicaLight;
}

/// <summary>Small colour helpers (0xAARRGGBB) for the accent derived from the Windows accent colour.</summary>
public static class ColorMath
{
    public static uint Rgb(uint argb) => argb & 0x00FFFFFF;

    public static uint Blend(uint from, uint to, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        byte Mix(int shift) => (byte)Math.Round(((from >> shift) & 0xFF) * (1 - amount) + ((to >> shift) & 0xFF) * amount);
        return 0xFF000000u | ((uint)Mix(16) << 16) | ((uint)Mix(8) << 8) | Mix(0);
    }

    public static uint Lighten(uint color, double amount) => Blend(color, 0xFFFFFFFF, amount);

    public static uint Darken(uint color, double amount) => Blend(color, 0xFF000000, amount);

    /// <summary>Relative luminance (WCAG).</summary>
    public static double Luminance(uint color)
    {
        static double Channel(uint c)
        {
            var v = c / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel((color >> 16) & 0xFF) + 0.7152 * Channel((color >> 8) & 0xFF) + 0.0722 * Channel(color & 0xFF);
    }

    public static double Contrast(uint a, uint b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>Text on a filled accent: dark or white, whichever reads better.</summary>
    public static uint OnAccent(uint accent) => Contrast(accent, 0xFF1E1E1E) >= Contrast(accent, 0xFFFFFFFF) ? 0xFF1E1E1Eu : 0xFFFFFFFFu;

    /// <summary>Accent as text on a background: lightened (dark themes) or darkened (light) until it reaches 4.5:1.</summary>
    public static uint ReadableOn(uint accent, uint background)
    {
        var dark = Luminance(background) < 0.5;
        var color = accent;
        for (var i = 0; i < 12 && Contrast(color, background) < 4.5; i++)
        {
            color = dark ? Lighten(color, 0.12) : Darken(color, 0.12);
        }

        return color;
    }
}

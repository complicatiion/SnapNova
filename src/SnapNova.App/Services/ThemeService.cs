using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using SnapNova.Core.Theming;
using SnapNova.Platform.Windows.Shell;

namespace SnapNova.App.Services;

/// <summary>
/// Themes: Mica Dark (default), Mica Light, SnapNova Dark/Light, System (Mica, follows Windows).
/// Mica = the solid Windows 11 colours, radii and font – no transparency, no backdrop. SnapNova themes use the tokens
/// of Colors.axaml; Mica and the Windows accent colour are an overlay dictionary on top. The tray menu follows too.
/// </summary>
public static class ThemeService
{
    public const string AccentOrange = "orange";
    public const string AccentWindows = "windows";
    private const uint Orange = 0xFFFF8C00;

    private static readonly ResourceDictionary Overlay = new();
    private static string? _theme;
    private static string? _accent;
    private static bool _listening;
    private static Dictionary<ThemeVariant, PaletteValues>? _fluentDefaults;

    /// <summary>Theme actually shown (resolved "system").</summary>
    public static string Current { get; private set; } = ThemeCatalog.Default;

    /// <summary>Accent colour in use (orange or the Windows accent).</summary>
    public static Color AccentColor { get; private set; } = Color.FromUInt32(Orange);

    public static event Action? Applied;

    public static void Apply(string? theme, string? accent = null)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        _theme = theme;
        _accent = accent ?? _accent ?? AccentOrange;
        Listen(app);

        var resolved = ThemeCatalog.Resolve(theme, SystemIsDark(app));
        var dark = ThemeCatalog.IsDark(resolved);
        var mica = ThemeCatalog.IsMica(resolved);
        var accentColor = _accent == AccentWindows && WindowsAccent(app) is { } windows ? windows : Orange;
        Current = resolved;
        AccentColor = Color.FromUInt32(accentColor);

        BuildOverlay(mica, dark, accentColor);
        if (!app.Resources.MergedDictionaries.Contains(Overlay))
        {
            app.Resources.MergedDictionaries.Add(Overlay); // last = wins over Colors.axaml
        }

        ApplyFluent(app, mica, dark, accentColor);
        app.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        if (OperatingSystem.IsWindows())
        {
            MenuTheme.Apply(dark);
        }

        WindowChrome.RefreshAll();
        Applied?.Invoke();
    }

    private static void BuildOverlay(bool mica, bool dark, uint accent)
    {
        var values = new Dictionary<string, uint>();
        uint card;
        if (mica)
        {
            // Windows 11 colours (solid: Mica base without the wallpaper tint).
            var palette = dark
                ? new (string, uint)[]
                {
                    ("BgApp", 0xFF202020), ("BgSidebar", 0xFF1C1C1C), ("SurfaceCard", 0xFF2B2B2B), ("SurfaceRaised", 0xFF323232),
                    ("SurfaceHover", 0xFF3A3A3A), ("Border", 0xFF3A3A3A), ("TextPrimary", 0xFFFFFFFF), ("TextSecondary", 0xFFC5C5C5),
                    ("TextDisabled", 0xFF787878)
                }
                : new (string, uint)[]
                {
                    ("BgApp", 0xFFF3F3F3), ("BgSidebar", 0xFFEBEBEB), ("SurfaceCard", 0xFFFBFBFB), ("SurfaceRaised", 0xFFFFFFFF),
                    ("SurfaceHover", 0xFFF0F0F0), ("Border", 0xFFE5E5E5), ("TextPrimary", 0xFF1B1B1B), ("TextSecondary", 0xFF5F5F5F),
                    ("TextDisabled", 0xFF9E9E9E)
                };
            foreach (var (key, value) in palette)
            {
                values[key] = value;
            }

            card = values["SurfaceCard"];
        }
        else
        {
            card = dark ? 0xFF2A2A2AU : 0xFFFFFFFFU;
        }

        // Accent tokens: derived for Mica and for the Windows accent; the SnapNova themes keep their tuned orange.
        if (mica || accent != Orange)
        {
            values["Accent"] = accent;
            values["AccentHover"] = ColorMath.Lighten(accent, 0.18);
            values["AccentPressed"] = ColorMath.Darken(accent, 0.1);
            values["AccentText"] = ColorMath.ReadableOn(accent, card);
            values["AccentSoft"] = ColorMath.Blend(card, accent, dark ? 0.18 : 0.14);
            values["MenuHover"] = ColorMath.Blend(card, accent, dark ? 0.28 : 0.22);
        }

        Overlay.Clear();
        foreach (var (key, value) in values)
        {
            var color = Color.FromUInt32(value);
            Overlay["Color" + key] = color;
            Overlay["Brush" + key] = new SolidColorBrush(color);
        }

        if (accent != Orange)
        {
            Overlay["BrushOnAccent"] = new SolidColorBrush(Color.FromUInt32(ColorMath.OnAccent(accent)));
            var gradient = Gradient(ColorMath.Lighten(accent, 0.2), ColorMath.Darken(accent, 0.12), vertical: false);
            Overlay["BrushBrandGradient"] = gradient;
            Overlay["BrushNavMarker"] = Gradient(ColorMath.Lighten(accent, 0.2), ColorMath.Darken(accent, 0.12), vertical: true);
        }

        if (mica)
        {
            // Windows 11 shapes and font.
            Overlay["RadiusLarge"] = new CornerRadius(8);
            Overlay["RadiusMedium"] = new CornerRadius(4);
            Overlay["AppFont"] = new FontFamily("Segoe UI Variable Text, Segoe UI, $Default");
        }
    }

    private static LinearGradientBrush Gradient(uint from, uint to, bool vertical) => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = vertical ? new RelativePoint(0, 1, RelativeUnit.Relative) : new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.FromUInt32(from), 0), new GradientStop(Color.FromUInt32(to), 1) }
    };

    /// <summary>Fluent controls (combo boxes, text boxes, check marks) take their colours from the Fluent palette.</summary>
    private static void ApplyFluent(Application app, bool mica, bool dark, uint accent)
    {
        if (app.Styles.OfType<FluentTheme>().FirstOrDefault() is not { } fluent)
        {
            return;
        }

        _fluentDefaults ??= fluent.Palettes.ToDictionary(p => p.Key, p => PaletteValues.From(p.Value));
        var variant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        if (!fluent.Palettes.TryGetValue(variant, out var palette) || !_fluentDefaults.TryGetValue(variant, out var defaults))
        {
            return;
        }

        defaults.ApplyTo(palette);
        if (mica)
        {
            if (dark)
            {
                palette.RegionColor = Color.FromUInt32(0xFF202020);
                palette.AltHigh = Color.FromUInt32(0xFF202020);
                palette.ChromeLow = Color.FromUInt32(0xFF2B2B2B);
                palette.ChromeMediumLow = Color.FromUInt32(0xFF2D2D2D);
                palette.ChromeMedium = Color.FromUInt32(0xFF323232);
                palette.ListLow = Color.FromUInt32(0xFF383838);
                palette.ListMedium = Color.FromUInt32(0xFF3D3D3D);
            }
            else
            {
                // Only values App.axaml sets for light (unset palette entries stay unset).
                palette.RegionColor = Color.FromUInt32(0xFFF3F3F3);
            }
        }

        if (mica || accent != Orange)
        {
            palette.Accent = Color.FromUInt32(dark ? accent : ColorMath.Darken(accent, 0.12));
        }
    }

    private static bool SystemIsDark(Application app) =>
        app.PlatformSettings?.GetColorValues().ThemeVariant != PlatformThemeVariant.Light;

    private static uint? WindowsAccent(Application app) =>
        app.PlatformSettings?.GetColorValues() is { } values ? values.AccentColor1.ToUInt32() | 0xFF000000u : null;

    /// <summary>Windows switched light/dark or its accent: "system" and the Windows accent follow at once.</summary>
    private static void Listen(Application app)
    {
        if (_listening || app.PlatformSettings is not { } platform)
        {
            return;
        }

        _listening = true;
        platform.ColorValuesChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (string.Equals(_theme, ThemeCatalog.System, StringComparison.OrdinalIgnoreCase) || _accent == AccentWindows)
            {
                Apply(_theme, _accent);
            }
            else
            {
                Applied?.Invoke(); // taskbar mode may have changed (tray icon)
            }
        });
    }

    /// <summary>Copy of the palette values from App.axaml, to switch back from Mica to the SnapNova themes.</summary>
    private sealed record PaletteValues(Color Accent, Color Region, Color AltHigh, Color ListLow, Color ListMedium, Color ChromeMediumLow,
        Color ChromeMedium, Color ChromeLow)
    {
        public static PaletteValues From(ColorPaletteResources p) =>
            new(p.Accent, p.RegionColor, p.AltHigh, p.ListLow, p.ListMedium, p.ChromeMediumLow, p.ChromeMedium, p.ChromeLow);

        /// <summary>Restores only values that were set (writing an empty colour would make controls transparent).</summary>
        public void ApplyTo(ColorPaletteResources p)
        {
            static void Set(Color value, Action<Color> apply)
            {
                if (value != default)
                {
                    apply(value);
                }
            }

            Set(Accent, c => p.Accent = c);
            Set(Region, c => p.RegionColor = c);
            Set(AltHigh, c => p.AltHigh = c);
            Set(ListLow, c => p.ListLow = c);
            Set(ListMedium, c => p.ListMedium = c);
            Set(ChromeMediumLow, c => p.ChromeMediumLow = c);
            Set(ChromeMedium, c => p.ChromeMedium = c);
            Set(ChromeLow, c => p.ChromeLow = c);
        }
    }
}

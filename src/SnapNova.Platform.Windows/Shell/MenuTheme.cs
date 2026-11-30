using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SnapNova.Platform.Windows.Shell;

/// <summary>
/// Native popup menus (tray menu) in SnapNova's theme instead of the Windows app mode. Uses the uxtheme exports by
/// ordinal (SetPreferredAppMode 135, FlushMenuThemes 136) that Explorer and many apps use since Windows 10 1903;
/// on older systems nothing happens.
/// </summary>
public static class MenuTheme
{
    private enum PreferredAppMode
    {
        Default = 0,
        AllowDark = 1,
        ForceDark = 2,
        ForceLight = 3
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int SetPreferredAppModeFn(PreferredAppMode mode);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void FlushMenuThemesFn();

    private static SetPreferredAppModeFn? _setMode;
    private static FlushMenuThemesFn? _flush;
    private static bool _loaded;

    public static void Apply(bool dark)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362) || !Load())
        {
            return;
        }

        try
        {
            _setMode!(dark ? PreferredAppMode.ForceDark : PreferredAppMode.ForceLight);
            _flush?.Invoke();
        }
        catch (Exception e) when (e is SEHException or AccessViolationException or EntryPointNotFoundException)
        {
        }
    }

    /// <summary>Windows taskbar in light mode (tray icon must be dark to stay visible).</summary>
    public static bool TaskbarIsLight()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("SystemUsesLightTheme") is int value && value != 0;
    }

    private static bool Load()
    {
        if (_loaded)
        {
            return _setMode is not null;
        }

        _loaded = true;
        var module = LoadLibraryEx("uxtheme.dll", IntPtr.Zero, 0x00000800 /* LOAD_LIBRARY_SEARCH_SYSTEM32 */);
        if (module == IntPtr.Zero)
        {
            return false;
        }

        var setMode = GetProcAddress(module, new IntPtr(135));
        var flush = GetProcAddress(module, new IntPtr(136));
        if (setMode == IntPtr.Zero)
        {
            return false;
        }

        _setMode = Marshal.GetDelegateForFunctionPointer<SetPreferredAppModeFn>(setMode);
        _flush = flush == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<FlushMenuThemesFn>(flush);
        return true;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryEx(string name, IntPtr file, uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, IntPtr ordinal);
}

using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using SnapNova.App.ViewModels;

namespace SnapNova.App.Views;

/// <summary>
/// Template for the pages of the main window. Before, a DataTemplate created a new view on every page change – the
/// settings page alone has several hundred controls. Now each page keeps its view (gallery and recycle bin have their own).
/// </summary>
public sealed class PageViewCache : IDataTemplate
{
    private readonly ConditionalWeakTable<PageViewModel, Control> _views = new();

    public bool Match(object? data) => data is GalleryViewModel or SettingsViewModel or AboutViewModel;

    public Control? Build(object? param)
    {
        if (param is not PageViewModel page)
        {
            return null;
        }

        if (_views.TryGetValue(page, out var cached))
        {
            return cached;
        }

        Control view = page switch
        {
            GalleryViewModel => new GalleryView(),
            SettingsViewModel => new SettingsView(),
            AboutViewModel => new AboutView(),
            _ => new TextBlock { Text = page.Title }
        };
        view.DataContext = page;
        _views.Add(page, view);
        return view;
    }
}

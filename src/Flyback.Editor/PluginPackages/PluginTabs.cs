using Avalonia;
using Avalonia.Controls;

namespace Flyback.Editor.PluginPackages;

/// <summary>The plugins window's Plugins and Packs tabs, under its one search box.</summary>
internal static class PluginTabs
{
    /// <param name="site">The site's packs, or null where there is no preset site.</param>
    public static TabControl Of(Control plugins, InstalledPackSection installed, PackSiteSection? site) => new()
    {
        Name = "pluginTabs",
        Padding = new Thickness(0, 4, 0, 0),
        Items =
        {
            new TabItem { Name = "pluginsTab", Header = "Plugins", Content = plugins },
            new TabItem { Name = "packsTab", Header = "Packs", Content = PackPage.Of(installed, site) },
        },
    };
}

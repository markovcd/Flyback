using Avalonia;
using Avalonia.Controls;

namespace Flyback.Editor.PluginPackages;

/// <summary>The plugins window's Plugins and Packs tabs, under its one search box.</summary>
internal static class PluginTabs
{
    /// <summary>
    /// The two tabs, the Packs one shown once the site shares a pack, so a site with none
    /// shows an empty tab to nobody.
    /// </summary>
    public static TabControl Of(Control plugins, PackSiteSection packs)
    {
        packs.View.Width = 640;
        packs.View.Margin = new Thickness(16, 0, 16, 16);

        var packTab = new TabItem { Name = "packsTab", Header = "Packs", Content = packs.View, IsVisible = packs.Shares };

        packs.Shared += () => packTab.IsVisible = true;

        return new TabControl
        {
            Name = "pluginTabs",
            Padding = new Thickness(0, 4, 0, 0),
            Items =
            {
                new TabItem { Name = "pluginsTab", Header = "Plugins", Content = plugins },
                packTab,
            },
        };
    }
}

using Avalonia;
using Avalonia.Controls;

namespace Flyback.Editor.PluginPackages;

/// <summary>The plugins window's Plugins and Packs tabs, under its one search box.</summary>
internal static class PluginTabs
{
    /// <summary>
    /// The two tabs, the Packs one shown once a pack is installed or the site shares one,
    /// so an empty tab shows to nobody.
    /// </summary>
    /// <param name="site">The site's packs, or null where there is no preset site.</param>
    public static TabControl Of(Control plugins, InstalledPackSection installed, PackSiteSection? site)
    {
        var packs = PackPage.Of(installed, site);
        var packTab = new TabItem { Name = "packsTab", Header = "Packs", Content = packs };

        void Show() => packTab.IsVisible = installed.Any || site?.Shares == true;

        if (site is not null)
        {
            site.Shared += Show;
            site.Installed += Show;
        }

        Show();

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

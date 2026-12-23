using Avalonia;
using Avalonia.Controls;

namespace Flyback.Editor.PluginPackages;

/// <summary>The installed packs above the site's, each list told when the other changes.</summary>
internal static class PackPage
{
    /// <param name="site">The site's packs, or null where there is no preset site.</param>
    public static StackPanel Of(InstalledPackSection installed, PackSiteSection? site)
    {
        var page = new StackPanel { Name = "packsPage", MaxWidth = 640, Margin = new Thickness(16, 0, 16, 16), Spacing = 6, Children = { installed.View } };

        if (site is not null)
        {
            page.Children.Add(site.View);
            site.Installed += installed.Reread;
            installed.Changed += site.Reoffer;
        }

        return page;
    }
}

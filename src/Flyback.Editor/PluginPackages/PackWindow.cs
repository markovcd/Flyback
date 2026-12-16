using Avalonia;
using Avalonia.Controls;
using Flyback.Editor.Canvas;
using Flyback.Editor.Controls;
using Flyback.Editor.Notices;
using Flyback.Editor.Packs;
using Flyback.Editor.Site;
using Flyback.Plugins.Hosting;
using Flyback.Ui.Controls;

namespace Flyback.Editor.PluginPackages;

/// <summary>The packs installed here and the ones the preset site shares, where plugins are not installed: in a page and on a phone.</summary>
internal sealed class PackWindow(PackShelf packs, SiteAccess site, IDialog dialog, CanvasHistory canvas) : IReactTo<PacksAsked>
{
    public Task On(PacksAsked notice) => ShowAsync();

    public async Task ShowAsync()
    {
        var search = new TextBox
        {
            Name = "pack-filter",
            PlaceholderText = "Search packs by name or module",
            FontSize = Text.Body,
            Margin = new Thickness(16, 8, 16, 2),
        };

        var installed = new InstalledPackSection(packs.Installed, id => packs.Remove(id, canvas.Patch));

        using var shared = site.Root is { } root
            ? new PackSiteSection(new PackSite(site.Http, root), packs.Versions, pack => InstallAsync(new PackSite(site.Http, root), pack), search)
            : null;

        if (shared is not null) _ = shared.AskAsync();

        await dialog.Show("Packs", PackPage.Of(installed, shared), shared is null ? null : search, fill: true);
    }

    private async Task<string?> InstallAsync(PackSite from, SitePack pack) =>
        await packs.InstallAsync(from, pack, CancellationToken.None);
}

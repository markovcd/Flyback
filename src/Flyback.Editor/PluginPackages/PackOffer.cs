using Flyback.Editor.Controls;
using Flyback.Editor.Packs;
using Flyback.Editor.Shell;
using Flyback.Editor.Site;
using Flyback.Engine.Graph;
using Flyback.Plugins.Hosting;

namespace Flyback.Editor.PluginPackages;

/// <summary>Offers the module packs a refused patch needs from the preset site, and installs them if asked.</summary>
internal sealed class PackOffer(PackShelf packs, SiteAccess site, EditorHost host, IDialog dialog, PluginCatalog plugins)
{
    /// <summary>
    /// Asks the site for the packs <paramref name="loaded"/>'s unknown modules come from,
    /// and installs them if the answer is yes. Silent where there is no site, no packs
    /// folder or nothing to offer.
    /// </summary>
    /// <returns>What the patch still lacks once its packs are in, or null where nothing was installed.</returns>
    public async Task<PatchLoad?> OfferAsync(PatchLoad loaded)
    {
        if (loaded.UnknownModules.Count == 0 || site.Root is not { } root || !packs.Installs) return null;

        var shared = new PackSite(site.Http, root);
        IReadOnlyList<SitePack> found;

        using (var cancel = new CancellationTokenSource(host.SiteWait))
            found = await MissingPacks.FoundAsync(shared, loaded, cancel.Token);

        if (found.Count == 0) return null;

        if (!await dialog.Show<bool>(MissingPacksView.Title, a => MissingPacksView.View(found, a))) return null;

        foreach (var pack in found) await packs.InstallAsync(shared, pack, CancellationToken.None);

        return loaded with
        {
            MissingProviders = [.. loaded.MissingProviders.Where(provider => !plugins.Modules.HasProvider(provider.Id))],
            UnknownModules = [.. loaded.UnknownModules.Where(module => plugins.Modules.Get(module) is null)],
        };
    }
}

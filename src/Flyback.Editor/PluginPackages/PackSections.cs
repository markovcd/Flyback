using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Flyback.Editor.Canvas;
using Flyback.Editor.Packs;
using Flyback.Editor.Shell;
using Flyback.Editor.Site;
using Flyback.Plugins.Hosting;

namespace Flyback.Editor.PluginPackages;

/// <summary>Makes the two lists of packs, the installed and the site's, for the packs window and the plugins window's Packs tab.</summary>
internal sealed class PackSections(PackShelf packs, SiteAccess site, IFilePickers pickers, CanvasHistory canvas)
{
    /// <summary>The packs installed here, or null where this editor installs none.</summary>
    public InstalledPackSection? Installed() =>
        packs.Installs ? new InstalledPackSection(packs.Installed, id => packs.Remove(id, canvas.Patch), InstallFileAsync) : null;

    /// <summary>The packs the preset site shares, or null where there is no site.</summary>
    /// <param name="search">The window's search box.</param>
    public PackSiteSection? Shared(TextBox search)
    {
        if (site.Root is not { } root) return null;

        var from = new PackSite(site.Http, root);

        return new PackSiteSection(from, packs.Versions, async pack => await packs.InstallAsync(from, pack, CancellationToken.None), search);
    }

    private async Task<string?> InstallFileAsync()
    {
        var picked = await pickers.Open(new FilePickerOpenOptions
        {
            Title = "Install a module pack",
            AllowMultiple = false,
            FileTypeFilter = [PatchFileKinds.PackKind],
        });

        return picked is [var file, ..] ? await packs.InstallAsync(file, CancellationToken.None) : null;
    }
}

using System.Text.Json;
using Flyback.Core.Graph;
using Flyback.Engine.Graph;
using Flyback.Plugins.Hosting;

namespace Flyback.Viewer.Web;

/// <summary>A patch file from the preset site made whole with the site's packs it needs, carried as a bundle carries them.</summary>
internal static class SitePackFetch
{
    /// <summary>How long the site is given to list and serve the packs before the patch is opened without them.</summary>
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    /// <summary>
    /// <paramref name="bytes"/> as a bundle carrying the packs its unknown modules come from, or
    /// null where it needs none, is not a patch, or the site at <paramref name="root"/> has none of them.
    /// </summary>
    public static async Task<byte[]?> CarryingAsync(string name, byte[] bytes, ModuleCatalog modules, Uri root)
    {
        LoadedBundle read;

        try
        {
            read = PatchFile.Read(name, bytes, modules);
        }
        catch (Exception e) when (e is InvalidDataException or JsonException or IOException or System.Text.DecoderFallbackException)
        {
            return null;
        }

        if (read.Load is not { TooNew: false, UnknownModules.Count: > 0 } load) return null;

        using var cancel = new CancellationTokenSource(Wait);
        using var http = new HttpClient();
        var site = new PackSite(http, root);
        var packs = new List<(string Path, string Text)>();

        try
        {
            foreach (var pack in await MissingPacks.FoundAsync(site, load, cancel.Token))
                packs.Add((PatchBundle.PacksFolder + pack.Pack + InstalledPacks.Extension, await site.DownloadAsync(pack, cancel.Token)));
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or InvalidDataException)
        {
            // What came before the failure is still carried; the rest stays unknown and is said so on opening.
        }

        var (carried, added) = PatchBundle.WithCarriedPacks(modules, packs);
        if (added.Count == 0) return null;

        using var bundle = new MemoryStream();
        var files = read.Files;
        PatchBundle.Write(bundle, PatchFile.Read(name, bytes, carried).Patch, path => files.GetValueOrDefault(path), carried);

        return bundle.ToArray();
    }
}

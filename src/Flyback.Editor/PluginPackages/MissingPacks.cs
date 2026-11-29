using System.Text.Json;
using Flyback.Engine.Graph;
using Flyback.Plugins.Hosting;

namespace Flyback.Editor.PluginPackages;

/// <summary>The module packs a patch's modules come from and this Flyback does not have, looked for on the preset site.</summary>
internal static class MissingPacks
{
    /// <summary>How many of a patch's unknown modules are asked about, so a patch of a thousand unknowns asks a few.</summary>
    public const int MostAsked = 16;

    /// <summary>
    /// The site's newest pack for each unknown module of <paramref name="loaded"/>, each pack
    /// listed once, and empty where the site has none of them or does not answer.
    /// </summary>
    /// <remarks>
    /// Asked by module type id, which names one pack or none. A patch names a pack as it
    /// names a plugin, so a module a missing plugin provides is asked about too and found in none.
    /// </remarks>
    public static async Task<IReadOnlyList<SitePack>> FoundAsync(PackSite site, PatchLoad loaded, CancellationToken cancel)
    {
        var found = new List<SitePack>();

        foreach (var module in loaded.UnknownModules.Take(MostAsked))
        {
            if (found.Exists(pack => Offers(pack, module))) continue;

            try
            {
                var page = await site.SearchAsync(search: null, page: 1, cancel, module: module);

                if (page.Items.FirstOrDefault(pack => Offers(pack, module)) is { } pack && found.TrueForAll(f => f.Pack != pack.Pack))
                    found.Add(pack);
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
            {
                // A site that is down or slow leaves the patch refused, which it is anyway.
                return found;
            }
        }

        return found;
    }

    private static bool Offers(SitePack pack, string module) => pack.Modules.Any(m => m.Id == module);
}

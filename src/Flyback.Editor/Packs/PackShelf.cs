using Avalonia.Platform.Storage;
using Flyback.Core.Graph;
using Flyback.Editor.Shell;
using Flyback.Engine.Graph;
using Flyback.Engine.Packs;
using Flyback.Plugins.Hosting;

namespace Flyback.Editor.Packs;

/// <summary>
/// Keeps the module list in step with the packs folder while the editor runs: asked before
/// anything needs the modules, it reads the folder again when a pack file was added, removed
/// or written since it last looked (ADR-0243).
/// </summary>
internal sealed class PackShelf(PluginCatalog plugins, EditorFolders folders, ReportLine report, BrowserPacks browser)
{
    private string seen = InstalledPacks.Stamp(folders.PackFolder);

    /// <summary>
    /// Reads the folder again where it changed, and hands the module list the result.
    /// Packs a bundle brought stay, as do packs whose file went, so an open patch keeps its modules.
    /// </summary>
    /// <returns>Whether the folder had changed.</returns>
    public bool Refresh() => Refresh(removed: null);

    /// <param name="removed">A pack removed on purpose, which leaves the module list: kept only where the patch open uses it.</param>
    private bool Refresh((string Id, bool InUse)? removed)
    {
        var now = InstalledPacks.Stamp(folders.PackFolder);

        if (now == seen || folders.PackFolder is not { } folder) return false;

        seen = now;

        var (modules, problems) = InstalledPacks.Into(plugins.Plain, folder);

        foreach (var kept in Packs(plugins.Modules).Where(pack => !modules.HasProvider(pack.Id) && (pack.Id != removed?.Id || removed.Value.InUse)))
        {
            var (added, issues) = PackModules.Into(modules, kept.Text);

            if (issues.Count == 0) modules = added;
        }

        plugins.Take(modules);

        if (problems is [var first, ..])
            report.Say($"A pack in the packs folder has a problem: {first}", string.Join('\n', problems));

        return true;
    }

    /// <summary>
    /// Writes the pack in <paramref name="text"/> into the packs folder and takes its modules
    /// into the module list, saying what it did or why not.
    /// </summary>
    public PackInstalled? Install(string text) => Take(text).Installed;

    /// <summary><see cref="Install"/>, with what it said.</summary>
    private (PackInstalled? Installed, string Said) Take(string text)
    {
        if (folders.PackFolder is not { } folder) return (null, Said("Pack not installed: this editor has no packs folder."));

        var (installed, problems) = InstalledPacks.Install(plugins.Plain, folder, text);

        if (installed is null)
        {
            var refused = $"Pack not installed: {problems[0]}";
            report.Say(refused, string.Join('\n', problems));
            return (null, refused);
        }

        Refresh();

        var kept = browser.Keep(folder);
        var names = string.Join(", ", installed.Modules.Select(id => plugins.Modules.Get(id)?.Name ?? id));

        var said = installed.Replaced is { } was && was != installed.Version
            ? $"Updated pack {installed.Id} from {was} to {installed.Version}: {names}."
            : $"Installed pack {installed.Id} {installed.Version}: {names}. Its modules are in the module list.";

        return (installed, Said(kept ? said : said + NotKept));
    }

    /// <summary>Reads the pack in <paramref name="file"/> and installs it, saying how that went.</summary>
    /// <returns>What became of it, for the window that asked.</returns>
    public async Task<string> InstallAsync(IStorageFile file, CancellationToken cancel)
    {
        byte[] bytes;

        try
        {
            await using var stream = await file.OpenReadAsync();
            bytes = await PackText.ReadAsync(stream, cancel);
        }
        catch (Exception ex)
        {
            return Said($"Pack not installed: {file.Name}. {ex.Message}");
        }

        return PackText.Decode(bytes) is { } text
            ? Take(text).Said
            : Said($"Pack not installed: {file.Name} is not text.");
    }

    /// <summary>Whether this editor installs packs at all: it has a folder to keep them in.</summary>
    public bool Installs => folders.PackFolder is not null;

    /// <summary>Each pack the packs folder holds, by id, with its version.</summary>
    public IReadOnlyDictionary<string, string> Versions() =>
        Installed().DistinctBy(pack => pack.Id).ToDictionary(pack => pack.Id, pack => pack.Version, StringComparer.Ordinal);

    /// <summary>Every pack in the packs folder that reads cleanly.</summary>
    public IReadOnlyList<PackFile> Installed() => InstalledPacks.Packs(plugins.Plain, folders.PackFolder);

    /// <summary>
    /// Deletes the pack <paramref name="id"/> from the packs folder and takes its modules out of the
    /// module list, saying what it did or why not. Where <paramref name="open"/> uses it, its modules stay for that patch.
    /// </summary>
    /// <param name="id"></param>
    /// <param name="open">The patch open in the editor.</param>
    /// <returns>What became of it, for the row that asked.</returns>
    public string Remove(string id, Patch open)
    {
        if (folders.PackFolder is not { } folder) return Said("Pack not removed: this editor has no packs folder.");

        var (removed, problem) = InstalledPacks.Remove(plugins.Plain, folder, id);

        if (problem is not null) return Said($"Pack not removed: {problem}");

        var inUse = PatchBundle.Packs(open, plugins.Modules).Any(pack => pack.Id == id);

        Refresh((id, inUse));

        var kept = browser.Keep(folder);
        var said = inUse
            ? $"Removed pack {id} {removed[0].Version}. The open patch uses it, so its modules stay until Flyback starts again."
            : $"Removed pack {id} {removed[0].Version}. Its modules are out of the module list.";

        return Said(said + (kept ? "" : NotKept));
    }

    private const string NotKept = " This browser would not keep the change, so it lasts only until the page closes.";

    private string Said(string text)
    {
        report.Say(text);
        return text;
    }

    /// <summary>Downloads <paramref name="pack"/> from <paramref name="site"/> and installs it, saying how that went.</summary>
    /// <returns>What became of it, for the row that asked.</returns>
    public async Task<string> InstallAsync(PackSite site, SitePack pack, CancellationToken cancel)
    {
        string text;

        try
        {
            text = await site.DownloadAsync(pack, cancel);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidDataException)
        {
            var refused = $"Pack not installed: {pack.Pack} {pack.Version}. {ex.Message}";
            report.Say(refused);
            return refused;
        }

        return Install(text) is { } installed
            ? $"{installed.Id} {installed.Version} is installed, and its modules are in the module list."
            : $"Pack not installed: {pack.Pack} {pack.Version}. The status bar says why.";
    }

    private static IEnumerable<PackSource> Packs(ModuleCatalog modules) => modules.All
        .Select(PackModules.SourceOf)
        .OfType<PackSource>()
        .DistinctBy(pack => pack.Id);
}

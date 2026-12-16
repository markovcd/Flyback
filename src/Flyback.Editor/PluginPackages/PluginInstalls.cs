using Avalonia.Platform.Storage;
using Flyback.Core.Graph;
using Flyback.Editor.Canvas;
using Flyback.Editor.Controls;
using Flyback.Editor.Hubs;
using Flyback.Editor.Notices;
using Flyback.Editor.Shell;
using Flyback.Editor.Site;
using Flyback.Editor.Statistics;
using Flyback.Engine.Graph;
using Flyback.Plugins.Hosting;
using Flyback.Ui;

namespace Flyback.Editor.PluginPackages;

/// <summary>
/// Installing, updating and removing a plugin, from a <c>.fbkp</c> opened with
/// Flyback or from the plugins window (ADR-0132, ADR-0148).
/// </summary>
internal sealed class PluginInstalls : IReactTo<PluginsAsked>, IReactTo<PluginsMissing>
{
    private readonly IDialog dialog;
    private readonly PluginHubFactory pluginHubs;
    private readonly PluginInstallerFactory installers;
    private readonly PluginCatalog plugins;
    private readonly ReportLine report;
    private readonly string? pluginFolder;
    private readonly bool canRestart;
    private readonly SiteAccess site;
    private readonly EditorHost host;
    private readonly Playback playback;
    private readonly Reactions reactions;
    private readonly Usage usage;
    private readonly Packs.PackShelf packs;
    private readonly PackOffer packOffer;
    private readonly CanvasHistory canvas;

    /// <summary>
    /// The patch the plugins window was opened for, which a restart from inside it opens
    /// again, by then with the plugin it was refused for. Null at every other moment,
    /// so installing something unrelated reopens nothing.
    /// </summary>
    private Reopen? refused;

    /// <param name="folders">Where a package's plugin is installed.</param>
    /// <param name="host">Whether a restart is offered, and whether plugins are installed at all.</param>
    /// <param name="site">Where the plugins window lists shared plugins from.</param>
    /// <param name="playback">The sound device the plugins window says what opened.</param>
    public PluginInstalls(
        PluginCatalog plugins,
        ReportLine report,
        EditorFolders folders,
        EditorHost host,
        SiteAccess site,
        Playback playback,
        IDialog dialog,
        PluginHubFactory pluginHubs,
        PluginInstallerFactory installers,
        Reactions reactions,
        Usage usage,
        Packs.PackShelf packs,
        PackOffer packOffer,
        CanvasHistory canvas)
    {
        this.packs = packs;
        this.canvas = canvas;
        this.packOffer = packOffer;
        this.reactions = reactions;
        this.usage = usage;
        this.dialog = dialog;
        this.pluginHubs = pluginHubs;
        this.installers = installers;
        this.plugins = plugins;
        this.report = report;
        pluginFolder = folders.PluginFolder;
        canRestart = host.Relaunch is not null;
        this.site = site;
        this.host = host;
        this.playback = playback;
    }

    public Task On(PluginsMissing notice) => OfferMissingAsync(notice.Load, notice.Reopen);

    public Task On(PluginsAsked notice)
    {
        usage.Count(Used.Plugins);
        return ShowAsync();
    }

    /// <summary>
    /// What the patch the plugins window was opened for was short of, so an install
    /// can say how many are still to come. Empty at every other moment.
    /// </summary>
    public IReadOnlyList<SitePlugin> Awaited { get; set; } = [];

    /// <summary>
    /// Offers what <paramref name="loaded"/> was refused for: the module packs the preset
    /// site shares, then the plugins the plugin site has a build of for this system
    /// (ADR-0135). Silent where it has none or there is no site: the refusal has been said
    /// already, and an offer of nothing is worse than none.
    /// </summary>
    /// <param name="open">
    /// What this patch was, so it can be opened again once its packs are in, or once a
    /// restart brings the plugin.
    /// </param>
    public async Task OfferMissingAsync(PatchLoad loaded, Reopen? open = null)
    {
        if (await packOffer.OfferAsync(loaded) is { } left)
        {
            if (left.IsComplete)
            {
                if (open is not null) await reactions.RaiseAsync(new ReopenAsked(open));
                return;
            }

            loaded = left;
        }

        if (loaded.MissingProviders.Count == 0 || PluginSite.For(site, host) is not { } shared) return;

        using var cancel = new CancellationTokenSource(host.SiteWait);

        var found = await MissingPlugins.FoundAsync(shared, loaded, cancel.Token);

        if (found.Count == 0) return;

        if (!await dialog.Show<bool>(MissingPluginsView.Title, a => MissingPluginsView.View(found, a))) return;

        // Live only while that window is up: coming back from it is nothing having been
        // installed, or something having been that a restart was not asked for.
        refused = open;
        Awaited = found;

        try
        {
            await ShowAsync(found);
        }
        finally
        {
            refused = null;
            Awaited = [];
        }
    }

    /// <summary>
    /// Shows what the package says it is and installs it if asked. Leaves the patch
    /// alone, so nothing unsaved is asked about.
    /// </summary>
    public async Task InstallAsync(IStorageFile file)
    {
        PluginPackage package;

        try
        {
            await using var stream = await file.OpenReadAsync();
            package = await Task.Run(() => PluginPackage.ReadAsync(stream));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            report.Say($"{file.Name} was not installed. {ex.Message}");
            return;
        }

        if (await InstallPackageAsync(package) is { } said) report.Say(said);
    }

    /// <summary>
    /// Asks whether to install <paramref name="package"/> and does so if told to.
    /// </summary>
    /// <returns>What became of it, or null where the question was canceled or Flyback is restarting.</returns>
    private async Task<string?> InstallPackageAsync(PluginPackage package)
    {
        var platform = PluginPackage.ThisPlatform;
        var installer = installers.Create();
        var refusal = installer is null ? "This window has no plugins folder." : installer.Refusal(package, platform);
        var described = package.DescriptionFor(platform);
        var replacing = described is null ? null : installer?.Replacing(described.Assembly);
        var change = described is null ? PluginChange.Install : PluginChanges.Of(replacing?.Description, described);

        var removable = described is not null && installer?.Removal(described.Assembly) is null;

        var awaiting = Awaiting(installer, described?.Assembly);


        var answer = await dialog.Show<PluginAnswer>(
            PluginInstallView.Title(change),
            a => PluginInstallView.View(package, platform, refusal, replacing, change, a, offerRestart: canRestart && awaiting == 0, removable, awaiting));

        if (answer == PluginAnswer.Cancel) return null;

        if (answer == PluginAnswer.Remove) return Remove(installer!, described!.Assembly, (replacing?.Description ?? described).Name);

        var name = $"{described!.Name} {described.Version}";

        try
        {
            await Task.Run(() =>
            {
                using var traced = StallTrace.Step("Plugin install");

                installer!.Stage(package, platform);
            });
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return $"{name} was not installed: {ex.Message}";
        }

        usage.Count(Used.Installed);

        if (answer == PluginAnswer.InstallAndRestart
            && canRestart
            && await RestartAsync(refused)) return null;

        return $"{name} is {(change == PluginChange.Update ? "updated" : "installed")}, and loads the next time Flyback starts.";
    }

    private async Task<bool> RestartAsync(Reopen? open)
    {
        var asked = new RestartAsked(open);

        await reactions.RaiseAsync(asked);

        return asked.Restarted;
    }

    /// <summary>
    /// The plugins window: what is installed, and what the plugin site offers, to
    /// search and install from.
    /// </summary>
    /// <param name="wanted">What a patch was short of, listed first, or null for an ordinary opening.</param>
    public async Task ShowAsync(IReadOnlyList<SitePlugin>? wanted = null)
    {
        var pluginSite = PluginSite.For(site, host);
        var (run, troubles) = PluginSummary.Run(plugins, pluginFolder ?? PluginHost.DefaultDirectory, playback.Sound);
        using var hub = pluginHubs.Create(
            pluginSite,
            () => Task.Run(() => InstalledPlugins(troubles)),
            (plugin, downloaded) => InstallFromSiteAsync(pluginSite!, plugin, downloaded),
            plugin => ShowInstalledAsync(pluginSite, plugin), wanted, run);

        var installedPacks = packs.Installs ? new InstalledPackSection(packs.Installed, id => packs.Remove(id, canvas.Patch)) : null;

        using var packSection = installedPacks is not null && site.Root is { } root
            ? new PackSiteSection(new PackSite(site.Http, root), packs.Versions, pack => InstallPackAsync(new PackSite(site.Http, root), pack), hub.Search)
            : null;

        // Read before the window goes up, so the rows do not arrive above whatever is showing.
        await hub.RereadAsync();
        _ = hub.AskSiteAsync();
        if (packSection is not null) _ = packSection.AskAsync();

        await dialog.Show("Plugins", installedPacks is null ? hub.View : PluginTabs.Of(hub.View, installedPacks, packSection), hub.Header, fill: true);
    }

    /// <summary>
    /// How many of what the patch was short of would still be missing after installing
    /// <paramref name="installing"/> — counting one waiting for the next start as had,
    /// since one start loads every plugin staged by then.
    /// </summary>
    private int Awaiting(PluginInstaller? installer, string? installing)
    {
        if (Awaited.Count == 0 || installer is null) return 0;

        var had = plugins.Plugins
            .Select(plugin => Path.GetFileNameWithoutExtension(plugin.AssemblyPath))
            .Concat(installer.Waiting().Select(waiting => waiting.Description.Assembly))
            .Concat(installing is null ? [] : [installing]);

        return MissingPlugins.StillNeeded(Awaited, had);
    }

    private async Task<string?> InstallPackAsync(PackSite packSite, SitePack pack) =>
        await packs.InstallAsync(packSite, pack, CancellationToken.None);

    private async Task<string?> InstallFromSiteAsync(PluginSite pluginSite, SitePlugin plugin, Action downloaded)
    {
        PluginPackage package;

        try
        {
            var bytes = await pluginSite.DownloadAsync(plugin, CancellationToken.None);

            package = await Task.Run(() => PluginPackage.ReadAsync(new MemoryStream(bytes, writable: false)));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidDataException or IOException)
        {
            return $"{plugin.Plugin.Name} was not installed. {ex.Message}";
        }
        finally
        {
            downloaded();
        }

        return await InstallPackageAsync(package);
    }

    /// <summary>
    /// What an installed plugin is, read from its folder, with an update where the plugin
    /// site has a newer build and a way to remove it.
    /// </summary>
    /// <returns>What became of it, or null where nothing did.</returns>
    private async Task<string?> ShowInstalledAsync(PluginSite? pluginSite, HubInstalled plugin)
    {
        var assembly = plugin.Plugin.Assembly;
        var loaded = plugins.Plugins.FirstOrDefault(p =>
            string.Equals(Path.GetFileNameWithoutExtension(p.AssemblyPath), assembly, StringComparison.OrdinalIgnoreCase));
        var installer = installers.Create();

        var reading = Task.Run(() =>
        {
            if (loaded is not null && Path.GetDirectoryName(loaded.AssemblyPath) is { } running)
            {
                var installed = PluginInstaller.Installed(running);

                return (running, installed, installed?.Description ?? PluginDescription.OfFolder(running));
            }

            // Waiting for the next start, which moves it here.
            var waiting = installer?.Replacing(assembly);
            var target = pluginFolder is null ? null : Path.Combine(pluginFolder, assembly);

            if (waiting is not null || target is null || !Directory.Exists(target)) return (target, waiting, waiting?.Description);

            // Installed, and refused this run.
            var there = PluginInstaller.Installed(target);

            return (target, there, there?.Description ?? PluginDescription.OfFolder(target));
        });

        // Not waited for: a site that is down takes seconds to say so.
        var newer = NewerAsync(pluginSite, plugin, host.SiteWait);
        var (folder, fromPackage, described) = await reading;

        var removal = plugin.Removing ? "It is removed at the next start already."
            : installer is null ? "This window has no plugins folder."
            : installer.Removal(assembly);

        var ids = plugins.Plugins
            .Where(p => string.Equals(Path.GetFileNameWithoutExtension(p.AssemblyPath), assembly, StringComparison.OrdinalIgnoreCase))
            .Select(p => p.Info.Id);

        // Only a loaded plugin has a provider in the catalog.
        var providers = loaded is null ? [] : (described?.Modules ?? [])
            .Select(m => plugins.Modules.ProviderOf(m.TypeId))
            .OfType<ModuleProvider>()
            .Distinct()
            .Select(p => $"{p.Name} ({p.Id})");

        var result = await dialog.Show<PluginAnswer>(
            plugin.Plugin.Name,
            a => PluginInstallView.Installed(
                plugin.Plugin,
                described,
                fromPackage,
                folder,
                plugin.State,
                a,
                Named(newer),
                removal,
                string.Join(", ", ids),
                string.Join(", ", providers)));

        return result switch
        {
            // No site row here to stop saying Downloading…, so nothing to tell.
            PluginAnswer.Download => await InstallFromSiteAsync(pluginSite!, (await newer)!, () => { }),
            PluginAnswer.Remove => Remove(installer!, assembly, plugin.Plugin.Name),
            _ => null,
        };
    }

    /// <summary>
    /// The newest build the plugin site has of <paramref name="plugin"/>, where it is newer
    /// than the one installed. Asked briefly, and null where the site does not answer.
    /// </summary>
    private static async Task<SitePlugin?> NewerAsync(PluginSite? site, HubInstalled plugin, TimeSpan wait)
    {
        if (site is null) return null;

        using var cancel = new CancellationTokenSource(wait);

        try
        {
            var found = await site.SearchAsync(plugin.Plugin.Assembly, tag: null, page: 1, cancel.Token);

            return found.Items
                .Where(p => string.Equals(p.Plugin.Assembly, plugin.Plugin.Assembly, StringComparison.OrdinalIgnoreCase))
                .Where(p => PluginChanges.Compare(p.Plugin.Version, plugin.Version) > 0)
                .OrderDescending(Comparer<SitePlugin>.Create((a, b) => PluginChanges.Compare(a.Plugin.Version, b.Plugin.Version) ?? 0))
                .FirstOrDefault();
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private static async Task<string?> Named(Task<SitePlugin?> newer) =>
        await newer is { } found ? $"{found.Plugin.Name} {found.Plugin.Version}" : null;

    /// <summary>Removes the plugin in the folder <paramref name="assembly"/>, and says what became of it.</summary>
    private static string Remove(PluginInstaller installer, string assembly, string name)
    {
        try
        {
            return installer.Remove(assembly)
                ? $"{name} is removed."
                : $"{name} is removed the next time Flyback starts.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"{name} was not removed: {ex.Message}";
        }
    }

    /// <summary>
    /// Every plugin this run loaded, and every one waiting for the next start, read
    /// from its folder. Reads assemblies, so it is kept off the UI thread.
    /// </summary>
    /// <param name="troubles">What went wrong this run, by plugin folder. A folder in it that loaded nothing is listed too.</param>
    private IReadOnlyList<HubInstalled> InstalledPlugins(IReadOnlyDictionary<string, string>? troubles = null)
    {
        troubles ??= new Dictionary<string, string>();

        var unexplained = troubles.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var installer = installers.Create();
        var waiting = installer is null ? [] : installer.Waiting().ToDictionary(p => p.Description.Assembly, StringComparer.OrdinalIgnoreCase);
        var removing = installer?.Removing() ?? new HashSet<string>();

        var listed = new List<HubInstalled>();

        foreach (var loaded in plugins.Plugins)
        {
            var assembly = Path.GetFileNameWithoutExtension(loaded.AssemblyPath);
            var described = Path.GetDirectoryName(loaded.AssemblyPath) is { } folder ? PluginDescription.OfFolder(folder) : null;

            var plugin = described is null
                ? new ListedPlugin(assembly, loaded.Info.Name, string.Empty, string.Empty, loaded.Info.Description, [], [])
                : ListedPlugin.Of(described);

            // A plugin that never set its product name is known by what it calls itself.
            if (plugin.Name == plugin.Assembly)
                plugin = plugin with { Name = loaded.Info.Name, Description = plugin.Description.Length > 0 ? plugin.Description : loaded.Info.Description };

            waiting.Remove(plugin.Assembly, out var next);
            var home = Path.GetDirectoryName(loaded.AssemblyPath) is { } at ? PluginSummary.Folder(at) : null;
            var trouble = home is not null && troubles.TryGetValue(home, out var wrong) ? wrong : null;

            if (home is not null) unexplained.Remove(home);

            listed.Add(new HubInstalled(plugin, next?.Description.Version, Loaded: true, described?.Preview?.Bytes, removing.Contains(plugin.Assembly), trouble));
        }

        // A plugin that loaded nothing has no row of its own otherwise.
        foreach (var folder in unexplained)
        {
            var described = PluginDescription.OfFolder(folder);
            var name = Path.GetFileName(folder);
            var plugin = described is null ? new ListedPlugin(name, name, string.Empty, string.Empty, string.Empty, [], []) : ListedPlugin.Of(described);

            waiting.Remove(plugin.Assembly, out var next);
            listed.Add(new HubInstalled(plugin, next?.Description.Version, Loaded: false, described?.Preview?.Bytes, removing.Contains(plugin.Assembly), Trouble: troubles[folder]));
        }

        listed.AddRange(waiting.Values.Select(p =>
            new HubInstalled(ListedPlugin.Of(p.Description), p.Description.Version, Loaded: false, p.Description.Preview?.Bytes)));

        return listed;
    }

}

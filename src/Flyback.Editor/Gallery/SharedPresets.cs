using Flyback.Editor.Files;
using Flyback.Editor.Hubs;
using Flyback.Editor.Notices;
using Flyback.Editor.Site;
using Flyback.Editor.Statistics;

namespace Flyback.Editor.Gallery;

/// <summary>
/// Opening a preset shared on the preset site: downloaded and kept the first time, and as it was
/// kept from then on.
/// </summary>
internal sealed class SharedPresets(
    SiteAccess site,
    PatchFiles files,
    UnsavedWork unsaved,
    RecordingState recording,
    ReportLine report,
    Usage usage)
    : IReactTo<ReopenAsked>
{
    /// <summary>What the gallery asks for shared presets, or null where there is no site.</summary>
    public PresetSite? Site() => site.Presets();

    /// <summary>The shared presets opened before, for when the site does not answer.</summary>
    public KeptSharedPresets Kept => site.Kept;

    /// <summary>Opens a shared preset again once what it was refused for is in.</summary>
    public Task On(ReopenAsked notice) =>
        notice.Reopen.Shared is { Length: > 0 } id ? OpenAgainAsync(id) : Task.CompletedTask;

    /// <summary>
    /// Opens the shared preset a restart was carrying, found on the site again by its id,
    /// or as it was kept where the site does not answer.
    /// </summary>
    public async Task OpenAgainAsync(string id)
    {
        if (site.Presets() is not { } at) return;

        SitePreset? shared;

        try
        {
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(15));

            shared = await at.FindAsync(id, cancel.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            if (site.Kept.Find(at.Root, id) is { } kept)
            {
                await OpenKeptAsync(kept);
                return;
            }

            report.Say("The preset this was restarted for could not be fetched from the preset site again.");
            return;
        }

        if (shared is null)
        {
            TakenDown(at, id, site.Kept.Find(at.Root, id)?.Name);
            return;
        }

        await OpenAsync(shared);
    }

    /// <summary>
    /// Opens a shared preset as a document named after it, with no folder of its own, as a
    /// preset is: the kept copy where there is one and the site has not replaced its file, and
    /// otherwise downloaded and kept. Asks about unsaved work first.
    /// </summary>
    public async Task OpenAsync(SitePreset shared)
    {
        if (RefuseWhileRecording()) return;

        if (site.Presets() is not { } at || !await unsaved.MayReplaceThePatchAsync()) return;

        if (await Task.Run(() => KeptFile(at, shared)) is { } same)
        {
            await OpenAsync(shared.Name, shared.FileName, same, shared.Id, $"Opened “{shared.Name}” from the preset site, as kept on this machine.");
            return;
        }

        report.Say($"Downloading “{shared.Name}” from the preset site…");

        byte[] bytes;
        var still = StillAsync(at, shared);

        try
        {
            bytes = await at.DownloadAsync(shared, CancellationToken.None);
        }
        catch (HttpRequestException ex) when (PresetSite.Gone(ex.StatusCode))
        {
            TakenDown(at, shared.Id, shared.Name);
            return;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            report.Say($"Could not download “{shared.Name}”: {ex.Message}", at.Root.ToString());
            return;
        }

        var stillBytes = await still;

        await Task.Run(() => site.Kept.Keep(at.Root, shared, bytes, stillBytes));

        await OpenAsync(shared.Name, shared.FileName, bytes, shared.Id);
    }

    /// <summary>Opens a preset kept from the site while the site does not answer, asking about unsaved work first.</summary>
    public async Task OpenAsync(KeptPreset kept)
    {
        if (await unsaved.MayReplaceThePatchAsync()) await OpenKeptAsync(kept);
    }

    /// <summary>
    /// Opens a shared preset's file already fetched from the preset site, as a page that
    /// was sent one does, asking first where there is unsaved work. Answers whether it opened.
    /// </summary>
    public async Task<bool> OpenAsync(string name, string fileName, byte[] bytes)
    {
        if (RefuseWhileRecording() || !await unsaved.MayReplaceThePatchAsync()) return false;

        return await OpenAsync(name, fileName, bytes, id: null);
    }

    /// <summary>Forgets a preset the site answered it no longer has, and says so.</summary>
    private void TakenDown(PresetSite at, string id, string? name)
    {
        site.Kept.Forget(at.Root, id);
        report.Say(name is null ? "The preset this was restarted for has been taken off the preset site." : $"“{name}” has been taken off the preset site.");
    }

    /// <summary>The kept copy's file, or null where there is none or the site has replaced it. The kept copy takes what the site says of it now.</summary>
    private byte[]? KeptFile(PresetSite at, SitePreset shared)
    {
        if (site.Kept.Find(at.Root, shared.Id) is not { } kept || kept.Preset.Revision != shared.Revision || site.Kept.File(kept) is not { } bytes) return null;

        site.Kept.Refresh(at.Root, shared);

        return bytes;
    }

    private static async Task<byte[]?> StillAsync(PresetSite at, SitePreset shared)
    {
        try
        {
            return await at.StillAsync(shared, CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>Opens a shared preset as it was kept when it was last opened from the site.</summary>
    private async Task OpenKeptAsync(KeptPreset kept)
    {
        if (await Task.Run(() => site.Kept.File(kept)) is not { } bytes)
        {
            report.Say($"Could not open “{kept.Name}”: what was kept of it cannot be read.");
            return;
        }

        await OpenAsync(kept.Name, kept.Preset.FileName, bytes, kept.Preset.Id, $"Opened “{kept.Name}” as it was kept, the preset site not answering.");
    }

    /// <param name="id">What the site calls it, which a restart asks for it by; null for a file the site did not name.</param>
    /// <param name="opened">What the status bar says once it is open, where it is not the usual.</param>
    private async Task<bool> OpenAsync(string name, string fileName, byte[] bytes, string? id, string? opened = null)
    {
        if (RefuseWhileRecording()) return false;

        try
        {
            var reopen = id is { Length: > 0 } ? new Reopen(Shared: id) : null;

            if (await files.OpenAsync(new PatchBytes(name, fileName, bytes, Reopen: reopen), intoText: true) is null) return false;

            usage.Count(Used.Shared);
            report.Say(opened ?? $"Opened “{name}” from the preset site.");

            return true;
        }
        catch (Exception ex)
        {
            report.Say($"Could not open “{name}”: {ex.Message}");
            return false;
        }
    }

    private bool RefuseWhileRecording() => recording.Refuses(report, "a preset");
}

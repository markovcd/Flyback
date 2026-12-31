using Flyback.Core.Graph;
using Flyback.Editor.Canvas;
using Flyback.Editor.Hubs;
using Flyback.Editor.Notices;
using Flyback.Editor.Statistics;
using Flyback.Host;
using Flyback.Plugins.Hosting;

namespace Flyback.Editor.Gallery;

/// <summary>Keeping the patch on the canvas as a preset of somebody's own, and deleting one.</summary>
/// <remarks>Saving one keeps a copy and nothing else: the patch on the canvas is still whatever document it was.</remarks>
internal sealed class SavedPresets(
    PresetLibrary library,
    NodeEditor editor,
    PatchFiles files,
    PluginCatalog plugins,
    ReportLine report,
    Usage usage,
    Reactions reactions)
{
    /// <summary>What the gallery is told about the saved run, or null where there is none.</summary>
    public YourPresets? Yours() => !library.Keeps
        ? null
        : new YourPresets(
            () => [.. library.All.Select(entry => entry.Preset)],
            CheckName,
            name => library.Named(name) is not null,
            Keep,
            Remove);

    private (bool Allowed, string Hint) CheckName(string name)
    {
        if (!library.Keeps) return (false, "");

        if (name.Trim().Length == 0) return (false, "");

        if (PresetLibrary.Refusal(name) is { } refused) return (false, refused);

        // One name, one row: the Startup patch setting and the title both know a
        // preset by its name alone.
        if (plugins.Presets.Any(preset => string.Equals(preset.Name, name.Trim(), StringComparison.CurrentCultureIgnoreCase)))
            return (false, "A built-in preset is already called that.");

        return library.Named(name) is { } already
            ? (true, $"Replaces the “{already.Name}” saved already. It will ask first.")
            : (true, "");
    }

    private async Task<bool> Keep(string name)
    {
        if (!library.Keeps) return false;

        var replacing = library.Named(name) is not null;

        try
        {
            var kept = await library.SaveAsync(name, editor.History.Patch, files.Bytes(), plugins.Modules);

            reactions.Raise(new SavedPresetsChanged());
            usage.Count(Used.KeptPreset);

            report.Say(
                replacing ? $"Replaced the preset “{kept.Name}”." : $"Saved “{kept.Name}” under Your presets.",
                $"Saved as {kept.Path}");

            return true;
        }
        catch (Exception ex)
        {
            report.Say($"Could not save the preset “{name.Trim()}”: {ex.Message}", library.Folder);
            return false;
        }
    }

    private void Remove(PatchPreset preset)
    {
        if (library.Holding(preset) is not { } kept) return;

        try
        {
            library.Remove(kept);
            report.Say($"Deleted the preset “{kept.Name}”.");
        }
        catch (Exception ex)
        {
            report.Say($"Could not delete the preset “{kept.Name}”: {ex.Message}", kept.Path);
        }

        reactions.Raise(new SavedPresetsChanged());
    }
}

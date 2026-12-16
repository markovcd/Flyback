using Flyback.Editor.Assist;
using Flyback.Editor.Canvas;
using Flyback.Editor.Hubs;
using Flyback.Engine.Graph;
using Flyback.Engine.Render;
using Flyback.Plugins.Hosting;

namespace Flyback.Editor.Files;

/// <summary>Restores the document a crash left behind into this editor run.</summary>
internal sealed class WorkRecovery(
    PatchFiles files,
    Playback playback,
    Document document,
    AssistantPanel assistant,
    NodeEditor editor,
    WorkKeeper keeper,
    PluginCatalog plugins,
    ReportLine report)
{
    /// <summary>Restores complete work and keeps it until this run saves or closes.</summary>
    public bool Restore(RecoveredWork work)
    {
        // The packs the work was made with, where they are not installed, as a bundle brings them.
        var (modules, packs) = PatchBundle.WithCarriedPacks(plugins.Modules, work.Packs?.Select(pack => (pack.Key, pack.Value)) ?? []);
        var loaded = PatchIO.Read(work.Patch, modules);

        if (!loaded.IsComplete)
        {
            report.Say($"Not restored. {loaded.Summary}", loaded.Detail);
            return false;
        }

        if (packs.Count > 0) plugins.Take(modules);

        files.Became(
            work.Name,
            work.Beside,
            work.Files is { } held ? new BundleFiles(held, files.SoundFolder, files.PictureFolder) : null);

        playback.Show(loaded.Patch);

        if (work.Source is { } text) document.TakeSource(text, saved: false);
        else document.DropSource();

        assistant.Open(work.Conversation);
        editor.History.MarkUnsaved();

        // Keep the recovered document at once before its orphan is removed.
        keeper.Keep(later: false);

        report.Say($"Restored {work.Name ?? "the patch"} after a crash. It has not been saved.");

        return true;
    }
}

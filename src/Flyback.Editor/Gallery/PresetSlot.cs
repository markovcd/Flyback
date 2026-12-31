using Avalonia.Controls;
using Flyback.Core.Graph;
using Flyback.Editor.Assist;
using Flyback.Editor.Canvas;
using Flyback.Editor.Controls;
using Flyback.Editor.Files;
using Flyback.Editor.Hubs;
using Flyback.Editor.Notices;
using Flyback.Editor.Shell;
using Flyback.Editor.Site;
using Flyback.Editor.Statistics;
using Flyback.Host;
using Flyback.Plugins.Hosting;
using Flyback.Ui.Controls;

namespace Flyback.Editor.Gallery;

/// <summary>
/// The preset slot at the head of the toolbar: which preset is on the canvas, the
/// gallery that changes it, and switching the patch to one (ADR-0148).
/// </summary>
/// <remarks>
/// Saved presets are listed after every preset the program and its plugins offer,
/// so the rows those are on stay put however many are saved. Keeping and deleting
/// those is <see cref="SavedPresets"/>', and opening a shared one <see cref="SharedPresets"/>'.
/// </remarks>
internal sealed class PresetSlot
    : IReactTo<DocumentSaved>, IReactTo<TakeMarked>, IReactTo<PatchShowing>, IReactTo<HistoryChanged>, IReactTo<StartupPatchAsked>, IReactTo<SavedPresetsChanged>
{
    private readonly IDialog dialog;
    private readonly NodeEditor editor;
    private readonly PatchFiles files;
    private readonly PluginCatalog plugins;
    private readonly ReportLine report;
    private readonly Usage usage;
    private readonly PresetGallery gallery;
    private readonly PresetAudition audition;
    private readonly PresetLibrary library;
    private readonly SavedPresets saved;
    private readonly SharedPresets shared;
    private readonly UnsavedWork unsaved;
    private readonly RecordingState recording;
    private readonly AssistantPanel assistant;
    private readonly Reactions reactions;

    /// <summary>
    /// Not shown, and never opened: what this holds is which preset is on the
    /// canvas, and its selection changing is how a pick from the gallery reaches
    /// the patch. A Picker rather than a plain list because it was the dropdown
    /// before the gallery, and its refusal to move on a keystroke is still what
    /// keeps an arrow at it from discarding the patch.
    /// </summary>
    private readonly Picker picker;
    private readonly Button button;

    /// <summary>What <see cref="picker"/> lists, which is <see cref="Ordered"/> as of the last save.</summary>
    private List<PatchPreset> offered;

    /// <summary>
    /// Which row of <see cref="picker"/> is on the canvas, or -1 for a document
    /// that did not come from that list. What a refused change puts the box back
    /// to, and what a later pick is compared against so re-choosing the same preset
    /// is a no-op rather than a rebuild.
    /// </summary>
    private int showing;

    /// <summary>Set while the picker is put back, whose own handler would otherwise rebuild the patch.</summary>
    private bool restoring;

    /// <param name="library">
    /// The presets somebody saved, or null for a window that keeps none — every test
    /// that did not ask for a folder, which must not see the ones on the machine
    /// running it.
    /// </param>
    /// <param name="saved">Keeps the patch on the canvas as a preset, and deletes one.</param>
    /// <param name="shared">Opens a preset from the preset site, and says where the gallery asks for them.</param>
    /// <param name="unsaved">The question every route out of a patch asks first.</param>
    /// <param name="assistant">Writes out a prompt typed in the gallery, and is sent it once the patch is empty.</param>
    /// <param name="reactions">Asks for the assistant's column, which a prompt sent from the gallery needs open.</param>
    public PresetSlot(
        NodeEditor editor,
        PluginCatalog plugins,
        ReportLine report,
        Usage usage,
        PatchFiles files,
        PresetGallery gallery,
        PresetAudition audition,
        PresetLibrary library,
        SavedPresets saved,
        SharedPresets shared,
        UnsavedWork unsaved,
        RecordingState recording,
        AssistantPanel assistant,
        Reactions reactions,
        IDialog dialog)
    {
        this.assistant = assistant;
        this.reactions = reactions;
        this.dialog = dialog;
        this.editor = editor;
        this.files = files;
        this.plugins = plugins;
        this.report = report;
        this.usage = usage;
        this.gallery = gallery;
        this.audition = audition;
        this.library = library;
        this.saved = saved;
        this.shared = shared;
        this.unsaved = unsaved;
        this.recording = recording;

        offered = Ordered();

        picker = new Picker
        {
            Name = "presets",
            ItemsSource = offered,
            SelectedIndex = offered.FindIndex(preset => preset.Kind != PresetKind.Blank),
            Width = 34,
            Height = 30,
            Opacity = 0,
            IsHitTestVisible = false,
            IsTabStop = false,
        };

        picker.SelectionChanged += async (_, _) => await PickedAsync();

        // The same square, glyph-only shape as open, save and tidy. It opens the
        // gallery, and a tile picked there is a row of the picker chosen, so there
        // is one road to changing the preset and it is the one that asks about
        // unsaved work.
        button = ToolbarButtons.Drawn("presets-glyph", Glyphs.Presets(), "Start from a preset patch, or save this one as a preset…", "PRESETS");
        button.Click += async (_, _) => await ShowGalleryAsync();

        // Stacked in one cell so the toolbar keeps the one slot it had.
        View = new Grid { Children = { picker, button } };
    }

    /// <summary>The slot on the toolbar.</summary>
    public Control View { get; }

    /// <summary>The button that opens the gallery, which the toolbar labels with the rest.</summary>
    internal Button Button => button;

    /// <summary>Whatever preset the list still showed, the patch just took on a file of its own.</summary>
    public Task On(DocumentSaved notice)
    {
        Clear();
        return Task.CompletedTask;
    }

    /// <summary>Whatever preset the list still showed is not the patch that arrived.</summary>
    public Task On(PatchShowing notice)
    {
        Clear();
        return Task.CompletedTask;
    }

    /// <summary>An edited preset is a patch of its own, and no longer the preset it started as.</summary>
    public Task On(HistoryChanged notice)
    {
        if (showing >= 0 && editor.History.IsModified) Clear();

        return Task.CompletedTask;
    }

    /// <summary>A take is fed from the patch, so no other patch is offered under one.</summary>
    public Task On(TakeMarked notice)
    {
        SetEnabled(!recording.Running);
        return Task.CompletedTask;
    }

    /// <summary>Enables or disables both ways to open the preset gallery.</summary>
    public void SetEnabled(bool enabled)
    {
        button.IsEnabled = enabled;
        picker.IsEnabled = enabled;
    }

    /// <summary>The preset on the canvas, or null for a document that did not come from the list.</summary>
    public PatchPreset? Showing => offered.ElementAtOrDefault(showing);

    /// <summary>Every preset the gallery and the "Startup patch" list offer, in <see cref="PresetLibrary.Ordered"/>'s order.</summary>
    public List<PatchPreset> Ordered() => PresetLibrary.Ordered(plugins.Presets, library);

    /// <summary>
    /// Picks the startup patch from the same gallery, with nothing in it to save or
    /// delete: what is chosen is a name, and Cancel drops it.
    /// </summary>
    public async Task On(StartupPatchAsked notice) => notice.Chosen = await PickStartupPatchAsync(notice.Current);

    private async Task<string?> PickStartupPatchAsync(string current)
    {
        var named = Ordered().FirstOrDefault(preset => preset.Name == current);

        var built = this.gallery.Build(
            [.. plugins.Presets],
            named,
            pointedAt: audition.PointedAt,
            yours: saved.Yours()?.ToPickFrom(),
            use: "Open on this one");

        var chosen = await dialog.Show("Startup patch", built.Tiles, fill: true, wide: true);

        audition.PointedAt(null);

        return chosen?.Name;
    }

    /// <summary>
    /// Takes the selection off the list, for a document that arrived by some other
    /// route — a patch, a bundle, or a source file.
    /// </summary>
    public void Clear()
    {
        showing = -1;
        picker.SelectedIndex = -1;
    }

    /// <summary>
    /// Opens the window on <paramref name="chosen"/>, or on
    /// <see cref="PresetLibrary.Fallback"/> for a name it no longer offers — so the title and the list agree with the
    /// canvas from the first frame (ADR-0093).
    /// </summary>
    public void StartOn(string chosen)
    {
        var at = PresetLibrary.Opening(offered, chosen);

        ArrivingPatch opened;

        try
        {
            opened = Read(offered[at]);
        }
        catch (Exception ex)
        {
            // Only a saved preset can fail here — one whose file has gone bad, or
            // that needs a plugin taken away since. The window still opens, on
            // the preset it would have opened on had none been chosen.
            report.Say($"Could not open the '{offered[at].Name}' preset: {ex.Message}");

            at = PresetLibrary.Opening(offered, "");
            opened = Read(offered[at]);
        }

        files.Became(opened);

        // Set before the patch, whose first play says which preset it is, and
        // before the picker's own index, so its handler — which rebuilds the
        // patch on a change — sees the row it is already showing and does
        // nothing: the patch below is already built.
        showing = at;

        editor.History.Open(opened.Patch);
        picker.SelectedIndex = at;
    }

    /// <summary>Opens the gallery as the Presets button does, finishing when it is closed.</summary>
    internal Task ShowGallery() => ShowGalleryAsync();

    private async Task ShowGalleryAsync()
    {
        if (RefuseWhileRecording()) return;

        usage.Count(Used.Gallery);

        var current = picker.SelectedItem as PatchPreset;
        var parts = gallery.Build(
            [.. plugins.Presets],
            current,
            pointedAt: audition.PointedAt,
            yours: saved.Yours(),
            site: shared.Site(),
            kept: shared.Kept,
            prompting: assistant.Ready);
        var chosen = await dialog.Show("Start from a preset", parts.Tiles, fill: true, wide: true);

        audition.PointedAt(null);

        if (RefuseWhileRecording()) return;

        switch (chosen)
        {
            // Looked up in the list as it is now, which a save in the gallery may have changed.
            case PatchPreset preset:
                picker.SelectedIndex = offered.IndexOf(preset);
                break;

            case SitePreset picked:
                await shared.OpenAsync(picked);
                break;

            case KeptPreset kept:
                await shared.OpenAsync(kept);
                break;

            case PromptedStart prompted:
                await StartFromPromptAsync(prompted);
                break;
        }
    }

    /// <summary>
    /// Puts an empty patch on the canvas, opens the assistant's column and sends it
    /// <paramref name="prompted"/>, written out first, and nothing at all unless the empty patch is put there.
    /// </summary>
    private async Task StartFromPromptAsync(PromptedStart prompted)
    {
        var blank = offered.Find(preset => preset.Name == PresetLibrary.Empty);

        if (blank is null || !await SwitchToAsync(blank, offered.IndexOf(blank))) return;

        await reactions.RaiseAsync(new AssistantAsked(true));

        await assistant.StartFromIdeaAsync(prompted.Prompt);
    }

    private async Task PickedAsync()
    {
        if (restoring) return;

        // Nothing on no selection, and nothing on a heading either — which
        // no pointer can land on, and so can only have been set from here.
        if (picker.SelectedItem is not PatchPreset preset) return;
        if (picker.SelectedIndex == showing) return;

        await SwitchToAsync(preset, picker.SelectedIndex);
    }

    /// <summary>Puts the preset called <paramref name="name"/> on the canvas, after the questions a pick asks; whether it is there.</summary>
    public async Task<bool> OpenAsync(string name)
    {
        var at = offered.FindIndex(preset => preset.Name == name);

        if (at >= 0) return await SwitchToAsync(offered[at], at);

        report.Say($"There is no '{name}' preset.");
        return false;
    }

    /// <summary>
    /// Puts <paramref name="preset"/>, the row <paramref name="wanted"/> of the picker, on
    /// the canvas after the questions every route out of a patch asks. Answers whether it
    /// is there.
    /// </summary>
    private async Task<bool> SwitchToAsync(PatchPreset preset, int wanted)
    {
        if (RefuseWhileRecording())
        {
            PutTheBoxBack();
            return false;
        }

        if (!await unsaved.MayReplaceThePatchAsync())
        {
            PutTheBoxBack();
            return false;
        }

        if (RefuseWhileRecording())
        {
            PutTheBoxBack();
            return false;
        }

        try
        {
            // A preset from a plugin is built here, not when it was registered,
            // so this is where a plugin that offered a patch using modules it
            // failed to add finally shows up.
            files.Arrive(Read(preset), intoText: true);

            showing = wanted;

            usage.Count(Used.Preset);

            // The question above may have been answered with a save, and a
            // save takes the selection off this list: what was saved is a
            // file, and no preset. The row that was picked is picked again,
            // or the title would name a preset the list does not show.
            PutTheBoxBack();

            return true;
        }
        catch (Exception ex)
        {
            report.Say($"Could not build the '{preset.Name}' preset: {ex.Message}");
            PutTheBoxBack();

            return false;
        }
    }

    private void PutTheBoxBack()
    {
        restoring = true;
        picker.SelectedIndex = showing;
        restoring = false;
    }

    private bool RefuseWhileRecording() => recording.Refuses(report, "a preset");

    /// <summary>The patch a preset is, as the document it arrives as.</summary>
    /// <remarks>
    /// Named after the preset, the only way a patch arrives with no file to be named
    /// after; it has no folder and no conversation either. A saved one carries what it
    /// plays, as the bundle it is, and a built one what its assembly holds.
    /// </remarks>
    private ArrivingPatch Read(PatchPreset preset)
    {
        if (library.Holding(preset) is not { } kept)
            return new ArrivingPatch(preset.Build(plugins.Modules), preset.Name, Files: preset.Files?.Invoke());

        var bundle = kept.Open(plugins.Modules);

        if (bundle.Modules is { } packed) plugins.Take(packed);

        return new ArrivingPatch(bundle.Patch, preset.Name, Files: bundle.Files.Count > 0 ? bundle.Files : null);
    }

    /// <summary>
    /// Lists the presets again after one was saved or deleted, keeping the one on
    /// the canvas selected — or none, where the one on the canvas was deleted.
    /// </summary>
    public Task On(SavedPresetsChanged notice)
    {
        var current = Showing;

        offered = Ordered();

        // Set first, so the picker's handler sees the row it is being put on as
        // the one already showing and builds nothing.
        showing = current is null ? -1 : offered.IndexOf(current);

        picker.ItemsSource = offered;
        picker.SelectedIndex = showing;

        return Task.CompletedTask;
    }
}

using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Flyback.Core;
using Flyback.Core.Graph;
using Flyback.Editor.Composition;
using Flyback.Editor.Controls;
using Flyback.Editor.Hubs;
using Flyback.Engine.Graph;
using Shouldly;

namespace Flyback.Editor.Tests.Files;

/// <summary>
/// Opening a patch by dropping it on the window from the file explorer, rather
/// than through a picker the headless platform does not put up.
/// </summary>
/// <remarks>
/// Nothing here goes near the operating system's own drag-and-drop: a
/// <see cref="DataTransfer"/> is built by hand and raised as the routed event
/// <see cref="MainWindow"/> actually listens for, which is what lets a route
/// every other file-opening test has to leave to the picker be exercised here.
/// </remarks>
public sealed class FileDropTests : EditorTest
{
    private const string Program = GlobalConstants.ApplicationName;

    private readonly string folder = Path.Combine(
        Path.GetTempPath(), "flyback-drop-" + Guid.NewGuid().ToString("N"));

    public override void Dispose()
    {
        base.Dispose();

        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    /// <summary>A patch with one module beyond its Output, written to disk as a plain <c>.fbk</c>.</summary>
    private string WritePatch(string name)
    {
        Directory.CreateDirectory(folder);

        var patch = new Patch();
        patch.EnsureOutput();
        patch.Nodes.Add(NodeInstance.Create(NodeCatalog.BuiltIn.Require("value"), 100, 100));

        var path = Path.Combine(folder, $"{name}.fbk");
        File.WriteAllText(path, PatchIO.ToJson(patch));

        return path;
    }

    private static DataTransfer Carrying(IStorageItem file)
    {
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateFile(file));

        return transfer;
    }

    private static DataTransfer CarryingText(string text)
    {
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateText(text));

        return transfer;
    }

    private static void Drop(MainWindow window, IDataTransfer carrying) =>
        window.RaiseEvent(new DragEventArgs(DragDrop.DropEvent, carrying, window, default, KeyModifiers.None));

    private static DragDropEffects DragOver(MainWindow window, IDataTransfer carrying)
    {
        var e = new DragEventArgs(DragDrop.DragOverEvent, carrying, window, default, KeyModifiers.None);
        window.RaiseEvent(e);

        return e.DragEffects;
    }

    private static void WaitForTitleChange(MainWindow window, string? before)
    {
        Pump(() => window.Title != before);
        Settle(window);
    }

    /// <summary>
    /// Pumps until the report line says something starting with <paramref name="start"/>:
    /// a refused drop changes nothing else there is to wait on.
    /// </summary>
    private static void WaitForReport(MainWindow window, string start)
    {
        bool Said() => All<TextBlock>(window).Any(t => t.Text?.StartsWith(start, StringComparison.Ordinal) == true);

        Pump(Said);
        Settle(window);

        Said().ShouldBeTrue($"the drop should have been refused with “{start}…”");
    }

    /// <summary>Pumps until the question a replaced patch asks is up. See <c>UnsavedDialogTests.Asking</c>.</summary>
    private static ModalOverlay Asking(MainWindow window)
    {
        Pump(() => All<ModalOverlay>(window).Any());
        Settle(window);

        return All<ModalOverlay>(window).ShouldHaveSingleItem("a replaced patch should have asked about it");
    }

    [AvaloniaFact]
    public void Dropping_a_patch_file_opens_it_and_names_the_window()
    {
        var window = Open();
        var named = window.Title;
        var path = WritePatch("nebula");

        Drop(window, Carrying(StorageFiles.OnDisk(path)));
        WaitForTitleChange(window, named);

        window.Title.ShouldBe($"nebula — {Program}");

        var patch = Editor(window).History.Patch;
        patch.Nodes.Count.ShouldBe(2, "the Output and the one module written into the file");
        patch.Nodes.ShouldContain(n => n.TypeId == "value");
    }

    [AvaloniaFact]
    public void Dropping_plain_text_opens_nothing()
    {
        var window = Open();
        var named = window.Title;

        Drop(window, CarryingText("not a file"));
        Settle(window);
        Dispatcher.UIThread.RunJobs();

        window.Title.ShouldBe(named, "nothing was dropped for the window to open");
    }

    [AvaloniaFact]
    public void Dragging_a_file_over_the_window_offers_to_copy_it()
    {
        var window = Open();
        var path = WritePatch("nebula");

        DragOver(window, Carrying(StorageFiles.OnDisk(path))).ShouldBe(DragDropEffects.Copy);
    }

    [AvaloniaFact]
    public void Dragging_plain_text_over_the_window_refuses_it()
    {
        var window = Open();

        DragOver(window, CarryingText("not a file")).ShouldBe(DragDropEffects.None);
    }

    /// <summary>
    /// A drop is another route to replacing the patch, so it asks the same
    /// question closing an edited window does — see ADR-0068 and
    /// <c>UnsavedDialogTests</c>.
    /// </summary>
    [AvaloniaFact]
    public void Dropping_a_file_over_unsaved_work_asks_first()
    {
        var window = Open();
        var editor = Editor(window);

        editor.Edits.AddNode("value").ShouldNotBeNull();
        editor.History.IsModified.ShouldBeTrue("the window should have something to lose");

        var named = window.Title;
        var path = WritePatch("nebula");

        Drop(window, Carrying(StorageFiles.OnDisk(path)));

        var dialog = Asking(window);

        Press(Named<Button>(dialog, "discard"));

        WaitForTitleChange(window, named);

        window.Title.ShouldBe($"nebula — {Program}", "discarding should have let the drop through");
    }

    [AvaloniaFact]
    public void Canceling_the_question_leaves_the_dropped_file_unopened()
    {
        var window = Open();
        var editor = Editor(window);

        editor.Edits.AddNode("value").ShouldNotBeNull();
        var nodes = editor.History.Patch.Nodes.Count;

        var path = WritePatch("nebula");

        Drop(window, Carrying(StorageFiles.OnDisk(path)));

        var dialog = Asking(window);

        Press(Named<Button>(dialog, "cancel"));

        Settle(window);
        Dispatcher.UIThread.RunJobs();

        editor.History.Patch.Nodes.Count.ShouldBe(nodes, "canceling should have left the edited patch alone");
    }

    /// <summary>
    /// A bundle written by a later version is refused, the way a patch file
    /// from one is.
    /// </summary>
    /// <remarks>
    /// A bundle reads without throwing whatever is in it, so its load says
    /// whether the patch is all there, and one that is not is refused before
    /// anything calls it the document. Opened empty it would take the bundle's
    /// name, and the next save would write that emptiness over the real file.
    /// </remarks>
    [AvaloniaFact]
    public void A_bundle_from_a_later_version_is_not_opened_as_an_empty_patch()
    {
        Directory.CreateDirectory(folder);

        var path = Path.Combine(folder, "future.fbkb");

        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(zip.CreateEntry(PatchBundle.PatchEntry).Open()))
        {
            writer.Write("{\"Version\":99,\"Nodes\":[]}");
        }

        var window = Open();
        var title = window.Title;
        var modules = Editor(window).History.Patch.Nodes.Count;

        modules.ShouldBeGreaterThan(1, "the window opens on a preset");

        Drop(window, Carrying(StorageFiles.OnDisk(path)));
        WaitForReport(window, "Not opened.");

        Service<PatchFiles>(window).IsBundle.ShouldBeFalse("a bundle this build cannot read has not become the document");
        Editor(window).History.Patch.Nodes.Count.ShouldBe(modules, "and what was open is still open");
        window.Title.ShouldBe(title);
    }

    /// <summary>A bundle whose pack is not installed opens with the pack it carries, which joins the module list.</summary>
    [AvaloniaFact]
    public void A_bundle_brings_the_pack_its_patch_uses()
    {
        const string echoes = "pack ada.echoes 1.2.0\nmodule wobble(rate = 3) = sine(freq: rate)\n";

        Directory.CreateDirectory(folder);

        var (modules, issues) = Flyback.Engine.Packs.PackModules.Into(NodeCatalog.BuiltIn, echoes);
        issues.ShouldBeEmpty();

        var load = Flyback.Engine.Language.PatchLanguage.Build("ada.echoes.wobble() |> out.left", modules);
        load.Issues.ShouldBeEmpty(load.Report);

        var path = Path.Combine(folder, "wobble.fbkb");

        using (var file = File.Create(path)) PatchBundle.Write(file, load.Patch, _ => null, modules);

        var window = Open();
        var changed = 0;
        Service<Flyback.Plugins.Hosting.PluginCatalog>(window).ModulesChanged += () => changed++;

        Drop(window, Carrying(StorageFiles.OnDisk(path)));
        WaitForReport(window, "Opened wobble.fbkb. Using ada.echoes 1.2.0 from the bundle");

        changed.ShouldBe(1);
        Service<Flyback.Plugins.Hosting.PluginCatalog>(window).Modules.Get("ada.echoes.wobble").ShouldNotBeNull();
        Editor(window).History.Patch.Nodes.ShouldContain(n => n.TypeId == "ada.echoes.wobble");
    }

    /// <summary>A patch whose pack is not installed offers it from the preset site, installs it on a yes and opens.</summary>
    [AvaloniaFact]
    public void A_patch_missing_its_pack_offers_it_from_the_preset_site_and_opens_once_it_is_in()
    {
        const string echoes = "pack ada.echoes 1.2.0\nmodule wobble(rate = 3) = sine(freq: rate)\n";

        Directory.CreateDirectory(folder);

        var (modules, issues) = Flyback.Engine.Packs.PackModules.Into(NodeCatalog.BuiltIn, echoes);
        issues.ShouldBeEmpty();

        var load = Flyback.Engine.Language.PatchLanguage.Build("ada.echoes.wobble() |> out.left", modules);
        load.Issues.ShouldBeEmpty(load.Report);

        var path = Path.Combine(folder, "wobble.fbk");
        File.WriteAllText(path, PatchIO.ToJson(load.Patch, modules));

        var packs = Path.Combine(folder, "packs");
        var site = new Tests.Packs.FakePackSite(echoes);
        var window = Open(
            setup: new Flyback.Editor.Shell.EditorSetup
            {
                Folders = new Flyback.Editor.Shell.EditorFolders { PackFolder = packs },
                Host = new() { PresetSite = Tests.Packs.FakePackSite.Root },
            },
            replace: Site(site));

        Drop(window, Carrying(StorageFiles.OnDisk(path)));
        Pump(() => All<DialogBody>(window).Any(b => b.Name == "missingPacks"), window);
        Settle(window);

        All<SelectableTextBlock>(window).ShouldContain(t => t.Text == "The preset site has a module pack this patch needs:");
        All<StackPanel>(window).Single(p => p.Name == "missingPacksList").Children.OfType<TextBlock>().Single()
            .Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text).ShouldBe(["ada.echoes 1.2.0", ": Wobble"]);
        Press(All<Button>(window).Single(b => b.Name == "installPacks"));
        Pump(() => Editor(window).History.Patch.Nodes.Any(n => n.TypeId == "ada.echoes.wobble"), window);
        Settle(window);

        File.Exists(Path.Combine(packs, "ada.echoes.fbks")).ShouldBeTrue();
        Editor(window).History.Patch.Nodes.ShouldContain(n => n.TypeId == "ada.echoes.wobble");
    }

    /// <summary>A pack file is installed rather than opened, so the patch open stays open.</summary>
    [AvaloniaFact]
    public void A_dropped_pack_is_installed_and_the_patch_stays()
    {
        Directory.CreateDirectory(folder);

        var packs = Path.Combine(folder, "packs");
        var path = Path.Combine(folder, "echoes.fbks");
        File.WriteAllText(path, "pack ada.echoes 1.0.0\nmodule wobble(rate = 3) = sine(freq: rate)\n");

        var window = Open(setup: new Flyback.Editor.Shell.EditorSetup { Folders = new Flyback.Editor.Shell.EditorFolders { PackFolder = packs } });
        var before = Editor(window).History.Patch;

        Drop(window, Carrying(StorageFiles.OnDisk(path)));
        WaitForReport(window, "Installed pack ada.echoes 1.0.0: Wobble.");

        File.Exists(Path.Combine(packs, "ada.echoes.fbks")).ShouldBeTrue();
        Service<Flyback.Plugins.Hosting.PluginCatalog>(window).Modules.Get("ada.echoes.wobble").ShouldNotBeNull();
        Editor(window).History.Patch.ShouldBeSameAs(before);
    }

    /// <summary>A text patch that does not read is refused with each complaint and where it is.</summary>
    [AvaloniaFact]
    public void A_text_patch_that_does_not_read_says_what_and_where()
    {
        Directory.CreateDirectory(folder);

        var path = Path.Combine(folder, "broken.fbks");
        File.WriteAllText(path, "sine(freq: 220) |> out.left\nkaleidoscop() |> out.color");

        var window = Open();

        Drop(window, Carrying(StorageFiles.OnDisk(path)));
        WaitForReport(window, "Not opened. broken.fbks does not read.");

        All<ReportLine>(window).Single().History
            .ShouldContain(said => said.StartsWith("broken.fbks:2:1: ", StringComparison.Ordinal) && said.Contains("kaleidoscop"));
    }

    /// <summary>
    /// A file dropped while Settings is up is refused — it does not replace the
    /// document behind the dialog.
    /// </summary>
    /// <remarks>
    /// A dialog stops the pointer and the keyboard, and a drop arrives by
    /// neither. With nothing unsaved there is no question to stand in its way,
    /// so the drop itself asks whether a dialog is up: a text file opening under
    /// one would take the keyboard with it, and Escape would not reach the
    /// dialog.
    /// </remarks>
    [AvaloniaFact]
    public void A_file_dropped_under_the_settings_dialog_does_not_open_behind_it()
    {
        Directory.CreateDirectory(folder);

        var path = Path.Combine(folder, "dropped.fbks");
        File.WriteAllText(path, "t |> sine(freq: 220) |> out.left");

        var window = Open();
        var title = window.Title;

        Press(All<Button>(window).Single(b => b.Name == "settings"));

        Pump(() => All<ModalOverlay>(window).Any());
        Settle(window);

        All<ModalOverlay>(window).ShouldNotBeEmpty("Settings is up");

        Drop(window, Carrying(StorageFiles.OnDisk(path)));
        WaitForReport(window, "dropped.fbks was not opened");

        window.Title.ShouldBe(title, "the document behind a dialog is not replaced while the dialog is up");
    }

    /// <summary>
    /// A knob opens where its own file left it. Two files share their knobs' ids
    /// whenever one began as a copy of the other, and where the last document's
    /// were turned to says nothing about this one's.
    /// </summary>
    [AvaloniaFact]
    public void A_knob_opens_where_its_file_left_it()
    {
        var window = Open();

        var patch = new Patch();
        patch.EnsureOutput();

        var knob = patch.AddControl("Glow");

        Directory.CreateDirectory(folder);

        knob.Value = 0.2f;
        var quiet = Path.Combine(folder, "quiet.fbk");
        File.WriteAllText(quiet, PatchIO.ToJson(patch));

        knob.Value = 0.8f;
        var loud = Path.Combine(folder, "loud.fbk");
        File.WriteAllText(loud, PatchIO.ToJson(patch));

        var named = window.Title;
        Drop(window, Carrying(StorageFiles.OnDisk(quiet)));
        WaitForTitleChange(window, named);

        Editor(window).History.Patch.Control(knob.Id).ShouldNotBeNull().Value.ShouldBe(0.2f);

        named = window.Title;
        Drop(window, Carrying(StorageFiles.OnDisk(loud)));
        WaitForTitleChange(window, named);

        Editor(window).History.Patch.Control(knob.Id).ShouldNotBeNull().Value.ShouldBe(0.8f);
    }
}

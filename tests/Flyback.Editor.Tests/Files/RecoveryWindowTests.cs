using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Flyback.Core;
using Flyback.Core.Graph;
using Flyback.Editor.Canvas;
using Flyback.Editor.Composition;
using Flyback.Editor.Files;
using Flyback.Editor.Hubs;
using Flyback.Editor.Shell;
using Flyback.Engine.Graph;
using Flyback.Engine.Language;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Flyback.Editor.Tests.Files;

/// <summary>
/// Work a crash left behind, put back on the canvas.
/// </summary>
/// <remarks>
/// The question at startup is behind a dialog; what is pinned here is what
/// answering Restore does, which is the part that could lose the work a second time.
/// </remarks>
public class RecoveryWindowTests : EditorTest
{
    private readonly string folder = Path.Combine(
        Path.GetTempPath(), "flyback-recovery-window-" + Guid.NewGuid().ToString("N"));

    public override void Dispose()
    {
        base.Dispose();

        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);

        GC.SuppressFinalize(this);
    }

    private (MainWindow Window, WorkRecovery Recovery) Open(string? recoveryFolder = null) => Open(recoveryFolder, out _);

    private (MainWindow Window, WorkRecovery Recovery) Open(string? recoveryFolder, out IServiceProvider services)
    {
        var provider = Container(new EditorSetup { Folders = new() { RecoveryFolder = recoveryFolder } });
        var window = Owned(provider.GetRequiredService<MainWindow>());
        Attach(provider, window);
        window.Start();

        window.Show();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        services = provider;

        return (window, provider.GetRequiredService<WorkRecovery>());
    }

    private static RecoveredWork Work(Patch patch, string? source = null) =>
        new("drift", Beside: null, PatchIO.ToJson(patch), source, Conversation: null, Files: null);

    private static Patch APatch() => Presets.All.Single(p => p.Name == "Plasma").Build(NodeCatalog.BuiltIn);

    [AvaloniaFact]
    public void Restored_work_is_the_document_and_is_unsaved()
    {
        var (window, recovery) = Open();
        var patch = APatch();

        recovery.Restore(Work(patch)).ShouldBeTrue();

        All<NodeEditor>(window).Single().History.Patch.Nodes.Count.ShouldBe(patch.Nodes.Count);
        window.Title.ShouldBe($"drift — {GlobalConstants.ApplicationName} •");
    }

    [AvaloniaFact]
    public void Restored_text_is_the_document_and_is_unsaved()
    {
        var (window, recovery) = Open();
        var text = PatchPrinter.Print(APatch());

        recovery.Restore(Work(APatch(), source: text)).ShouldBeTrue();

        All<SourceView>(window).Single().Source.ShouldBe(text);
        window.Title.ShouldEndWith("•");
    }

    [AvaloniaFact]
    public void A_start_after_a_crash_restores_without_asking_and_says_so()
    {
        var crashed = Recovery.Open(folder)!;

        crashed.Keep(Work(APatch()));
        crashed.Abandon();

        var (window, _) = Open(folder);

        Dispatcher.UIThread.RunJobs();

        window.Title.ShouldBe($"drift — {GlobalConstants.ApplicationName} •");
        All<ReportLine>(window).Single().History.ShouldContain(line => line.StartsWith("Restored drift"));
        Recovery.Orphans(folder).ShouldBeEmpty("the snapshot was restored, so nothing is left to offer");

        // Saved, so the close asks nothing and lets go of the lock.
        All<NodeEditor>(window).Single().History.MarkSaved();
        window.Close();
    }

    [AvaloniaFact]
    public void Restored_work_is_kept_at_once_and_let_go_on_closing()
    {
        var (window, recovery) = Open(folder);

        recovery.Restore(Work(APatch()));

        Directory.EnumerateFiles(folder, "*.json").ShouldHaveSingleItem();
        Recovery.Orphans(folder).ShouldBeEmpty("the window that restored it is still running");

        // Saved, so the close asks nothing and goes through.
        All<NodeEditor>(window).Single().History.MarkSaved();
        window.Close();

        Directory.EnumerateFiles(folder).ShouldBeEmpty("a window closed on purpose leaves nothing to offer");
    }

    /// <summary>Work on a patch whose pack came in a bundle comes back in a run that has not got the pack.</summary>
    [AvaloniaFact]
    public void Work_using_a_pack_from_a_bundle_comes_back_without_the_pack_installed()
    {
        var (modules, issues) = Flyback.Engine.Packs.PackModules.Into(NodeCatalog.BuiltIn, "pack ada.echoes 1.2.0\nmodule wobble(rate = 3) = sine(freq: rate)\n");
        issues.ShouldBeEmpty();

        var (crashed, _) = Open(null, out var before);
        before.GetRequiredService<Flyback.Plugins.Hosting.PluginCatalog>().Take(modules);
        All<NodeEditor>(crashed).Single().History.Open(PatchLanguage.Build("ada.echoes.wobble() |> out.left", modules).Patch);
        All<NodeEditor>(crashed).Single().History.MarkUnsaved();
        var work = before.GetRequiredService<UnsavedWork>().Work().ShouldNotBeNull();

        var (window, recovery) = Open(null, out var after);
        after.GetRequiredService<Flyback.Plugins.Hosting.PluginCatalog>().Modules.Get("ada.echoes.wobble").ShouldBeNull("this run has not got the pack");

        recovery.Restore(work with { Name = "drift" }).ShouldBeTrue();

        All<NodeEditor>(window).Single().History.Patch.Nodes.ShouldContain(n => n.TypeId == "ada.echoes.wobble");
        after.GetRequiredService<Flyback.Plugins.Hosting.PluginCatalog>().Modules.Get("ada.echoes.wobble").ShouldNotBeNull();
    }
}

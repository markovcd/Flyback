using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Flyback.Core;
using Flyback.Core.Graph;
using Flyback.Editor.Canvas;
using Flyback.Editor.Composition;
using Flyback.Editor.Shell;
using Flyback.Editor.Site;
using Flyback.Engine.Graph;
using Flyback.Engine.Packs;
using Flyback.Tests;
using Shouldly;

namespace Flyback.Editor.Tests.Site;

/// <summary>A shared preset may use a pack put into the packs folder while the editor runs, as a file may.</summary>
public sealed class SharedPresetPackTests : EditorTest
{
    private const string Echoes = "pack ada.echoes 1.0.0\nmodule wobble(rate = 3) = sine(freq: rate)\n";

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-shared-pack-");

    public override void Dispose()
    {
        base.Dispose();
        folder.Delete(recursive: true);
    }

    private static byte[] PatchFile()
    {
        var patch = new Patch();

        patch.EnsureOutput();
        patch.Nodes.Add(NodeInstance.Create(PackModules.Into(NodeCatalog.BuiltIn, Echoes).Catalog.Require("ada.echoes.wobble"), 100, 100));

        return System.Text.Encoding.UTF8.GetBytes(PatchIO.ToJson(patch));
    }

    [AvaloniaFact]
    public void A_shared_preset_opens_with_a_pack_added_while_the_editor_runs()
    {
        using var site = new FakePresetSite(new Posted("n1", "Nebula", "Ann", File: PatchFile()));

        var window = NewMainWindow(
            new EditorSetup { Host = new() { PresetSite = FakePresetSite.Root }, Folders = new() { PackFolder = folder.FullName } },
            Site(site));

        window.Show();
        Settle(window);

        File.WriteAllText(Path.Combine(folder.FullName, "echoes.fbks"), Echoes);

        Press(All<Button>(window).Single(b => b.Name == "presets-glyph"));
        Pump(() => All<Button>(window).Any(b => b.Name == "site-tile"));
        Press(All<Button>(window).Single(b => b.Name == "site-tile"));
        Pump(() => Reported(window).Any(said => said.StartsWith("Opened “Nebula”", StringComparison.Ordinal) || said.StartsWith("Not opened.", StringComparison.Ordinal)));
        Settle(window);

        Reported(window).ShouldContain("Opened “Nebula” from the preset site.");
        window.Title.ShouldBe($"Nebula — {GlobalConstants.ApplicationName}");
        Editor(window).History.Patch.Nodes.ShouldContain(n => n.TypeId == "ada.echoes.wobble");
    }

    private static IReadOnlyList<string> Reported(MainWindow window) => All<ReportLine>(window).Single().History;
}

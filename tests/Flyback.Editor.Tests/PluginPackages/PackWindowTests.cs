using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Flyback.Editor.Composition;
using Flyback.Editor.Packs;
using Flyback.Editor.Shell;
using Shouldly;
using Xunit;

namespace Flyback.Editor.Tests.PluginPackages;

/// <summary>The packs window where plugins are not installed: in a page and on a phone.</summary>
public sealed class PackWindowTests : EditorTest
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-pack-window-");

    public override void Dispose()
    {
        base.Dispose();
        folder.Delete(recursive: true);
    }

    private const string Echoes = "pack ada.echoes 1.0.0\nmodule wobble(rate = 3) = sine(freq: rate)\n";

    private MainWindow Open(EditorPlace place)
    {
        var window = NewMainWindow(new EditorSetup { Host = new() { Place = place }, Folders = new() { PackFolder = folder.FullName } });

        window.Show();
        Settle(window);

        return window;
    }

    private static bool HasPacksButton(MainWindow window) => All<Button>(window).Any(b => b.Name == "packs");

    [AvaloniaTheory]
    [InlineData(EditorPlace.Page)]
    [InlineData(EditorPlace.Device)]
    public void The_packs_button_shows_once_a_pack_is_installed_and_goes_with_the_last_one(EditorPlace place)
    {
        var window = Open(place);
        var shelf = Service<PackShelf>(window);

        HasPacksButton(window).ShouldBeFalse("there is nothing to show yet");

        shelf.Install(Echoes);
        Settle(window);
        HasPacksButton(window).ShouldBeTrue();

        shelf.Remove("ada.echoes", new Flyback.Core.Graph.Patch());
        Settle(window);
        HasPacksButton(window).ShouldBeFalse();
    }

    [AvaloniaFact]
    public void A_desktop_keeps_packs_on_the_plugins_window_and_has_no_packs_button()
    {
        var window = Open(EditorPlace.Desktop);

        Service<PackShelf>(window).Install(Echoes);
        Settle(window);

        HasPacksButton(window).ShouldBeFalse();
    }

    [AvaloniaFact]
    public void The_packs_window_lists_what_is_installed_and_removes_it()
    {
        var window = Open(EditorPlace.Page);
        Service<PackShelf>(window).Install(Echoes);
        Settle(window);

        Press(All<Button>(window).Single(b => b.Name == "packs"));
        Settle(window);

        var rows = All<StackPanel>(window).Single(p => p.Name == "installedPacks");
        All<TextBlock>(rows).ShouldContain(t => t.Text == "ada.echoes 1.0.0");

        Press(Named<Button>(rows, "removePack"));
        Settle(window);

        All<TextBlock>(rows).ShouldContain(t => t.Text == "No packs are installed.");
        folder.GetFiles().ShouldBeEmpty();
    }
}

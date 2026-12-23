using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Platform.Storage;
using Flyback.Editor.Composition;
using Flyback.Editor.Packs;
using Flyback.Editor.PluginPackages;
using Flyback.Editor.Shell;
using Microsoft.Extensions.DependencyInjection;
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

    private MainWindow Open(EditorPlace place, IStorageFile? picked = null)
    {
        var window = NewMainWindow(
            new EditorSetup { Host = new() { Place = place }, Folders = new() { PackFolder = folder.FullName } },
            services => services.AddSingleton<IFilePickers>(new OneFilePicker(picked)));

        window.Show();
        Settle(window);

        return window;
    }

    private static bool HasPacksButton(MainWindow window) => All<Button>(window).Any(b => b.Name == "packs");

    [AvaloniaTheory]
    [InlineData(EditorPlace.Page)]
    [InlineData(EditorPlace.Device)]
    public void The_packs_button_shows_with_no_pack_installed(EditorPlace place)
    {
        var window = Open(place);

        HasPacksButton(window).ShouldBeTrue();
    }

    [AvaloniaFact]
    public void An_editor_with_no_packs_folder_has_no_packs_button()
    {
        var window = NewMainWindow(new EditorSetup { Host = new() { Place = EditorPlace.Page } });

        window.Show();
        Settle(window);

        HasPacksButton(window).ShouldBeFalse();
    }

    [AvaloniaTheory]
    [InlineData(Echoes, "Installed pack ada.echoes 1.0.0: Wobble. Its modules are in the module list.")]
    [InlineData("out.left = sine(freq: 220)\n", null)]
    public void A_pack_picked_from_a_file_is_installed_or_refused_in_the_window(string text, string? said)
    {
        var path = Path.Combine(folder.CreateSubdirectory("picked").FullName, "mine.fbks");
        File.WriteAllText(path, text);

        var window = Open(EditorPlace.Device, StorageFiles.OnDisk(path));

        Press(All<Button>(window).Single(b => b.Name == "packs"));
        Settle(window);
        Press(All<Button>(window).Single(b => b.Name == "installPackFile"));
        Pump(() => All<TextBlock>(window).Any(t => t is { Name: "installedNotice", IsVisible: true }), window);

        var notice = All<TextBlock>(window).Single(t => t.Name == "installedNotice").Text.ShouldNotBeNull();
        var rows = All<StackPanel>(window).Single(p => p.Name == "installedPacks");

        if (said is not null) notice.ShouldBe(said);
        else notice.ShouldStartWith("Pack not installed: ");

        All<TextBlock>(rows).Any(t => t.Text == "ada.echoes 1.0.0").ShouldBe(said is not null);
        folder.GetFiles().Length.ShouldBe(said is null ? 0 : 1);
    }

    [AvaloniaFact]
    public void The_packs_window_fits_a_phone_held_upright()
    {
        var window = Open(EditorPlace.Device);
        window.Width = 412;
        window.Height = 860;
        Service<PackShelf>(window).Install(Echoes);
        Settle(window);

        _ = Service<PackWindow>(window).ShowAsync();
        Settle(window);

        var remove = All<Button>(window).Single(b => b.Name == "removePack");
        var right = remove.TranslatePoint(new Point(remove.Bounds.Width, 0), window).ShouldNotBeNull().X;

        right.ShouldBeLessThanOrEqualTo(412);
    }

    [AvaloniaFact]
    public void A_picker_shut_with_nothing_picked_says_nothing()
    {
        var window = Open(EditorPlace.Page);

        Press(All<Button>(window).Single(b => b.Name == "packs"));
        Settle(window);
        Press(All<Button>(window).Single(b => b.Name == "installPackFile"));
        Settle(window);

        All<TextBlock>(window).Single(t => t.Name == "installedNotice").IsVisible.ShouldBeFalse();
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

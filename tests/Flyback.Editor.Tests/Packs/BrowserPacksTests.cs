using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Flyback.Editor.Composition;
using Flyback.Editor.Packs;
using Flyback.Editor.Shell;
using Flyback.Plugins.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Flyback.Editor.Tests.Packs;

/// <summary>A page's packs kept in the browser between visits, since its packs folder lives in memory.</summary>
public sealed class BrowserPacksTests : EditorTest
{
    /// <summary>A browser's local storage, or one that keeps nothing when it is full.</summary>
    private sealed class Browser(bool keeps = true) : IBrowserStore
    {
        public Dictionary<string, string> Kept { get; } = [];

        public string? Read(string section) => Kept.GetValueOrDefault(section);

        public void Write(string section, string json)
        {
            if (keeps) Kept[section] = json;
        }
    }

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-page-packs-");

    public override void Dispose()
    {
        base.Dispose();
        folder.Delete(recursive: true);
    }

    private const string Echoes = "pack ada.echoes 1.0.0\nmodule wobble(rate = 3) = sine(freq: rate)\n";

    private MainWindow Page(IBrowserStore browser)
    {
        var window = NewMainWindow(
            new EditorSetup { Host = new() { Place = EditorPlace.Page }, Folders = new EditorFolders { PackFolder = folder.FullName } },
            services => services.AddSingleton(browser));

        window.Show();
        Settle(window);

        return window;
    }

    [AvaloniaFact]
    public void A_pack_installed_in_a_page_is_there_at_the_next_visit()
    {
        var browser = new Browser();
        Service<PackShelf>(Page(browser)).Install(Echoes).ShouldNotBeNull();

        var next = Directory.CreateTempSubdirectory("flyback-next-visit-");

        try
        {
            BrowserPacks.Restore(browser, next.FullName);

            File.ReadAllText(Path.Combine(next.FullName, "ada.echoes.fbks")).ShouldBe(Echoes);
            PluginCatalog.Empty.WithPacks(next.FullName).Modules.Get("ada.echoes.wobble").ShouldNotBeNull();
        }
        finally
        {
            next.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public void A_pack_removed_in_a_page_is_gone_at_the_next_visit()
    {
        var browser = new Browser();
        var shelf = Service<PackShelf>(Page(browser));
        shelf.Install(Echoes);

        shelf.Remove("ada.echoes", new Flyback.Core.Graph.Patch());

        browser.Kept[BrowserPacks.Section].ShouldBe("{}");
    }

    [AvaloniaFact]
    public void A_browser_that_keeps_nothing_is_said_to_lose_the_pack_when_the_page_closes()
    {
        var window = Page(new Browser(keeps: false));

        Service<PackShelf>(window).Install(Echoes).ShouldNotBeNull();

        Settle(window);
        All<TextBlock>(window).ShouldContain(t => t.Text != null && t.Text.EndsWith(
            "This browser would not keep the change, so it lasts only until the page closes.", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void Kept_names_that_are_not_plain_pack_files_are_not_written()
    {
        var browser = new Browser();
        browser.Kept[BrowserPacks.Section] = """{"../escape.fbks":"x","notes.txt":"x",".hidden.fbks":"x","ada.echoes.fbks":"pack"}""";

        BrowserPacks.Restore(browser, folder.FullName);

        folder.GetFiles().Select(file => file.Name).ShouldBe(["ada.echoes.fbks"]);
        File.Exists(Path.Combine(folder.Parent!.FullName, "escape.fbks")).ShouldBeFalse();
    }

    [AvaloniaFact]
    public void Kept_packs_that_are_not_json_restore_nothing()
    {
        var browser = new Browser();
        browser.Kept[BrowserPacks.Section] = "not json";

        BrowserPacks.Restore(browser, folder.FullName);

        folder.GetFiles().ShouldBeEmpty();
    }
}

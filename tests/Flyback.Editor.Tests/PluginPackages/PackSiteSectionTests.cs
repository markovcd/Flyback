using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Flyback.Editor.PluginPackages;
using Flyback.Editor.Tests.Packs;
using Flyback.Plugins.Hosting;
using Shouldly;

namespace Flyback.Editor.Tests.PluginPackages;

/// <summary>The plugins window's Packs tab: the preset site's packs listed, installed, and told apart from what is installed.</summary>
public sealed class PackSiteSectionTests : EditorTest
{
    private const string Echoes = "pack ada.echoes 1.2.0\nmodule wobble(rate = 3) = sine(freq: rate)\n";

    private (PackSiteSection Section, Window Window) Open(Dictionary<string, string> installed, Func<SitePack, Task<string?>> install)
    {
        var search = new TextBox();
        var section = new PackSiteSection(new FakePackSite(Echoes).Site(), () => installed, install, search);
        var window = Show(new StackPanel { Children = { search, section.View } }, width: 640);

        _ = section.AskAsync();
        Pump(() => All<Grid>(section.View).Any(row => row.Tag is SitePack), window);

        return (section, window);
    }

    [AvaloniaFact]
    public void A_shared_pack_is_listed_with_its_modules_and_installs_on_a_press()
    {
        var installed = new Dictionary<string, string>();
        SitePack? asked = null;

        var (section, window) = Open(installed, pack =>
        {
            asked = pack;
            installed[pack.Pack] = pack.Version;
            return Task.FromResult<string?>("ada.echoes 1.2.0 is installed.");
        });

        using (section)
        {
            section.Shares.ShouldBeTrue();
            All<TextBlock>(section.View).Select(t => t.Text).ShouldContain("ada.echoes 1.2.0");
            All<TextBlock>(section.View).Select(t => t.Text).ShouldContain("Wobble");

            Press(Named<Button>(section.View, "installPack"));
            Pump(() => All<TextBlock>(section.View).Any(t => t.Name == "packState"), window);

            asked.ShouldNotBeNull().Pack.ShouldBe("ada.echoes");
            Named<TextBlock>(section.View, "packState").Text.ShouldBe("Installed");
            Named<TextBlock>(section.View, "packNotice").Text.ShouldBe("ada.echoes 1.2.0 is installed.");
        }
    }

    [AvaloniaFact]
    public void An_older_installed_version_is_offered_an_update()
    {
        var (section, _) = Open(new() { ["ada.echoes"] = "1.0.0" }, _ => Task.FromResult<string?>(null));

        using (section) Named<Button>(section.View, "installPack").Content.ShouldBe("Update");
    }

    [AvaloniaFact]
    public void A_site_with_no_packs_shares_none()
    {
        var search = new TextBox();
        var empty = new FakePackSite(Echoes) { Empty = true };
        using var section = new PackSiteSection(empty.Site(), () => new Dictionary<string, string>(), _ => Task.FromResult<string?>(null), search);
        var window = Show(new StackPanel { Children = { search, section.View } }, width: 640);

        _ = section.AskAsync();
        Pump(() => Named<TextBlock>(section.View, "packStatus").Text is { Length: > 0 } said && said != "Looking…", window);

        section.Shares.ShouldBeFalse();
        Named<TextBlock>(section.View, "packStatus").Text.ShouldBe("No packs are shared on the preset site yet.");
    }

    private static Task<string?> NoFile() => Task.FromResult<string?>(null);

    [AvaloniaFact]
    public void The_packs_tab_shows_once_the_site_shares_a_pack()
    {
        var search = new TextBox();
        using var section = new PackSiteSection(new FakePackSite(Echoes).Site(), () => new Dictionary<string, string>(), _ => Task.FromResult<string?>(null), search);
        var tabs = PluginTabs.Of(new StackPanel(), new InstalledPackSection(() => [], _ => "", NoFile), section);
        var window = Show(new StackPanel { Children = { search, tabs } }, width: 700);

        Named<TabItem>(tabs, "packsTab").IsVisible.ShouldBeFalse();

        _ = section.AskAsync();
        Pump(() => section.Shares, window);

        Named<TabItem>(tabs, "packsTab").IsVisible.ShouldBeTrue();
    }

    [AvaloniaFact]
    public void The_packs_tab_shows_an_installed_pack_with_no_site()
    {
        var installed = new InstalledPackSection(() => [new PackFile("ada.echoes", "1.2.0", [("ada.echoes.wobble", "Wobble")], "ada.echoes.fbks")], _ => "", NoFile);
        var tabs = PluginTabs.Of(new StackPanel(), installed, site: null);

        Show(tabs, width: 700);

        Named<TabItem>(tabs, "packsTab").IsVisible.ShouldBeTrue();
    }

    [AvaloniaFact]
    public void Removing_an_installed_pack_says_so_and_the_site_offers_it_again()
    {
        var folder = new List<PackFile> { new("ada.echoes", "1.2.0", [("ada.echoes.wobble", "Wobble")], "ada.echoes.fbks") };
        var installed = new InstalledPackSection(() => folder, id =>
        {
            folder.Clear();
            return $"Removed pack {id} 1.2.0.";
        }, NoFile);

        var search = new TextBox();
        using var section = new PackSiteSection(
            new FakePackSite(Echoes).Site(), () => folder.ToDictionary(p => p.Id, p => p.Version), _ => Task.FromResult<string?>(null), search);
        var tabs = PluginTabs.Of(new StackPanel(), installed, section);
        var window = Show(new StackPanel { Children = { search, tabs } }, width: 700);

        Named<TabControl>(window, "pluginTabs").SelectedItem = Named<TabItem>(tabs, "packsTab");
        _ = section.AskAsync();
        Pump(() => All<TextBlock>(section.View).Any(t => t.Name == "packState"), window);

        Press(Named<Button>(installed.View, "removePack"));
        Settle(window);

        Named<TextBlock>(installed.View, "installedNotice").Text.ShouldBe("Removed pack ada.echoes 1.2.0.");
        All<Button>(installed.View).ShouldNotContain(b => b.Name == "removePack");
        Named<Button>(section.View, "installPack").Content.ShouldBe("Install");
    }
}

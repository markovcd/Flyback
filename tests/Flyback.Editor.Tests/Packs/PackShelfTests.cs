using Avalonia.Headless.XUnit;
using Flyback.Core.Graph;
using Flyback.Editor.Composition;
using Flyback.Editor.Packs;
using Flyback.Editor.Shell;
using Flyback.Engine.Packs;
using Flyback.Plugins.Hosting;
using Shouldly;

namespace Flyback.Editor.Tests.Packs;

/// <summary>A pack added to the packs folder while the editor runs joining its module list.</summary>
public sealed class PackShelfTests : EditorTest
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-shelf-");

    public override void Dispose()
    {
        base.Dispose();
        folder.Delete(recursive: true);
    }

    private const string Echoes = "pack ada.echoes 1.0.0\nmodule wobble(rate = 3) = sine(freq: rate)\n";

    private MainWindow Window() => Open(setup: new EditorSetup { Folders = new EditorFolders { PackFolder = folder.FullName } });

    private void Write(string name, string text) => File.WriteAllText(Path.Combine(folder.FullName, name), text);

    [AvaloniaFact]
    public void A_pack_added_while_the_editor_runs_joins_the_module_list()
    {
        var window = Window();
        var plugins = Service<PluginCatalog>(window);

        Service<PackShelf>(window).Refresh().ShouldBeFalse("nothing has changed yet");

        Write("echoes.fbks", Echoes);

        Service<PackShelf>(window).Refresh().ShouldBeTrue();
        plugins.Modules.Get("ada.echoes.wobble").ShouldNotBeNull();
        Service<PackShelf>(window).Refresh().ShouldBeFalse("and it is read once");
    }

    [AvaloniaFact]
    public void A_pack_written_again_replaces_the_one_read()
    {
        Write("echoes.fbks", Echoes);

        var window = Window();
        var plugins = Service<PluginCatalog>(window);
        Service<PackShelf>(window).Refresh();

        Write("echoes.fbks", Echoes.Replace("1.0.0", "1.1.0") + "module hum(level = 0.1) = sine(freq: 50, amp: level)\n");
        File.SetLastWriteTimeUtc(Path.Combine(folder.FullName, "echoes.fbks"), DateTime.UtcNow.AddMinutes(1));

        Service<PackShelf>(window).Refresh().ShouldBeTrue();
        plugins.Modules.Get("ada.echoes.hum").ShouldNotBeNull();
        plugins.Modules.ProviderOf("ada.echoes.hum").ShouldBe(new("ada.echoes", "ada.echoes 1.1.0"));
    }

    [AvaloniaFact]
    public void A_pack_a_bundle_brought_stays_when_the_folder_is_read_again()
    {
        var window = Window();
        var plugins = Service<PluginCatalog>(window);

        var (brought, issues) = PackModules.Into(plugins.Modules, "pack ada.tones 1.0.0\nmodule hum(level = 0.1) = sine(freq: 50, amp: level)\n");
        issues.ShouldBeEmpty();
        plugins.Take(brought);

        Write("echoes.fbks", Echoes);
        Service<PackShelf>(window).Refresh().ShouldBeTrue();

        plugins.Modules.Get("ada.tones.hum").ShouldNotBeNull();
        plugins.Modules.Get("ada.echoes.wobble").ShouldNotBeNull();
    }

    [AvaloniaFact]
    public void A_broken_pack_says_so_on_the_report_line()
    {
        var window = Window();

        Write("broken.fbks", "pack ada.broken 1.0.0\nmodule bad(in = 0) = sine(fre: in)\n");
        Service<PackShelf>(window).Refresh();

        Settle(window);
        All<Avalonia.Controls.TextBlock>(window)
            .ShouldContain(t => t.Text != null && t.Text.StartsWith("A pack in the packs folder has a problem: broken.fbks: line 2", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void Installing_a_pack_writes_it_into_the_folder_and_its_modules_join_the_list()
    {
        var window = Window();

        var installed = Service<PackShelf>(window).Install(Echoes).ShouldNotBeNull();

        installed.File.ShouldBe(Path.Combine(folder.FullName, "ada.echoes.fbks"));
        File.ReadAllText(installed.File).ShouldBe(Echoes);
        Service<PluginCatalog>(window).Modules.Get("ada.echoes.wobble").ShouldNotBeNull();

        Settle(window);
        All<Avalonia.Controls.TextBlock>(window)
            .ShouldContain(t => t.Text == "Installed pack ada.echoes 1.0.0: Wobble. Its modules are in the module list.");
    }

    [AvaloniaFact]
    public void A_pack_that_does_not_read_is_not_installed()
    {
        var window = Window();

        Service<PackShelf>(window).Install("pack ada.broken 1.0.0\nmodule bad(in = 0) = sine(fre: in)\n").ShouldBeNull();

        folder.GetFiles().ShouldBeEmpty();
        Settle(window);
        All<Avalonia.Controls.TextBlock>(window)
            .ShouldContain(t => t.Text != null && t.Text.StartsWith("Pack not installed: line 2", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public async Task A_pack_from_the_preset_site_is_installed_and_its_version_known()
    {
        var window = Window();
        var shelf = Service<PackShelf>(window);
        var site = new FakePackSite(Echoes);

        var said = await shelf.InstallAsync(site.Site(), site.Listed, Xunit.TestContext.Current.CancellationToken);

        said.ShouldBe("ada.echoes 1.0.0 is installed, and its modules are in the module list.");
        shelf.Versions().ShouldBe(new Dictionary<string, string> { ["ada.echoes"] = "1.0.0" });
        File.Exists(Path.Combine(folder.FullName, "ada.echoes.fbks")).ShouldBeTrue();
    }

    [AvaloniaFact]
    public async Task A_pack_from_the_site_that_is_not_the_one_listed_is_not_installed()
    {
        var window = Window();
        var shelf = Service<PackShelf>(window);
        var site = new FakePackSite(Echoes, served: Echoes.Replace("3", "4"));

        var said = await shelf.InstallAsync(site.Site(), site.Listed, Xunit.TestContext.Current.CancellationToken);

        said.ShouldStartWith("Pack not installed: ada.echoes 1.0.0.");
        shelf.Versions().ShouldBeEmpty();
        Directory.EnumerateFiles(folder.FullName).ShouldBeEmpty();
    }

    [AvaloniaTheory]
    [Xunit.InlineData(InstalledPacks.MostBytes + 1, (byte)'/', "Pack not installed: mine.fbks. The pack is over 1024 KB.")]
    [Xunit.InlineData(64, 0xFF, "Pack not installed: mine.fbks is not text.")]
    public async Task A_file_too_long_or_not_text_is_refused(long length, byte filling, string said)
    {
        var path = Path.Combine(folder.CreateSubdirectory("picked").FullName, "mine.fbks");
        var bytes = new byte[length];
        Array.Fill(bytes, filling);
        await File.WriteAllBytesAsync(path, bytes, Xunit.TestContext.Current.CancellationToken);

        var shelf = Service<PackShelf>(Window());

        (await shelf.InstallAsync(StorageFiles.OnDisk(path), Xunit.TestContext.Current.CancellationToken)).ShouldBe(said);
        shelf.Versions().ShouldBeEmpty();
    }

    [AvaloniaFact]
    public void Removing_a_pack_deletes_its_file_and_takes_its_modules_out_of_the_module_list()
    {
        var window = Window();
        var shelf = Service<PackShelf>(window);

        shelf.Install(Echoes).ShouldNotBeNull();

        shelf.Remove("ada.echoes", Editor(window).History.Patch).ShouldBe("Removed pack ada.echoes 1.0.0. Its modules are out of the module list.");

        folder.GetFiles().ShouldBeEmpty();
        shelf.Versions().ShouldBeEmpty();
        Service<PluginCatalog>(window).Modules.Get("ada.echoes.wobble").ShouldBeNull();
    }

    [AvaloniaFact]
    public void Removing_a_pack_the_open_patch_uses_keeps_its_modules_for_it()
    {
        var window = Window();
        var shelf = Service<PackShelf>(window);

        shelf.Install(Echoes).ShouldNotBeNull();
        var modules = Service<PluginCatalog>(window).Modules;
        Editor(window).History.Open(Flyback.Engine.Language.PatchLanguage.Build("ada.echoes.wobble() |> out.left", modules).Patch);

        shelf.Remove("ada.echoes", Editor(window).History.Patch).ShouldBe("Removed pack ada.echoes 1.0.0. The open patch uses it, so its modules stay until Flyback starts again.");

        folder.GetFiles().ShouldBeEmpty();
        Service<PluginCatalog>(window).Modules.Get("ada.echoes.wobble").ShouldNotBeNull();
    }

    [AvaloniaFact]
    public void Removing_a_pack_that_is_not_installed_says_so()
    {
        Service<PackShelf>(Window()).Remove("ada.echoes", new Patch()).ShouldStartWith("Pack not removed: no pack ada.echoes is installed");
    }
}

using Flyback.Core.Graph;
using Flyback.Editor.PluginPackages;
using Flyback.Editor.Tests.Packs;
using Flyback.Engine.Graph;
using Shouldly;
using Xunit;

namespace Flyback.Editor.Tests.PluginPackages;

/// <summary>Looking on the preset site for the packs a patch's unknown modules come from.</summary>
public sealed class MissingPacksTests
{
    private const string Echoes = "pack ada.echoes 1.2.0\nmodule wobble(rate = 3) = sine(freq: rate)\n";

    private static PatchLoad Short(IReadOnlyList<ModuleProvider> missing, params string[] modules) => new(new Patch(), missing, modules);

    [Fact]
    public async Task A_patch_finds_its_pack_by_the_module_it_names()
    {
        var site = new FakePackSite(Echoes);

        var found = await MissingPacks.FoundAsync(site.Site(), Short([new("ada.echoes", "ada.echoes")], "ada.echoes.wobble"), TestContext.Current.CancellationToken);

        found.ShouldHaveSingleItem().Pack.ShouldBe("ada.echoes");
        site.Asked.ShouldHaveSingleItem().Query.ShouldContain("module=ada.echoes.wobble");
    }

    [Fact]
    public async Task A_module_two_unknowns_share_a_pack_for_is_asked_about_once()
    {
        var site = new FakePackSite(Echoes);

        var found = await MissingPacks.FoundAsync(site.Site(), Short([], "ada.echoes.wobble", "ada.echoes.wobble"), TestContext.Current.CancellationToken);

        found.ShouldHaveSingleItem();
        site.Asked.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_pack_that_offers_none_of_the_modules_is_not_offered()
    {
        var found = await MissingPacks.FoundAsync(new FakePackSite(Echoes).Site(), Short([], "bob.tones.hum"), TestContext.Current.CancellationToken);

        found.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_site_that_does_not_answer_offers_nothing()
    {
        var site = new Flyback.Plugins.Hosting.PackSite(new HttpClient(new Unreachable()), FakePackSite.Root);

        var found = await MissingPacks.FoundAsync(site, Short([], "ada.echoes.wobble"), TestContext.Current.CancellationToken);

        found.ShouldBeEmpty();
    }
}

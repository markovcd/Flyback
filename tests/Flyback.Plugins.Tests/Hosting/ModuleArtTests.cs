using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Flyback.Core.Graph;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests.Hosting;

/// <summary>The pictures behind the shipped plugins' modules, which every plugin that has any reads the same way.</summary>
public class ModuleArtTests
{
    private static IEnumerable<(NodeDef Def, ModuleSkin.Artwork Art)> Pictured() =>
        from def in ShippedPlugins.Loaded.Modules.All
        where def.Skin is ModuleSkin.Artwork
        select (def, (ModuleSkin.Artwork)def.Skin!);

    [Theory]
    [InlineData("flyback.speech")]
    [InlineData("flyback.easy")]
    [InlineData("flyback.fractals")]
    [InlineData("flyback.drawings")]
    [InlineData("flyback.figures")]
    public void Each_plugin_with_pictures_shows_them(string provider) =>
        Pictured().ShouldContain(p => ShippedPlugins.Loaded.Modules.ProviderOf(p.Def.TypeId)!.Id == provider);

    [Fact]
    public void Every_picture_is_one_the_editor_can_draw_and_the_panel_has_its_own()
    {
        foreach (var (def, art) in Pictured())
        {
            var panel = art.Panel.ShouldNotBeNull(def.TypeId);

            Drawable(art.Bytes).ShouldBeTrue(def.TypeId);
            Drawable(panel).ShouldBeTrue($"{def.TypeId}'s panel");
            panel.Span.SequenceEqual(art.Bytes.Span).ShouldBeFalse($"{def.TypeId}'s panel is its block's picture");
        }

        static bool Drawable(ReadOnlyMemory<byte> picture) =>
            picture.Span.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47])
            || Encoding.UTF8.GetString(picture.Span).Contains("<svg", StringComparison.Ordinal);
    }

    /// <summary>A picture left behind by a module that is gone, or named for none, is bytes every download carries.</summary>
    [Fact]
    public void Every_picture_in_a_plugin_is_behind_one_of_its_modules()
    {
        var shown = Pictured().SelectMany(p => new[] { p.Art.Bytes.ToArray(), p.Art.Panel!.Value.ToArray() }).Select(Convert.ToHexString).ToHashSet();
        var checkedPictures = 0;

        foreach (var assembly in Illustrated())
        {
            foreach (var resource in assembly.GetManifestResourceNames().Where(name => name.StartsWith("art.", StringComparison.Ordinal)))
            {
                using var stream = assembly.GetManifestResourceStream(resource)!;
                using var memory = new MemoryStream();
                stream.CopyTo(memory);

                shown.ShouldContain(Convert.ToHexString(memory.ToArray()), $"{resource} in {assembly.GetName().Name}");
                checkedPictures++;
            }
        }

        checkedPictures.ShouldBe(shown.Count);
    }

    /// <summary>The plugins with a picture, by their providers: a module written in the text emits with nothing of its plugin's.</summary>
    /// <remarks>Another test may have loaded the same file apart, and either copy holds the same pictures.</remarks>
    private static IEnumerable<Assembly> Illustrated() =>
        from id in Pictured().Select(p => ShippedPlugins.Loaded.Modules.ProviderOf(p.Def.TypeId)!.Id).Distinct()
        let path = ShippedPlugins.Loaded.Plugins.Single(p => p.Info.Id == id).AssemblyPath
        select AssemblyLoadContext.All.SelectMany(c => c.Assemblies).First(a => !a.IsDynamic && a.Location == path);
}

using Flyback.Core.Graph;
using Flyback.Engine.Packs;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests;

/// <summary>The modules shipped plugins write in the text, held to the same text read as an installed pack.</summary>
public class ShippedTextTests
{
    private static readonly ModuleCatalog Plugins = ShippedPlugins.Loaded.Modules;

    private static NodeDef[] Written(string plugin, string id) =>
        [.. ShippedText.Pack(plugin, id + ".fbks").All.Where(d => d.TypeId.StartsWith(id + ".", StringComparison.Ordinal))];

    [Theory]
    [InlineData("Effects", "flyback.effects", 4)]
    [InlineData("Voice", "flyback.voice", 12)]
    public void Read_as_a_pack_it_offers_the_plugins_modules_by_the_same_ids_with_the_same_sockets(string plugin, string id, int count)
    {
        var written = Written(plugin, id);

        written.Length.ShouldBe(count);

        foreach (var pack in written)
        {
            var shipped = Plugins.Get(pack.TypeId).ShouldNotBeNull();

            (pack.Name, pack.Category, pack.Sinks).ShouldBe((shipped.Name, shipped.Category, shipped.Sinks));
            pack.Inputs.ShouldBe(shipped.Inputs);
            pack.Outputs.ShouldBe(shipped.Outputs);
        }
    }

    [Theory]
    [InlineData("Effects", "flyback.effects")]
    [InlineData("Voice", "flyback.voice")]
    public void Each_says_what_its_inputs_are_for_and_belongs_to_no_pack(string plugin, string id)
    {
        foreach (var shipped in Written(plugin, id).Select(d => Plugins.Get(d.TypeId).ShouldNotBeNull()))
        {
            shipped.Inputs.ShouldAllBe(p => p.Help.Length > 0, shipped.TypeId);
            PackModules.SourceOf(shipped).ShouldBeNull();
        }
    }
}

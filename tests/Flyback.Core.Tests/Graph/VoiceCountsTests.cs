using System.Text.Json.Nodes;
using Flyback.Core.Graph;
using Shouldly;

namespace Flyback.Core.Tests.Graph;

/// <summary>
/// <see cref="VoiceCounts"/>: how many voices each module runs, which the
/// compiler lowers by and the canvas draws by.
/// </summary>
public class VoiceCountsTests
{
    private static NodeInstance Voice(PatchBuilder b, int count)
    {
        var node = b.Add(PolyphonyModules.VoiceTypeId, 0, 0);

        node.SetState("voices", new JsonObject { ["voices"] = (float)count });
        return node;
    }

    [Fact]
    public void A_count_follows_the_wires_and_stops_at_a_merge()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var voice = Voice(b, 4);
        var add = b.Add("math.add", 0, 0);
        var merge = b.Add(PolyphonyModules.MergeTypeId, 0, 0);
        var after = b.Add("math.mul", 0, 0);
        var aside = b.Add("math.sub", 0, 0);

        b.Wire(voice, 0, add, 0).Wire(add, 0, merge, 0).Wire(merge, 0, after, 0).Wire(aside, 0, add, 1);

        var counts = VoiceCounts.Of(b.Patch, NodeCatalog.BuiltIn);

        counts[voice.Id].ShouldBe(4);
        counts[add.Id].ShouldBe(4);
        counts.ShouldNotContainKey(merge.Id);
        counts.ShouldNotContainKey(after.Id);
        counts.ShouldNotContainKey(aside.Id);
    }

    [Fact]
    public void Where_two_counts_meet_the_larger_runs()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var two = Voice(b, 2);
        var six = Voice(b, 6);
        var add = b.Add("math.add", 0, 0);

        b.Wire(two, 0, add, 0).Wire(six, 0, add, 1);

        VoiceCounts.Of(b.Patch, NodeCatalog.BuiltIn)[add.Id].ShouldBe(6);
    }

    [Fact]
    public void A_merge_switched_off_passes_its_voices_on()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var voice = Voice(b, 3);
        var merge = b.Add(PolyphonyModules.MergeTypeId, 0, 0);
        var after = b.Add("math.mul", 0, 0);

        merge.Off = true;
        b.Wire(voice, 0, merge, 0).Wire(merge, 0, after, 0);

        VoiceCounts.Of(b.Patch, NodeCatalog.BuiltIn)[after.Id].ShouldBe(3);
    }

    /// <summary>A module switched off hands on one input's wire, and what is patched into its others goes nowhere.</summary>
    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 1)]
    public void A_module_switched_off_passes_on_the_voices_of_the_input_it_hands_on(int into, int expected)
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var off = b.Add("math.mul", 0, 0);
        var after = b.Add("math.add", 0, 0);

        off.Off = true;
        b.Wire(Voice(b, 4), 0, off, into).Wire(off, 0, after, 0);

        var counts = VoiceCounts.Of(b.Patch, NodeCatalog.BuiltIn);
        var arriving = VoiceCounts.Arriving(b.Patch, NodeCatalog.BuiltIn);

        counts.GetValueOrDefault(after.Id, 1).ShouldBe(expected);
        counts.ShouldNotContainKey(off.Id, "it runs nothing at all");
        arriving.GetValueOrDefault((after.Id, 0), 1).ShouldBe(expected);
        arriving[(off.Id, into)].ShouldBe(4, "the wire into it still carries them");
    }

    /// <summary>One whose outputs are named after its inputs hands each its own.</summary>
    [Fact]
    public void Each_output_of_a_module_switched_off_carries_its_own_inputs_voices()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var rotate = b.Add("space.rotate", 0, 0);
        var across = b.Add("math.add", 0, 0);
        var down = b.Add("math.add", 0, 0);

        rotate.Off = true;
        b.Wire(Voice(b, 4), 0, rotate, 1).Wire(rotate, 0, across, 0).Wire(rotate, 1, down, 0);

        var arriving = VoiceCounts.Arriving(b.Patch, NodeCatalog.BuiltIn);

        arriving.ShouldNotContainKey((across.Id, 0));
        arriving[(down.Id, 0)].ShouldBe(4);
    }

    [Fact]
    public void A_loop_of_modules_switched_off_carries_nothing_and_ends()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var one = b.Add("math.mul", 0, 0);
        var other = b.Add("math.mul", 0, 0);
        var after = b.Add("math.add", 0, 0);

        one.Off = other.Off = true;
        b.Wire(one, 0, other, 0).Wire(other, 0, one, 0).Wire(other, 0, after, 0).Wire(Voice(b, 2), 0, after, 1);

        VoiceCounts.Arriving(b.Patch, NodeCatalog.BuiltIn).Keys.ShouldBe([(after.Id, 1)]);
    }

    [Fact]
    public void A_loop_carries_its_count_round_and_ends()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var voice = Voice(b, 5);
        var add = b.Add("math.add", 0, 0);
        var mul = b.Add("math.mul", 0, 0);

        b.Wire(voice, 0, add, 0).Wire(add, 0, mul, 0).Wire(mul, 0, add, 1);

        var counts = VoiceCounts.Of(b.Patch, NodeCatalog.BuiltIn);

        counts[add.Id].ShouldBe(5);
        counts[mul.Id].ShouldBe(5);
    }

    [Fact]
    public void A_chart_hears_one_signal()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var voice = Voice(b, 4);
        var scope = b.Add(ChartModules.ScopeTypeId, 0, 0);

        b.Wire(voice, 0, scope, 0);

        VoiceCounts.Of(b.Patch, NodeCatalog.BuiltIn).ShouldNotContainKey(scope.Id);
    }
}

using System.Text.Json;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Flyback.Engine.Language;
using Shouldly;

namespace Flyback.Core.Tests.Graph;

/// <summary>
/// A patch file is the only thing here that outlives the process, so a
/// serialisation regression is the one class of bug that costs somebody work they
/// cannot redo. These render a patch to JSON and read it back.
/// </summary>
/// <remarks>
/// <see cref="PatchProvenanceTests"/> covers the header that names the plugins a
/// file needs; this covers the body.
/// </remarks>
public class PatchIoTests
{
    /// <summary>
    /// A patch with something of everything in it: several modules, knobs moved
    /// off their defaults, positions, a fan-out from one output to two inputs,
    /// and a wire from a port that is not port 0.
    /// </summary>
    private static Patch Assorted()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);

        var coords = builder.Add("coord", 40, 12);
        var tint = builder.Add("color.hsv", -180.5, 260, (1, 0.25f), (2, 0.75f));
        var gain = builder.Add("color.gain", 90, 300, (1, 1.5f), (2, -0.125f));
        var screen = builder.Add(OutputModule.TypeId, 520, 140);

        builder
            .Wire(coords, 0, tint, 0)
            .Wire(coords, 3, gain, 1)
            .Wire(tint, 0, gain, 0)
            .Wire(gain, 0, screen, 0);

        return builder.Patch;
    }

    private static Patch RoundTrip(Patch patch)
    {
        var loaded = PatchIO.Read(PatchIO.ToJson(patch, NodeCatalog.BuiltIn), NodeCatalog.BuiltIn);

        loaded.IsComplete.ShouldBeTrue(loaded.Summary);
        return loaded.Patch;
    }

    [Fact]
    public void Every_module_comes_back_with_its_identity_and_its_place()
    {
        var before = Assorted();

        var after = RoundTrip(before);

        after.Nodes.Count.ShouldBe(before.Nodes.Count);

        for (var i = 0; i < before.Nodes.Count; i++)
        {
            after.Nodes[i].Id.ShouldBe(before.Nodes[i].Id);
            after.Nodes[i].TypeId.ShouldBe(before.Nodes[i].TypeId);
            after.Nodes[i].X.ShouldBe(before.Nodes[i].X);
            after.Nodes[i].Y.ShouldBe(before.Nodes[i].Y);
        }
    }

    /// <summary>
    /// The knobs are most of what a patch is (ADR-0009), so losing them would
    /// lose the patch while leaving a file that still opens.
    /// </summary>
    [Fact]
    public void Every_knob_comes_back_at_the_value_it_was_left_at()
    {
        var before = Assorted();

        var after = RoundTrip(before);

        for (var i = 0; i < before.Nodes.Count; i++)
            after.Nodes[i].InputValues.ShouldBe(before.Nodes[i].InputValues, $"node {i} ({before.Nodes[i].TypeId})");
    }

    /// <summary>
    /// Both port indices have to survive, not just the pair of nodes: a wire
    /// that came back attached to port 0 of the right module would be a patch
    /// that opens looking correct and sounds wrong.
    /// </summary>
    [Fact]
    public void Every_wire_comes_back_between_the_same_two_sockets()
    {
        var before = Assorted();

        var after = RoundTrip(before);

        after.Connections.ShouldBe(before.Connections);
    }

    [Fact]
    public void A_patch_that_survived_the_trip_still_compiles_to_the_same_program()
    {
        var before = Assorted();

        var after = RoundTrip(before);

        var expected = before.CompileForVideo(NodeCatalog.BuiltIn);
        var actual = after.CompileForVideo(NodeCatalog.BuiltIn);

        actual.Issues.ShouldBe(expected.Issues);
        actual.Program.Ops.ShouldBe(expected.Program.Ops);
        actual.Program.RegisterCount.ShouldBe(expected.Program.RegisterCount);
        actual.Program.OutputBase.ShouldBe(expected.Program.OutputBase);
    }

    /// <summary>
    /// A sequencer's tune is the one thing a node carries that is not a knob
    /// (ADR-0038), so it is the one thing a round trip could quietly drop.
    /// </summary>
    [Fact]
    public void A_sequencers_notes_survive_the_trip()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        var sequencer = builder.Add("seq.notes", 0, 0);

        StepsExtra.Set(sequencer, [new Step(60f), new Step(62f, 2.5f), new Step(64f, 1f, 0.25f)]);

        var after = RoundTrip(builder.Patch).Nodes.Single(n => n.TypeId == "seq.notes");

        StepsExtra.Of(after).ShouldBe(StepsExtra.Of(sequencer));
    }

    [Fact]
    public void A_full_length_tune_survives_the_trip()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        var sequencer = builder.Add("seq.values", 0, 0);

        StepsExtra.Set(
            sequencer, [.. Enumerable.Range(0, SequencerModules.MaxSteps).Select(s => new Step(s / 32f))]);

        StepsExtra.Of(RoundTrip(builder.Patch).Nodes.Single(n => n.TypeId == "seq.values"))
            .Count.ShouldBe(SequencerModules.MaxSteps);
    }

    /// <summary>
    /// A module carrying nothing writes no store at all, rather than an empty
    /// object per node.
    /// </summary>
    /// <remarks>
    /// It is nearly every module, so the difference is the whole file: forty
    /// nodes each with <c>"State": {}</c> on them is a patch nobody can read down
    /// the middle of.
    /// </remarks>
    [Fact]
    public void A_module_with_nothing_to_carry_writes_no_store()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        builder.Add("osc.sine", 0, 0);

        PatchIO.ToJson(builder.Patch, NodeCatalog.BuiltIn).ShouldNotContain("State");
    }

    /// <summary>
    /// And one that carries something writes it under the extra's own key, which
    /// is the whole of the file format for carried state — a name a person can
    /// read and an extra can be found by.
    /// </summary>
    [Fact]
    public void What_a_module_carries_is_written_under_its_key()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        builder.Add(PitchModules.QuantiserTypeId, 0, 0);

        var json = PatchIO.ToJson(builder.Patch, NodeCatalog.BuiltIn);

        json.ShouldContain("\"State\"");
        json.ShouldContain($"\"{ScaleExtra.Name}\"");
    }

    /// <summary>
    /// The other thing a node carries that is not a knob, and the same risk: a
    /// scale is neither a socket nor a wire, so nothing else in the file would
    /// say what it was.
    /// </summary>
    [Fact]
    public void A_quantisers_scale_survives_the_trip()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        var quantiser = builder.Add(PitchModules.QuantiserTypeId, 0, 0);

        ScaleExtra.Set(quantiser, [0, 3, 5, 7, 10]);

        var after = RoundTrip(builder.Patch).Nodes.Single(n => n.TypeId == PitchModules.QuantiserTypeId);

        ScaleExtra.Of(after).ShouldBe(ScaleExtra.Of(quantiser));
    }

    /// <summary>
    /// An empty scale is a state somebody chose — the module passes its signal
    /// through — so it has to come back as itself rather than as the major scale
    /// a fresh one carries.
    /// </summary>
    [Fact]
    public void An_empty_scale_comes_back_empty_rather_than_as_the_default()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        var quantiser = builder.Add(PitchModules.QuantiserTypeId, 0, 0);

        ScaleExtra.Of(quantiser).Count.ShouldBeGreaterThan(0);
        ScaleExtra.Set(quantiser, []);

        ScaleExtra.Of(RoundTrip(builder.Patch).Nodes
            .Single(n => n.TypeId == PitchModules.QuantiserTypeId)).ShouldBeEmpty();
    }

    /// <summary>
    /// Empty means nothing patched, not nothing at all: reading gives a patch
    /// its Output if the file did not carry one, so the emptiest thing that can
    /// come back is still an instrument with somewhere to go.
    /// </summary>
    [Fact]
    public void An_empty_patch_round_trips_as_the_output_alone()
    {
        var after = RoundTrip(new Patch());

        after.Nodes.ShouldHaveSingleItem().TypeId.ShouldBe(OutputModule.TypeId);
        after.Connections.ShouldBeEmpty();
    }

    /// <summary>
    /// ADR-0020's forwards compatibility, through the file rather than around
    /// it: a patch saved before a module gained an input has fewer stored values
    /// than the module now has sockets, and that shortfall has to survive the
    /// trip for the compiler's fallback to be the thing that fills it in.
    /// </summary>
    [Fact]
    public void A_node_with_fewer_stored_values_than_sockets_keeps_the_shortfall()
    {
        var patch = new PatchBuilder(NodeCatalog.BuiltIn).Patch;
        var osc = NodeInstance.Create(NodeCatalog.BuiltIn.Require("osc.sine"), 0, 0);

        osc.InputValues = [0.25f, 1f];
        patch.Nodes.Add(osc);

        RoundTrip(patch).Nodes
            .Single(n => n.TypeId == "osc.sine")
            .InputValues.ShouldBe([0.25f, 1f]);
    }

    /// <summary>A file with a null where a list or one of its items belongs is refused, saying so.</summary>
    [Theory]
    [InlineData("""{"Nodes":[null]}""")]
    [InlineData("""{"Nodes":null}""")]
    [InlineData("""{"Nodes":[{"TypeId":null,"Id":"00000000-0000-0000-0000-000000000001"}]}""")]
    [InlineData("""{"Connections":[null]}""")]
    [InlineData("""{"Connections":null}""")]
    [InlineData("""{"Groups":[null]}""")]
    [InlineData("""{"Controls":[null]}""")]
    [InlineData("""{"Requires":[null]}""")]
    [InlineData("""{"Nodes":[{"TypeId":"output","Id":"00000000-0000-0000-0000-000000000001"}],"Groups":[{"Id":"00000000-0000-0000-0000-000000000002","Name":"g","Members":null}]}""")]
    public void A_file_with_a_null_hole_in_a_list_is_refused_saying_so(string json) =>
        Should.Throw<JsonException>(() => PatchIO.Read(json, NodeCatalog.BuiltIn))
            .Message.ShouldContain("a null where");

    /// <summary>A file with a null where a name or a value belongs opens as a patch that works.</summary>
    [Theory]
    [InlineData("""{"Tags":[null]}""")]
    [InlineData("""{"Nodes":[{"TypeId":"output","Id":"00000000-0000-0000-0000-000000000001","InputValues":null}]}""")]
    [InlineData("""{"Nodes":[{"TypeId":"output","Id":"00000000-0000-0000-0000-000000000001"}],"Groups":[{"Id":"00000000-0000-0000-0000-000000000002","Name":null,"Members":[]}]}""")]
    [InlineData("""{"Nodes":[{"TypeId":"output","Id":"00000000-0000-0000-0000-000000000001","Name":null,"State":{"a":null}}]}""")]
    public void A_file_with_a_null_hole_in_a_value_opens_as_a_working_patch(string json)
    {
        var patch = PatchIO.Read(json, NodeCatalog.BuiltIn).Patch;

        Should.NotThrow(() => patch.CompileForVideo(NodeCatalog.BuiltIn));
        Should.NotThrow(() => patch.CompileForAudio(NodeCatalog.BuiltIn));
        Should.NotThrow(() => PatchIO.ToJson(patch));
    }

    /// <summary>What a damaged file says that cannot be: one id for two modules, a knob past a float, settings that are a word or a list.</summary>
    [Theory]
    [InlineData("""{"TypeId":"osc.sine","Id":"00000000-0000-0000-0000-000000000001","InputValues":[]}""")]
    [InlineData("""{"TypeId":"osc.sine","Id":"00000000-0000-0000-0000-000000000002","InputValues":[0,1e39,0,-1e39,0]}""")]
    [InlineData("""{"TypeId":"poly.voice","Id":"00000000-0000-0000-0000-000000000002","InputValues":[],"State":{"voices":[1]}}""")]
    [InlineData("""{"TypeId":"math.expression","Id":"00000000-0000-0000-0000-000000000002","InputValues":[],"State":{"expression":"a"}}""")]
    [InlineData("""{"TypeId":"osc.sine","Id":"00000000-0000-0000-0000-000000000002","InputValues":[],"State":{"controls":5}}""")]
    public void A_file_with_a_damaged_module_in_it_opens_as_a_working_patch(string damaged)
    {
        var json = $$"""
            {"Nodes":[{"TypeId":"output","Id":"00000000-0000-0000-0000-000000000001"},{{damaged}}],
             "Connections":[{"SourceNode":"00000000-0000-0000-0000-000000000002","SourcePort":0,"TargetNode":"00000000-0000-0000-0000-000000000001","TargetPort":1}]}
            """;

        var patch = PatchIO.Read(json, NodeCatalog.BuiltIn).Patch;

        patch.Nodes.Select(node => node.Id).ShouldBeUnique();
        patch.Nodes.SelectMany(node => node.InputValues).ShouldAllBe(value => float.IsFinite(value));
        Should.NotThrow(() => patch.CompileForVideo(NodeCatalog.BuiltIn));
        Should.NotThrow(() => patch.CompileForAudio(NodeCatalog.BuiltIn));
        Should.NotThrow(() => PatchPrinter.Print(patch, NodeCatalog.BuiltIn));
        Should.NotThrow(() => PatchIO.ToJson(patch));
    }

    [Fact]
    public void A_file_that_starts_with_a_byte_order_mark_reads()
    {
        var json = (char)0xFEFF + PatchIO.ToJson(Assorted(), NodeCatalog.BuiltIn);

        var loaded = PatchIO.Read(json, NodeCatalog.BuiltIn);

        loaded.IsComplete.ShouldBeTrue(loaded.Summary);
        loaded.Patch.Nodes.Count.ShouldBe(Assorted().Nodes.Count);
    }

    /// <summary>
    /// Guids are the one part of a node that has to be stable in text: they are
    /// what the wires refer to, so a format that wrote them differently on the
    /// way out than it read them on the way in would drop every connection.
    /// </summary>
    [Fact]
    public void Wires_still_find_their_nodes_after_the_trip()
    {
        var after = RoundTrip(Assorted());

        after.Connections.ShouldNotBeEmpty();

        foreach (var wire in after.Connections)
        {
            after.Find(wire.SourceNode).ShouldNotBeNull($"source of {wire}");
            after.Find(wire.TargetNode).ShouldNotBeNull($"target of {wire}");
        }
    }
}

using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Shouldly;

namespace Flyback.Core.Tests.Properties;

/// <summary>
/// Properties that must hold for every patch the compiler can be handed, rather
/// than for one worked example. The behavior of individual compiler features
/// (dead code, cycles, port coercion) is specified in the Gherkin suite.
/// </summary>
public class CompilerInvariants
{
    public static TheoryData<string> PresetNames =>
        [.. Presets.All.Select(p => p.Name)];

    public static TheoryData<string> ModuleTypeIds =>
        [.. NodeCatalog.Current.All.Select(d => d.TypeId)];

    /// <summary>
    /// ADR-0021 recompiles the whole patch on every edit — including on every
    /// sample of a slider drag. That is only safe if compilation is a pure
    /// function of the graph, with no accumulated or ambient state.
    /// </summary>
    [Theory]
    [MemberData(nameof(PresetNames))]
    public void Compiling_the_same_patch_twice_yields_an_identical_program(string presetName)
    {
        var patch = BuildPreset(presetName);

        var first = patch.CompileForVideo();
        var second = patch.CompileForVideo();

        Fingerprint(second.Program).ShouldBe(Fingerprint(first.Program));
        second.Program.RegisterCount.ShouldBe(first.Program.RegisterCount);
        second.Program.OutputBase.ShouldBe(first.Program.OutputBase);
    }

    [Theory]
    [MemberData(nameof(PresetNames))]
    public void Every_preset_compiles_without_issues(string presetName)
    {
        var result = BuildPreset(presetName).CompileForVideo();

        // 'Empty' is the blank canvas — the Output with nothing in it yet — so
        // the one thing the compiler remarks on is the thing the preset is
        // for. It still has to be a patch nothing is wrong with.
        if (presetName == "Empty")
        {
            result.HasErrors.ShouldBeFalse(
                string.Join(" | ", result.Issues.Select(i => i.Message)));
            return;
        }

        result.Issues.ShouldBeEmpty();
    }

    /// <summary>
    /// Catches the failure mode ADR-0008 warns about: a module's emit function
    /// indexing past the ports it declared. Nothing links the two at compile
    /// time, so every module is exercised at least once here.
    /// </summary>
    [Theory]
    [MemberData(nameof(ModuleTypeIds))]
    public void Every_module_compiles_when_wired_to_the_output(string typeId)
    {
        if (typeId == OutputModule.TypeId) return;

        var def = NodeCatalog.Require(typeId);
        var builder = new PatchBuilder();
        var module = builder.Add(typeId, 0, 0);
        var output = builder.Add(OutputModule.TypeId, 400, 0);

        if (def.Outputs.Count > 0)
            builder.Wire(module, 0, output, 0);

        var result = builder.Patch.CompileForVideo();

        // Nothing wrong rather than nothing said. A module standing on its own
        // has nothing driving its domain, and being told so is correct — what
        // this is checking is that every module lowers without falling over.
        result.HasErrors.ShouldBeFalse(
            string.Join(" | ", result.Issues.Select(i => i.Message)));

        result.Program.Ops.Length.ShouldBeGreaterThan(0);
        result.Program.RegisterCount.ShouldBeGreaterThanOrEqualTo(result.Program.OutputBase + result.Program.OutputWidth);
    }

    /// <summary>
    /// The same modules, actually run — for the eye and for the ear, with memory
    /// behind them. Lowering without falling over is not the same as evaluating
    /// without falling over, and a module reached only by its own preset is
    /// reached by neither.
    /// </summary>
    [Theory]
    [MemberData(nameof(ModuleTypeIds))]
    public void Every_module_evaluates(string typeId)
    {
        if (typeId == OutputModule.TypeId) return;

        var def = NodeCatalog.Require(typeId);
        var builder = new PatchBuilder();
        var module = builder.Add(typeId, 0, 0);
        var output = builder.Add(OutputModule.TypeId, 400, 0);

        if (def.Outputs.Count > 0) builder.Wire(module, 0, output, 0);

        foreach (var program in (CompiledPatch[])
                 [builder.Patch.CompileForVideo().Program, builder.Patch.CompileForAudio().Program])
        {
            var registers = program.AllocateRegisters();
            var delays = new DelayState(program, GlobalConstants.SampleRate);

            foreach (var t in (double[])[0d, 0.5d, 61.125d])
                foreach (var y in (double[])[-1d, 0d, 0.75d])
                    foreach (var x in (double[])[-1.5d, 0d, 1.5d])
                    {
                        Should.NotThrow(
                            () => program.Evaluate(x, y, t, registers, default, delays, aspect: 16d / 9d),
                            $"{typeId} at ({x}, {y}, {t})");

                        for (var i = 0; i < program.OutputWidth; i++)
                            double.IsNaN(registers[program.OutputBase + i])
                                .ShouldBeFalse($"{typeId} put NaN on output {i} at ({x}, {y}, {t})");
                    }
        }
    }

    /// <summary>
    /// The output color must be three registers that actually exist, or the
    /// renderer reads past the end of its scratch buffer.
    /// </summary>
    [Theory]
    [MemberData(nameof(PresetNames))]
    public void The_output_slot_always_fits_inside_the_register_file(string presetName)
    {
        var program = BuildPreset(presetName).CompileForVideo().Program;

        program.OutputBase.ShouldBeGreaterThanOrEqualTo(0);
        program.RegisterCount.ShouldBeGreaterThanOrEqualTo(program.OutputBase + program.OutputWidth);
        program.AllocateRegisters().Length.ShouldBeGreaterThanOrEqualTo(program.OutputBase + program.OutputWidth);
    }

    /// <summary>
    /// SSA: no op may read a register that no earlier op has written. A
    /// violation would make results depend on leftover scratch from the
    /// previous pixel.
    /// </summary>
    [Theory]
    [MemberData(nameof(PresetNames))]
    public void No_op_reads_a_register_before_it_is_written(string presetName)
    {
        var program = BuildPreset(presetName).CompileForVideo().Program;
        var written = new HashSet<int>();

        foreach (var op in program.Ops)
        {
            foreach (var input in new[] { op.A, op.B, op.C }.Where(r => r >= 0))
                written.ShouldContain(input, $"{op} reads r{input} before anything writes it");

            // Multi-register ops fill Out, Out+1 and Out+2.
            var width = op.Code is OpCode.HsvToRgb or OpCode.SampleFeedback ? 3 : 1;
            for (var i = 0; i < width; i++) written.Add(op.Out + i);
        }
    }

    /// <summary>
    /// The walk back from the Output recurses a module at a time, and a stack
    /// overflow ends the editor with no chance to save. Run on the stack the
    /// editor's own thread has on Windows.
    /// </summary>
    [Theory]
    [InlineData(PatchWalk.MostDeep)]
    [InlineData(5_000)]
    public void A_chain_of_any_length_is_heard_on_a_small_stack(int length)
    {
        var patch = Chain(length);

        var result = OnASmallStack(() => patch.CompileForAudio(NodeCatalog.BuiltIn));

        result.Issues.ShouldBeEmpty();

        var registers = result.Program.AllocateRegisters();
        result.Program.Evaluate(0d, 0d, 0d, registers, default);
        registers[result.Program.OutputBase].ShouldBe(0.25d);
    }

    /// <summary>What feeds a module that reads its input at moments of its own cannot be lowered ahead of it, so that many in a row are said instead.</summary>
    [Fact]
    public void A_longer_run_of_modules_that_sweep_their_input_than_is_followed_is_said_rather_than_ending_the_program()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var previous = b.Add(ScanModule.TypeId);

        for (var i = 0; i < PatchWalk.MostDeep + (2 * PatchWalk.MostSwept); i++)
        {
            var next = b.Add(ScanModule.TypeId);
            b.Wire(previous, 0, next, SweptOf(next));
            previous = next;
        }

        b.Wire(previous, 0, b.Add(OutputModule.TypeId), OutputModule.ColorPort);

        var result = OnASmallStack(() => b.Patch.CompileForVideo(NodeCatalog.BuiltIn));

        result.Issues.ShouldHaveSingleItem().Message.ShouldContain($"more than {PatchWalk.MostSwept} modules in a row");
    }

    private static int SweptOf(NodeInstance node) =>
        NodeCatalog.BuiltIn.Require(node.TypeId).Inputs.Select((spec, port) => (spec, port)).First(input => input.spec.Swept).port;

    /// <summary>Adds in a row, each feeding the next, the first adding a quarter and the last heard.</summary>
    private static Patch Chain(int length)
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var previous = b.Add("math.add", (1, 0.25f));

        for (var i = 1; i < length; i++)
        {
            var next = b.Add("math.add");
            b.Wire(previous, 0, next, 0);
            previous = next;
        }

        var sink = b.Add(OutputModule.TypeId, (OutputModule.VolumePort, 1f));
        b.Wire(previous, 0, sink, OutputModule.LeftPort);

        return b.Patch;
    }

    /// <summary>Runs <paramref name="run"/> on a thread with the smallest stack a Windows program starts with.</summary>
    private static T OnASmallStack<T>(Func<T> run)
    {
        T result = default!;
        var thread = new Thread(() => result = run(), maxStackSize: 1 << 20);

        thread.Start();
        thread.Join();

        return result;
    }

    private static Patch BuildPreset(string name) =>
        Presets.All.Single(p => p.Name == name).Build(NodeCatalog.BuiltIn);

    private static IEnumerable<(OpCode, int, int, int, int, float)> Fingerprint(CompiledPatch program) =>
        program.Ops.Select(o => (o.Code, o.Out, o.A, o.B, o.C, o.K));
}

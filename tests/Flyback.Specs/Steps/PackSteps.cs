using Flyback.Core;
using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Reqnroll;
using Shouldly;

namespace Flyback.Specs.Steps;

/// <summary>A module pack added to the catalog, and a patch placing its modules.</summary>
[Binding]
public sealed class PackSteps
{
    private ModuleCatalog modules = NodeCatalog.BuiltIn;
    private Patch? patch;

    [Given("the pack:")]
    public void GivenThePack(string source)
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, source);

        issues.ShouldBeEmpty();
        modules = catalog;
    }

    [When("the text is read with the pack:")]
    public void WhenRead(string source)
    {
        var load = PatchLanguage.Build(source, modules);

        load.Issues.ShouldBeEmpty(load.Report);
        patch = load.Patch;
    }

    [When("a panel knob is linked to the {string} of its {string}, over {float} to {float}")]
    public void WhenAKnobIsLinked(string socket, string typeId, float low, float high)
    {
        var port = modules.Require(typeId).Inputs.Select(input => input.Name).ToList().IndexOf(socket);

        ControlMap.Link(Patch.Nodes.Single(n => n.TypeId == typeId), port, new ControlLink(Patch.AddControl("Glow").Id, low, high));
    }

    [When("that panel knob is turned to {float}")]
    public void WhenTheKnobIsTurned(float value) => Patch.Controls.ShouldNotBeNull().Single().Value = value;

    [Then("the patch holds the one module {string} besides the Output")]
    public void ThenOneModule(string typeId) =>
        Patch.Nodes.Select(n => n.TypeId).Where(id => id != "output").ShouldBe([typeId]);

    [Then("{string} is listed as {string}, only for the sound")]
    public void ThenItIsOnlyForTheSound(string typeId, string name)
    {
        var def = modules.Require(typeId);

        (def.Name, def.Sinks).ShouldBe((name, ModuleSinks.Audio));
    }

    [Then("the inputs of {string} rest at:")]
    public void ThenTheInputsRest(string typeId, DataTable expected)
    {
        var def = modules.Require(typeId);

        def.Inputs.Select((input, i) => (input.Name, modules.Unwired(def, i)))
            .ShouldBe(expected.Rows.Select(row => (row["input"], row["rests at"])));
    }

    [Then("with the pack the speakers play {float}")]
    public void ThenThePackPlays(float expected)
    {
        var program = Patch.CompileForAudio(modules).Program;
        var state = new DelayState(program, 48_000);
        var registers = program.AllocateRegisters();

        program.Evaluate(0d, 0d, 0d, registers, default, state);

        registers[program.OutputBase].ShouldBe(expected, 1e-6);
    }

    [Then("with the pack the sound is about {float} at {float} seconds")]
    public void ThenThePackSoundsAt(float expected, float seconds)
    {
        var program = Patch.CompileForAudio(modules).Program;
        var state = new DelayState(program, GlobalConstants.SampleRate);
        var registers = program.AllocateRegisters();
        var last = (int)(seconds * GlobalConstants.SampleRate);

        for (var i = 0; i <= last; i++) program.Evaluate(0d, 0d, i / (double)GlobalConstants.SampleRate, registers, default, state);

        registers[program.OutputBase].ShouldBe(expected, 0.02, $"at {seconds} s");
    }

    private Patch Patch => patch.ShouldNotBeNull("no text has been read");
}

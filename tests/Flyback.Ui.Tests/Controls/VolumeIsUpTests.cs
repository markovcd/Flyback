using Flyback.Core.Graph;
using Flyback.Ui.Audio;
using Shouldly;
using Xunit;

namespace Flyback.Ui.Tests.Controls;

/// <summary>
/// Whether the Output's Volume knob says the speakers should be running — the
/// question the window asks after every recompile, in place of a click on the
/// toggle it replaced (ADR-0079).
/// </summary>
public class VolumeIsUpTests
{
    private static Patch AtVolume(float value)
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        builder.Add(OutputModule.TypeId, (OutputModule.VolumePort, value));

        return builder.Patch;
    }

    [Fact]
    public void The_default_volume_is_up()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        builder.Add(OutputModule.TypeId);

        Sound.VolumeIsUp(builder.Patch).ShouldBeTrue();
    }

    [Fact]
    public void Nought_is_not_up() =>
        Sound.VolumeIsUp(AtVolume(0f)).ShouldBeFalse();

    /// <summary>Nothing below nought either — the range does not go there, but a saved file might.</summary>
    [Fact]
    public void Below_nought_is_not_up() =>
        Sound.VolumeIsUp(AtVolume(-1f)).ShouldBeFalse();

    [Fact]
    public void Anything_above_nought_is_up() =>
        Sound.VolumeIsUp(AtVolume(0.01f)).ShouldBeTrue();

    /// <summary>
    /// Wired, there is no default left to read — the row shows "patched" rather
    /// than a slider — so a signal driving it is taken as meant to be heard.
    /// </summary>
    [Fact]
    public void Wired_at_nought_is_still_up()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        var source = builder.Add("value");
        var output = builder.Add(OutputModule.TypeId, (OutputModule.VolumePort, 0f));

        builder.Wire(source, 0, output, OutputModule.VolumePort);

        Sound.VolumeIsUp(builder.Patch).ShouldBeTrue();
    }

    /// <summary>
    /// Whether the speakers are wanted asks the knob, where Volume is linked
    /// to one.
    /// </summary>
    /// <remarks>
    /// A linked socket keeps its resting number and plays the knob's, and a knob
    /// turning recompiles nothing (ADR-0086), so the question is not asked again
    /// as it crosses nought. Following a knob counts as wired: Volume resting at
    /// nought under a knob turned all the way up has to find the device open.
    /// </remarks>
    [Fact]
    public void Volume_linked_to_a_knob_that_is_up_is_up()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        var source = builder.Add("osc.sine");
        var output = builder.Add(OutputModule.TypeId, (OutputModule.VolumePort, 0f));

        builder.Wire(source, 0, output, OutputModule.LeftPort);

        var knob = builder.Patch.AddControl(value: 1f);
        ControlMap.Link(output, OutputModule.VolumePort, new ControlLink(knob.Id, 0f, 1f));

        Sound.VolumeIsUp(builder.Patch).ShouldBeTrue("the knob Volume follows is all the way up");
    }

    /// <summary>With its knob gone from the panel, Volume plays at its own number again.</summary>
    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.5f, true)]
    public void Volume_left_on_a_knob_that_is_gone_goes_by_its_number(float volume, bool up)
    {
        var patch = AtVolume(volume);
        ControlMap.Link(patch.Output, OutputModule.VolumePort, new ControlLink(Guid.NewGuid(), 0f, 1f));

        Sound.VolumeIsUp(patch).ShouldBe(up);
    }
}

using Flyback.Core.Graph;
using Flyback.Engine.Language;
using Flyback.Engine.Tutorials;
using Shouldly;

namespace Flyback.Core.Tests.Tutorials;

public class StepCheckTests
{
    private static Patch Patch(string source)
    {
        var load = PatchLanguage.Build(source, NodeCatalog.BuiltIn);
        load.Issues.ShouldBeEmpty(load.Report);
        return load.Patch;
    }

    private static StepVerdict Check(string patch, string goal) =>
        StepCheck.Against(Patch(patch), goal, NodeCatalog.BuiltIn);

    [Fact]
    public void A_missing_module_is_asked_for_first() =>
        Check("out.volume = 0.5", "sine() |> out.color").Hint.ShouldBe("Add a Sine.");

    [Fact]
    public void A_missing_wire_names_both_sockets() =>
        Check("let s = sine()", "sine() |> out.color").Hint.ShouldBe("Wire the Sine's out into the Output's color.");

    [Fact]
    public void A_name_ending_in_s_takes_a_bare_apostrophe() =>
        Check("let r = rings()\nlet c = time()", "rings(offset: t) |> out.color").Hint.ShouldBe("Wire the Time's t into the Rings' offset.");

    [Fact]
    public void A_knob_off_its_goal_says_where_it_is() =>
        Check("x |> sine() |> out.color", "x |> sine(freq: 4) |> out.color").Hint.ShouldBe("Turn the Sine's freq to 4; it is at 1.");

    [Fact]
    public void A_knob_within_two_percent_counts() =>
        Check("x |> sine(freq: 4.05) |> out.color", "x |> sine(freq: 4) |> out.color").Done.ShouldBeTrue();

    [Fact]
    public void A_knob_with_a_wire_in_it_asks_for_the_wire_out() =>
        Check("t |> sine(freq: _) |> out.color", "sine(freq: 4) |> out.color")
            .Hint.ShouldBe("Take the wire out of the Sine's freq, then turn it to 4.");

    [Fact]
    public void Anything_else_in_the_patch_is_left_alone() =>
        Check("let a = saw()\nx |> sine() |> out.color\nsaw(freq: 3) |> out.left", "sine() |> out.color")
            .ShouldBe(StepVerdict.Met);

    [Fact]
    public void A_knob_the_goal_leaves_at_its_default_is_not_checked() =>
        Check("sine(freq: 9) |> out.color", "sine() |> out.color").Done.ShouldBeTrue();

    [Fact]
    public void Two_modules_of_a_kind_need_two() =>
        Check("sine() |> out.color", "let a = sine()\nlet b = sine(freq: 2)\na |> out.color").Hint.ShouldBe("Add another Sine.");

    [Fact]
    public void The_pairing_that_meets_the_goal_is_found_among_several()
    {
        var verdict = Check(
            "let a = sine(freq: 2)\nlet b = sine(freq: 4)\nlet c = sine(freq: 8)\nb |> out.color",
            "sine(freq: 4) |> out.color");

        verdict.ShouldBe(StepVerdict.Met);
    }

    [Fact]
    public void A_module_switched_off_is_not_there()
    {
        var patch = Patch("sine() |> out.color");
        patch.Nodes.Single(n => n.TypeId == "osc.sine").Off = true;

        StepCheck.Against(patch, "sine() |> out.color", NodeCatalog.BuiltIn).Hint.ShouldBe("Add a Sine.");
    }

    /// <summary>A plugin can be switched off, and the tutorials that use it still open.</summary>
    [Fact]
    public void A_goal_with_a_module_that_is_not_installed_says_which() =>
        Check("sine() |> out.color", "circle() |> out.color")
            .ShouldBe(StepVerdict.Unmet("This step needs a module this Flyback does not have: there is no module called 'circle'. Its plugin is switched off or not installed."));

    [Fact]
    public void A_goal_that_does_not_build_is_refused() =>
        Should.Throw<FormatException>(() => Check("sine() |> out.color", "sine( |> out.color"));

    [Fact]
    public void A_goal_knob_on_the_panel_is_asked_for() =>
        Check("sine() |> out.left", "panel level = 0.5\nsine(amp: level) |> out.left").Hint.ShouldBe("Add a knob to the knob panel.");

    [Fact]
    public void A_socket_the_goal_puts_on_a_knob_has_to_follow_one() =>
        Check("panel level = 0.5\nsine(amp: 0.5) |> out.left", "panel level = 0.5\nsine(amp: level) |> out.left")
            .Hint.ShouldBe("Put the Sine's amp on a knob on the knob panel.");

    [Fact]
    public void A_socket_on_any_knob_counts_whatever_it_is_called() =>
        Check("panel loud = 0.9\nsine(amp: loud) |> out.left", "panel level = 0.5\nsine(amp: level) |> out.left")
            .ShouldBe(StepVerdict.Met);

    /// <summary>A link to a knob that is gone turns nothing, so the socket is judged by the number it plays.</summary>
    [Theory]
    [InlineData(0.5f, null)]
    [InlineData(0.1f, "Turn the Sine's amp to 0.5; it is at 0.1.")]
    public void A_socket_left_on_a_knob_that_is_gone_is_judged_by_its_number(float amp, string? hint)
    {
        var patch = Patch("panel level = 0.9\nsine(amp: level) |> out.left");
        var sine = patch.Nodes.Single(n => n.TypeId == "osc.sine");

        sine.InputValues[3] = amp;
        patch.Controls!.Clear();

        var verdict = StepCheck.Against(patch, "sine(amp: 0.5) |> out.left", NodeCatalog.BuiltIn);

        verdict.Done.ShouldBe(hint is null);
        verdict.Hint.ShouldBe(hint);
    }

    [Theory]
    [InlineData("panel on = 0\n", "Play the knob the Sine's amp follows as a switch.")]
    [InlineData("panel on = 0, button\n", "Play the knob the Sine's amp follows as a switch.")]
    [InlineData("panel on = 0, switch\n", null)]
    public void A_switch_in_the_goal_is_asked_for_as_one(string panel, string? hint) =>
        Check(panel + "sine(amp: on) |> out.left", "panel on = 0, switch\nsine(amp: on) |> out.left").Hint.ShouldBe(hint);

    [Fact]
    public void A_range_the_goal_gives_is_checked() =>
        Check("panel level = 0.5\nsine(freq: level) |> out.left", "panel level = 0.5\nsine(freq: level(100..800)) |> out.left")
            .Hint.ShouldBe("Have the Sine's freq follow its knob from 100 to 800.");

    [Fact]
    public void Sockets_the_goal_puts_on_one_knob_share_one() =>
        Check(
                "panel a = 0.5\npanel b = 0.5\nsine(amp: a) |> out.left\nsaw(amp: b) |> out.right",
                "panel a = 0.5\npanel b = 0.5\nsine(amp: a) |> out.left\nsaw(amp: a) |> out.right")
            .Hint.ShouldBe("Put the Saw's amp on the same knob as the Sine's amp.");

    [Fact]
    public void A_socket_on_a_knob_is_not_also_checked_as_a_turned_knob() =>
        Check("panel level = 0.1\nsine(amp: level) |> out.left", "panel level = 0.9\nsine(amp: level) |> out.left")
            .ShouldBe(StepVerdict.Met);
}

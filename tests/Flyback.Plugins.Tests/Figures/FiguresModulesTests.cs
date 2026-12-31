using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests.Figures;

/// <summary>
/// The Figures plugin's modules written in the text: their settings and their sound stay as saved
/// patches hold them.
/// </summary>
public class FiguresModulesTests
{
    [Fact]
    public void The_plates_modes_are_kept_where_saved_patches_have_them()
    {
        var settings = ShippedPlugins.Loaded.Modules.Get("flyback.figures.plate").ShouldNotBeNull().Extra<SettingsExtra>().ShouldNotBeNull();
        var field = settings.Fields.ShouldHaveSingleItem().ShouldBeOfType<ExtraField.Choice>();

        settings.Key.ShouldBe("plate");
        (field.Key, field.Fallback, string.Join(' ', field.Options.Select(o => o.Id))).ShouldBe(("modes", "3", "2 3 4"));
    }

    /// <summary>A module sounds the same from one version to the next, because saved patches are built on it.</summary>
    [Theory]
    [InlineData("flyback.figures.plate(trigger: square(freq: 3), modes: \"2\") |> out.left", 0f, 0f, -0.19952643f, 0.051155236f, -0.45806584f, -0.35244104f)]
    [InlineData("flyback.figures.plate(trigger: square(freq: 3), modes: \"3\", aspect: 1.7, brightness: 0.9) |> out.left", 0f, 0f, -0.17179964f, -0.18204832f, -0.11783919f, -0.27769867f)]
    [InlineData("flyback.figures.plate(trigger: square(freq: 3), modes: \"4\", freq: 330, strike_x: 0.1, decay: 0.5) |> out.left", 0f, 0f, -0.01704482f, 0.0689382f, -0.095338866f, 0.097097546f)]
    [InlineData("flyback.figures.harmonograph(trigger: square(freq: 3)).left |> out.left", -0f, 0f, -0.6043451f, 0.5059619f, 0.00697109f, 0.38708216f)]
    [InlineData("flyback.figures.harmonograph(trigger: square(freq: 3), ratio: 1.25, twist: 0.3, damping: 1).right |> out.left", 0f, 0f, 0.053432986f, -0.6554192f, 0.7636862f, 0.18320036f)]
    public void It_keeps_its_sound(string text, params float[] expected) =>
        ShippedText.ShouldSound(ShippedText.Heard(text), expected);
}

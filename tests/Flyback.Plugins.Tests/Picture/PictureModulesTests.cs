using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests.Picture;

/// <summary>
/// The Picture plugin's modules written in the text: their settings and what they draw stay as
/// saved patches hold them.
/// </summary>
public class PictureModulesTests
{
    /// <summary>Places along the middle row, of the 64 <see cref="ShippedText.Drawn"/> reads.</summary>
    private static readonly int[] Places = [3, 14, 25, 38, 47, 61];

    private static readonly ModuleCatalog Plugin = ShippedPlugins.Loaded.Modules;

    [Theory]
    [InlineData("fractal", "octaves", "4", "1 2 3 4 5 6 7 8")]
    [InlineData("layer", "mode", "normal", "normal add multiply screen overlay difference lighten darken")]
    public void A_setting_is_kept_under_the_modules_own_name(string module, string key, string fallback, string options)
    {
        var settings = Plugin.Get("flyback.picture." + module).ShouldNotBeNull().Extra<SettingsExtra>().ShouldNotBeNull();
        var field = settings.Fields.ShouldHaveSingleItem().ShouldBeOfType<ExtraField.Choice>();

        settings.Key.ShouldBe(module);
        (field.Key, field.Fallback, string.Join(' ', field.Options.Select(o => o.Id))).ShouldBe((key, fallback, options));
    }

    /// <summary>A module draws the same from one version to the next, because saved patches are built on it.</summary>
    [Theory]
    [InlineData("circle(x: x * 2, radius: 0.4)", 1.4125f, 0.725f, 0.037499994f, -0.025000006f, 0.5375f, 1.4125f)]
    [InlineData("box(width: 0.6, height: 0.3, corner: 0.1)", 0.30624998f, -0.037500024f, -0.3f, -0.3f, -0.13125002f, 0.30624998f)]
    [InlineData("polygon(sides: 5.7, radius: 0.6)", 0.37648475f, 0.04955907f, -0.2773666f, -0.30708712f, -0.039602477f, 0.37648475f)]
    [InlineData("star(points: 7, sharpness: 0.9)", 0.43331358f, 0.13419876f, 0.03875049f, 0.030749265f, 0.10276028f, 0.43331358f)]
    [InlineData("arc(sweep: 0.3, width: 0.3)", 0.43147862f, 0.18366775f, 0.19767669f, 0.21532938f, 0.1508319f, 0.43147862f)]
    [InlineData("line(x1: 0.2, y1: 0.4, width: 0.1)", 1.0763457f, 0.7610495f, 0.4790955f, 0.28342617f, 0.20162322f, 0.40501392f)]
    [InlineData("line(x1: 0.2, y1: 0.4).along", 0f, 0f, 0f, 0.36249998f, 1f, 1f)]
    [InlineData("combine(a: x, b: 0.2 - x, smoothness: 0.3).union", -0.90625f, -0.5625f, -0.21875f, -0.00052083295f, -0.26875f, -0.70625f)]
    [InlineData("combine(a: x, b: 0.2 - x, smoothness: 0.3).intersection", 1.10625f, 0.7625f, 0.41875f, 0.20052084f, 0.46875f, 0.90625f)]
    [InlineData("combine(a: x, b: 0.2 - x, smoothness: 0.3).difference", -0.8979167f, -0.5541667f, -0.21041666f, 0.19583334f, 0.47708333f, 0.9145833f)]
    [InlineData("fill(distance: x, softness: 0.5)", 1f, 1f, 0.98876953f, 0.04296875f, 0f, 0f)]
    [InlineData("fill(distance: x, softness: 0.1, width: 0.6).outline", 0f, 0f, 1f, 1f, 0f, 0f)]
    [InlineData("palette(t: x, cycles: 3, spread: 0.1, brightness: 0.6, contrast: 0.7)", 0.46343714f, 0.33212182f, 0.21110094f, -0.04671561f, 0.01797121f, 0.46343714f)]
    [InlineData("hsv(color: hsv(abs(x), 0.6, 0.7)).hue", 0.90625f, 0.5625f, 0.21875f, 0.1875f, 0.46875f, 0.90625f)]
    [InlineData("hsv(color: hsv(0.1, abs(x), 0.7)).saturation", 0.90625f, 0.5625f, 0.21875f, 0.1875f, 0.46875f, 0.90625f)]
    [InlineData("hsv(color: hsv(0.1, 0.5, abs(x))).value", 0.90625f, 0.5625f, 0.21875f, 0.1875f, 0.46875f, 0.90625f)]
    [InlineData("grade(color: hsv(x, 1, 0.8), saturation: 0.3, contrast: 2, gamma: 1.7)", 0.5045219f, 0.16912487f, 0.012114891f, 0.88292193f, 0.18171085f, 0.10365771f)]
    [InlineData("posterise(color: hsv(x, 1, 0.8), levels: 6)", 0.8f, 0f, 0.6f, 0.8f, 0f, 0.8f)]
    [InlineData("layer(base: hsv(x, 1, 1), top: hsv(0.3, 0.5, 0.8), amount: 0.6, mode: \"normal\")", 0.68799996f, 0.288f, 0.56299996f, 0.63799995f, 0.288f, 0.68799996f)]
    [InlineData("layer(base: hsv(x, 1, 1), top: hsv(0.3, 0.5, 0.8), amount: 0.6, mode: \"add\")", 1.288f, 0.288f, 0.9755f, 1.163f, 0.288f, 1.288f)]
    [InlineData("layer(base: hsv(x, 1, 1), top: hsv(0.3, 0.5, 0.8), amount: 0.6, mode: \"multiply\")", 0.68799996f, 0f, 0.473f, 0.602f, 0f, 0.68799996f)]
    [InlineData("layer(base: hsv(x, 1, 1), top: hsv(0.3, 0.5, 0.8), amount: 0.6, mode: \"screen\")", 1f, 0.288f, 0.7775f, 0.911f, 0.288f, 1f)]
    [InlineData("layer(base: hsv(x, 1, 1), top: hsv(0.3, 0.5, 0.8), amount: 0.6, mode: \"overlay\")", 1f, 0f, 0.68f, 0.872f, 0f, 1f)]
    [InlineData("layer(base: hsv(x, 1, 1), top: hsv(0.3, 0.5, 0.8), amount: 0.6, mode: \"difference\")", 0.712f, 0.288f, 0.3995f, 0.587f, 0.288f, 0.712f)]
    [InlineData("layer(base: hsv(x, 1, 1), top: hsv(0.3, 0.5, 0.8), amount: 0.6, mode: \"lighten\")", 1f, 0.288f, 0.6875f, 0.875f, 0.288f, 1f)]
    [InlineData("layer(base: hsv(x, 1, 1), top: hsv(0.3, 0.5, 0.8), amount: 0.6, mode: \"darken\")", 0.68799996f, 0f, 0.56299996f, 0.63799995f, 0f, 0.68799996f)]
    [InlineData("fractal(z: t, octaves: \"3\")", 0.6713141f, 0.3760388f, 0.3496898f, 0.49031946f, 0.47574052f, 0.46229163f)]
    [InlineData("fractal(x: x * 3, scale: 3.3, roughness: 0.7).folded", 0.49381724f, 0.4536772f, 0.36051708f, 0.5925824f, 0.2377034f, 0.33281422f)]
    [InlineData("cells(z: t, scale: 7, jitter: 0.5)", 0.65357685f, 0.5728274f, 0.45623857f, 0.5317767f, 0.40018126f, 0.34840316f)]
    [InlineData("cells(scale: 5).edge", 0.1452968f, 0.09899298f, 0.09819834f, 0.08947565f, 0.13074304f, 0.30980566f)]
    [InlineData("cells(scale: 3).cell", 0.7601059f, 0.27474773f, 0.66318417f, 0f, 0.71332115f, 0.5867807f)]
    public void It_draws_these_values(string call, params float[] expected)
    {
        var drawn = ShippedText.Drawn($"flyback.picture.{call} |> out.color");

        for (var i = 0; i < Places.Length; i++) drawn[Places[i]].ShouldBe(expected[i], 1e-5f, $"place {Places[i]}");
    }

    /// <summary>The palette lists a plugin's modules in the order it adds them.</summary>
    [Fact]
    public void The_modules_come_in_their_own_order_whichever_way_each_is_written() =>
        Plugin.All.Where(d => d.TypeId.StartsWith("flyback.picture.", StringComparison.Ordinal)).Select(d => d.Name).ShouldBe(
        [
            "Circle", "Box", "Polygon", "Star", "Arc", "Line", "Text", "Plot", "Combine", "Fill", "Palette", "To HSV",
            "Grade", "Posterise", "Layer", "Fractal", "Cells", "Raymarch",
        ]);
}

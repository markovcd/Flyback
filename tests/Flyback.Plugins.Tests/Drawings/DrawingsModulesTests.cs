using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests.Drawings;

/// <summary>The Drawings plugin's modules written in the text: where they put a point stays as saved patches hold it.</summary>
public class DrawingsModulesTests
{
    /// <summary>A module gives the same from one version to the next, because saved patches are built on it.</summary>
    [Theory]
    [InlineData("rotate3d(x: x, y: 0.4, z: 0.7, yaw: 0.5, pitch: 1.1, roll: 2).x", 0.8762343f, 0.6171442f, 0.35805416f, 0.051856827f, -0.16012594f, -0.48987693f)]
    [InlineData("rotate3d(x: x, y: 0.4, z: 0.7, yaw: 0.5, pitch: 1.1, roll: 2).y", -0.10455238f, 0.108633645f, 0.32181966f, 0.57376677f, 0.7481917f, 1.0195193f)]
    [InlineData("rotate3d(x: x, y: 0.4, z: 0.7, yaw: 0.5, pitch: 1.1, roll: 2).z", 0.83220875f, 0.75745493f, 0.6827012f, 0.59435576f, 0.5331936f, 0.43805242f)]
    [InlineData("translate3d(x: x, dx: 0.3).x", -0.60625f, -0.2625f, 0.08125001f, 0.4875f, 0.76875f, 1.20625f)]
    [InlineData("scale3d(x: x, scale: 1.5, sx: -0.5).x", 0.6796875f, 0.421875f, 0.1640625f, -0.140625f, -0.3515625f, -0.6796875f)]
    [InlineData("perspective(x: 0.5, z: x * 3, distance: 2).x", 0.21192053f, 0.27118644f, 0.3764706f, 0.6956522f, 1.6842105f, 10f)]
    [InlineData("perspective(z: x).depth", -0.90625f, -0.5625f, -0.21875f, 0.1875f, 0.46875f, 0.90625f)]
    public void It_puts_a_point_where_it_did(string text, params float[] expected) =>
        ShippedText.ShouldDraw($"flyback.drawings.{text} |> out.color", expected);
}

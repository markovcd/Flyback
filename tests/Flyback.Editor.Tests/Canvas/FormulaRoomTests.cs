using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Flyback.Core.Graph;
using Flyback.Editor.Canvas;
using Shouldly;

namespace Flyback.Editor.Tests.Canvas;

/// <summary>A formula keeps clear of the numbers drawn beside it.</summary>
public class FormulaRoomTests : EditorTest
{
    /// <summary>A link to a knob that is gone leaves the number showing, so the formula makes room for it.</summary>
    [AvaloniaFact]
    public void An_input_left_on_a_knob_that_is_gone_still_has_its_number_kept_clear()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var expression = b.Add(MathModules.ExpressionTypeId, 300, 200, (0, -123.456f));
        expression.SetState("expression", new JsonObject { ["formula"] = "a * 0.11" });

        var resting = Room();

        var knob = b.Patch.AddControl();
        ControlMap.Link(expression, 0, new ControlLink(knob.Id, 0f, 1f));
        var linked = Room();

        b.Patch.Controls!.Clear();

        Room().ShouldBe(resting);
        resting.Width.ShouldBeLessThan(linked.Width);

        Rect Room()
        {
            var def = NodeCatalog.Get(expression.TypeId)!;

            return FormulaLayout.FormulaBlock(b.Patch, expression, def, Geometry.Bounds(expression, def), compact: false, static _ => Brushes.White)
                .ShouldNotBeNull().Area;
        }
    }
}

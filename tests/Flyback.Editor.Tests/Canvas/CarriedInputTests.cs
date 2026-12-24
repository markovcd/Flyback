using Avalonia;
using Avalonia.Headless.XUnit;
using Flyback.Core.Graph;
using Flyback.Editor.Canvas;
using Flyback.Editor.Knobs;
using Shouldly;

namespace Flyback.Editor.Tests.Canvas;

/// <summary>An unwired input that carries an earlier one shows that one's name and has no knob, since its number is never read.</summary>
public class CarriedInputTests : EditorTest
{
    private static readonly NodeDef AutoChord = NodeCatalog.BuiltIn.Require(ChordModules.AutoChordTypeId);

    private static int Note => Enumerable.Range(0, AutoChord.Inputs.Count).Single(i => AutoChord.Inputs[i].Name == "note");

    private static (Patch Patch, NodeInstance Chord) Board()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);

        return (b.Patch, b.Add(ChordModules.AutoChordTypeId, 300, 200));
    }

    /// <summary>The tonic's row, which does show its number, is there to say the two boards can be told apart.</summary>
    [AvaloniaFact]
    public void Its_row_is_drawn_the_same_whatever_number_is_stored()
    {
        Row(Note, 48f).ShouldBe(Row(Note, 72f));
        Row(0, 48f).ShouldNotBe(Row(0, 72f));

        List<Avalonia.Media.Color> Row(int port, float number)
        {
            var (patch, chord) = Board();
            chord.InputValues[port] = number;

            var (editor, window) = Editing(patch);
            var center = editor.Geometry.InputPort(chord, AutoChord, port);

            return Pixels(editor, window, new Rect(center.X, center.Y - 6, editor.Geometry.Bounds(chord, AutoChord).Width, 12));
        }
    }

    [AvaloniaFact]
    public void Its_tip_names_what_it_carries()
    {
        var (patch, chord) = Board();

        SocketTips.Resting(patch, chord, AutoChord, Note).ShouldBe("Normalled from tonic");
        SocketTips.Resting(patch, chord, AutoChord, 0).ShouldBe("C4");
    }

    [AvaloniaFact]
    public void Randomizing_its_module_leaves_it_alone()
    {
        var (patch, chord) = Board();

        ModuleDie.Rollable(patch, chord).Select(knob => knob.Spec.Name).ShouldBe(["tonic", "root"]);
    }
}

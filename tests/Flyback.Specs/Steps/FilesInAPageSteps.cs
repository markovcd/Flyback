using Flyback.Core.Graph;
using Flyback.Editor.Shell;
using Flyback.Engine.Graph;
using Flyback.Engine.Render;
using Flyback.Specs.Support;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Shouldly;

namespace Flyback.Specs.Steps;

/// <summary>A file with no path that a page's or a phone's picker hands the module panel, and where it goes with the patch.</summary>
[Binding]
public sealed class FilesInAPageSteps(EditorDriver editor, PatchContext context, HandedViewer viewer)
{
    private readonly BrowserPicker picker = new();

    [Given("a MIDI File with no file chosen")]
    public void GivenAnEmptyMidiFile()
    {
        context.Add("song", MidiModules.MidiFileTypeId);
        context.Add("screen", "output");
        context.Wire("song", "gate", "screen", "left");
        context.SetInput("screen", "volume", 1f);

        editor.Services += services => services.AddSingleton<IFilePickers>(picker);
    }

    [Given("the editor is on a phone")]
    public void GivenOnAPhone() => editor.Setup = editor.Setup with { Host = editor.Setup.Host with { Place = EditorPlace.Device } };

    [When("a MIDI file of a note held for half a second is chosen for it from the browser")]
    [When("a MIDI file of a note held for half a second is chosen for it from the phone")]
    public void WhenChosen()
    {
        picker.Ready = BrowserFile.Of("tune.mid", MidiFiles.Bytes((60, 0, 0.5)));

        editor.Select(context.Node("song").Id);
        editor.PressInRow("midi file", "chooseFile");
    }

    [When("the patch is saved on the phone as {string}")]
    public void WhenSaved(string name)
    {
        picker.Saving = BrowserFile.Of(name, []);
        editor.SaveToPicked();
    }

    [Then("the editor says that the save left the chosen file out")]
    public void ThenLeftOut() => editor.Reported.ShouldContain(said => said.Contains("without 1 file(s)", StringComparison.Ordinal));

    [Then("the editor does not say that the save left the chosen file out")]
    public void ThenNothingLeftOut()
    {
        editor.Reported.ShouldContain(said => said.StartsWith("Saved ", StringComparison.Ordinal));
        editor.Reported.ShouldNotContain(said => said.Contains("without", StringComparison.Ordinal));
    }

    [Then("the MIDI File's panel names {string}")]
    public void ThenNamed(string name)
    {
        editor.Select(context.Node("song").Id);
        editor.PanelRow("midi file").ShouldBe($"{name} Choose…");
    }

    [When("the patch plays from the bundle the viewer was handed")]
    public void WhenPlaysFromBundle()
    {
        var (_, bundle) = viewer.Handed.ShouldNotBeNull();
        var read = PatchBundle.Read(new MemoryStream(bundle));

        context.Replace(read.Patch);
        context.Files = BundleFiles.Of(read);
    }
}

using System.Text;
using Flyback.Editor.Shell;
using Flyback.Specs.Support;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Shouldly;

namespace Flyback.Specs.Steps;

/// <summary>The Packs window of an editor in a page, and a pack its picker hands it.</summary>
[Binding]
public sealed class PackWindowSteps(EditorDriver editor) : IDisposable
{
    private readonly BrowserPicker picker = new();
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-page-packs-");

    [Given("the page keeps module packs")]
    public void GivenThePageKeepsPacks()
    {
        editor.Setup = editor.Setup with { Folders = editor.Setup.Folders with { PackFolder = folder.FullName } };
        editor.Services += services => services.AddSingleton<IFilePickers>(picker);
    }

    [When("PACKS is pressed")]
    public void WhenPacksPressed() => editor.PressPanelButton("packs");

    [When("a module pack is installed there from a file:")]
    public void WhenInstalledFromAFile(string text)
    {
        picker.Ready = BrowserFile.Of("mine.fbks", Encoding.UTF8.GetBytes(text));
        editor.PressPanelButton("installPackFile");
    }

    [Then("the Packs window says {string}")]
    public void ThenThePacksWindowSays(string text) => editor.PacksWindowText.ShouldContain(text);

    public void Dispose() => folder.Delete(recursive: true);
}

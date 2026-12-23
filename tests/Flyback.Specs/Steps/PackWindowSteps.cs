using System.Text;
using Flyback.Editor.Shell;
using Flyback.Specs.Support;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Shouldly;

namespace Flyback.Specs.Steps;

/// <summary>The lists of packs, in the Packs window or the plugins window's tab, and a pack the picker hands them.</summary>
[Binding]
public sealed class PackWindowSteps(EditorDriver editor) : IDisposable
{
    private readonly BrowserPicker picker = new();
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-page-packs-");

    [Given("the page keeps module packs")]
    [Given("the editor keeps module packs")]
    public void GivenThePageKeepsPacks()
    {
        editor.Setup = editor.Setup with { Folders = editor.Setup.Folders with { PackFolder = folder.FullName } };
        editor.Services += services => services.AddSingleton<IFilePickers>(picker);
    }

    [When("PACKS is pressed")]
    public void WhenPacksPressed() => editor.PressPanelButton("packs");

    [When("the plugins window's Packs tab is opened")]
    public void WhenPacksTabOpened() => editor.OpenPacksTab();

    [When("a module pack is installed there from a file:")]
    public void WhenInstalledFromAFile(string text)
    {
        picker.Ready = BrowserFile.Of("mine.fbks", Encoding.UTF8.GetBytes(text));
        editor.PressPanelButton("installPackFile");
    }

    [Then("the Packs window says {string}")]
    [Then("the Packs tab says {string}")]
    public void ThenThePacksWindowSays(string text) => editor.PacksWindowText.ShouldContain(text);

    public void Dispose() => folder.Delete(recursive: true);
}

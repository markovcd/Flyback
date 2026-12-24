using Avalonia.Headless.XUnit;
using Flyback.Editor.Hubs;
using Flyback.Tests;
using Shouldly;
using Xunit;

namespace Flyback.Editor.Tests.Files;

/// <summary>Saving over a patch swaps the whole new one in, so a save that fails cannot cost the old one.</summary>
public sealed class SavedOverTests : EditorTest
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-over");

    public override void Dispose()
    {
        base.Dispose();
        folder.Delete(recursive: true);
    }

    [AvaloniaTheory]
    [InlineData("kept.fbk")]
    [InlineData("kept.fbks")]
    [InlineData("kept.fbkb")]
    public void The_old_file_is_whole_until_the_new_one_is(string name)
    {
        var path = Path.Combine(folder.FullName, name);
        File.WriteAllText(path, "the patch saved here before");

        using var held = new HeldFile(path);

        Save(path).ShouldBeTrue();

        held.ReplacedWhole().ShouldBeTrue();
        folder.GetFiles().Select(file => file.Name).ShouldBe([name], "nothing is left beside it");
    }

    [AvaloniaTheory]
    [InlineData("kept.fbk")]
    [InlineData("kept.fbks")]
    [InlineData("kept.fbkb")]
    public void A_save_that_is_refused_keeps_the_old_file_and_says_so(string name)
    {
        var path = Path.Combine(folder.FullName, name);
        File.WriteAllText(path, "the patch saved here before");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        try
        {
            Save(path).ShouldBeFalse();
            File.ReadAllText(path).ShouldBe("the patch saved here before");
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    private bool Save(string path)
    {
        var window = NewMainWindow();
        var files = Service<PatchFiles>(window);
        var file = StorageFiles.OnDisk(path);

        window.Show();
        Settle(window);

        var saving = path.EndsWith(".fbks", StringComparison.Ordinal) ? files.SaveSourceAsync(file) : files.SavePatchFileAsync(file);
        Pump(() => saving.IsCompleted, window);

        return saving.Result;
    }
}

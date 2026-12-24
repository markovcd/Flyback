using System.Text.RegularExpressions;
using Flyback.Tests;
using Shouldly;

namespace Flyback.Core.Tests.Architecture;

/// <summary>A file is saved through <see cref="WholeFile"/> everywhere, so no save can leave half of one behind.</summary>
[TestCategory(TestCategory.Unmeasured)]
public partial class WholeFileWritingTests
{
    /// <summary>The files that write or swap one themselves, and why each does.</summary>
    private static readonly Dictionary<string, string> OnTheirOwn = new()
    {
        ["src/Flyback.Core/WholeFile.cs"] = "the one place it is done",
        ["src/Flyback.Assist/Decide/ModelStore.cs"] = "a download, swapped in once its hash is right",
        ["src/Flyback.Editor.Desktop/Updates/Installer.cs"] = "moves the program's own files, which are whole already",
        ["src/Flyback.Editor.Desktop/Updates/UpdateDownloader.cs"] = "a download into a folder made for it",
        ["src/Flyback.Engine/Render/ClipWriter.cs"] = "a recording, written as it plays",
        ["src/Flyback.Engine/Render/ClipWriters/FfmpegClipWriter.cs"] = "a recording, and the half of one ffmpeg finished",
        ["src/Flyback.Engine/Render/Mp3Reader.cs"] = "a copy ffmpeg reads, in the temporary folder",
    };

    [Fact]
    public void Nothing_else_writes_over_a_file()
    {
        var writers = Sources()
            .Where(file => WritesOver().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(Repository.Root, file).Replace('\\', '/'))
            .Order()
            .ToList();

        writers.Except(OnTheirOwn.Keys).ShouldBeEmpty("use WholeFile.Write, or name the file here with its reason");
        OnTheirOwn.Keys.Except(writers).ShouldBeEmpty("a file named here that no longer writes over one comes off the list");
    }

    [Theory]
    [InlineData("File.WriteAllText(path, text);", true)]
    [InlineData("await File.WriteAllBytesAsync(path, bytes);", true)]
    [InlineData("System.IO.File.Replace(writing, path, null);", true)]
    [InlineData("File.Move(writing, path, overwrite: true);", true)]
    [InlineData("File.Move(Aside(path), path, true);", true)]
    [InlineData("using var file = File.Create(path);", true)]
    [InlineData("using var file = File.OpenWrite(path);", true)]
    [InlineData("using (File.Create(probe, 1, FileOptions.DeleteOnClose)) { }", false)]
    [InlineData("File.Move(from, to);", false)]
    [InlineData("File.ReadAllText(path);", false)]
    [InlineData("WholeFile.Write(path, text);", false)]
    public void The_search_knows_a_write_over_a_file(string source, bool writesOver) =>
        WritesOver().IsMatch(source).ShouldBe(writesOver);

    private static IEnumerable<string> Sources() =>
        Directory.EnumerateFiles(Repository.Path("src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Replace('\\', '/').Split('/').Any(part => part is "bin" or "obj"));

    [GeneratedRegex(@"\bFile\.(WriteAll\w+\(|OpenWrite\(|Create\((?![^;]*DeleteOnClose)|Replace\(|Move\([^;]*,\s*(overwrite:\s*)?true\))")]
    private static partial Regex WritesOver();
}

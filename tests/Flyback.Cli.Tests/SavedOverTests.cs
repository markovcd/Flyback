using System.CommandLine;
using Flyback.Cli.Common;
using Flyback.Plugins.Hosting;
using Flyback.Tests;
using PluginRegistry = Flyback.Cli.Plugins;
using Shouldly;
using Xunit;

namespace Flyback.Cli.Tests;

/// <summary>A command that writes a patch over an old one swaps the whole new one in, so a failure cannot cost the old one.</summary>
public sealed class SavedOverTests : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-cli-over");

    public void Dispose() => folder.Delete(recursive: true);

    [Theory]
    [InlineData("save", "kept.fbk")]
    [InlineData("save", "kept.fbks")]
    [InlineData("save", "kept.fbkb")]
    [InlineData("print", "kept.fbks")]
    [InlineData("pack", "kept.fbkb")]
    public void The_old_file_is_whole_until_the_new_one_is(string command, string name)
    {
        var path = Path.Combine(folder.FullName, name);
        File.WriteAllText(path, "the patch saved here before");

        using var held = new HeldFile(path);

        var said = new StringWriter();
        var code = Program.Run(
            [command, "--preset", "Plasma", "--out", path],
            new PluginRegistry(() => PluginCatalog.Empty, "nowhere", null),
            new InvocationConfiguration { Output = said, Error = said });

        code.ShouldBe(Exit.Ok, said.ToString());
        held.ReplacedWhole().ShouldBeTrue();
        folder.GetFiles().Select(file => file.Name).ShouldBe([name], "nothing is left beside it");
    }
}

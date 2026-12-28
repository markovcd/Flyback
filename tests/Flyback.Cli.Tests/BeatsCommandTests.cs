using System.CommandLine;
using System.Text.Json.Nodes;
using Flyback.Cli.Common;
using Flyback.Core;
using Flyback.Engine.Render;
using Flyback.Plugins.Hosting;
using Flyback.Tests;
using Shouldly;
using Xunit;
using PluginRegistry = Flyback.Cli.Plugins;

namespace Flyback.Cli.Tests;

/// <summary><c>beats</c> listens to a sound file and says when each beat it hears falls.</summary>
public sealed class BeatsCommandTests : IDisposable
{
    private readonly string file = Path.Combine(Path.GetTempPath(), $"flyback-beats-{Guid.NewGuid():N}.wav");

    public void Dispose() => File.Delete(file);

    [Fact]
    public void Music_with_no_drum_in_it_gives_its_tempo_and_a_beat_on_every_chord()
    {
        Save(ChordLoop.Play(100, 12));

        var (code, said) = Beats("--json");
        var beats = JsonNode.Parse(said)!["beats"]!.AsArray();

        code.ShouldBe(Exit.Ok, said);
        ((double)JsonNode.Parse(said)!["bpm"]!).ShouldBe(100, 1);
        beats.Count.ShouldBeGreaterThan(10);

        foreach (var beat in beats.Where(beat => (double)beat!["at"]! > 5))
            ChordLoop.Struck(100, 13).Min(chord => Math.Abs(chord - (double)beat!["at"]!)).ShouldBeLessThan(0.03);
    }

    [Fact]
    public void It_is_said_in_words_without_json()
    {
        Save(ChordLoop.Play(100, 8));

        var (code, said) = Beats();

        code.ShouldBe(Exit.Ok, said);
        said.ShouldStartWith("Found the beat ");
        said.ShouldContain(" bpm ");
    }

    [Fact]
    public void Silence_has_no_beat_and_exits_with_a_problem()
    {
        Save(new float[GlobalConstants.SampleRate * 4]);

        Beats().ShouldBe((Exit.Problems, "No beat heard." + Environment.NewLine));

        var (code, said) = Beats("--json");

        code.ShouldBe(Exit.Problems);
        JsonNode.Parse(said)!["beats"]!.AsArray().ShouldBeEmpty();
    }

    [Fact]
    public void A_file_that_is_no_sound_is_named_and_refused()
    {
        File.WriteAllText(file, "not a sound");

        var (code, said) = Beats();

        code.ShouldBe(Exit.Failed);
        said.ShouldContain(Path.GetFileName(file));
    }

    private (int Code, string Said) Beats(params string[] flags)
    {
        var output = new StringWriter();
        var code = Program.Run(
            ["beats", file, .. flags],
            new PluginRegistry(() => PluginCatalog.Empty, "nowhere", null),
            new InvocationConfiguration { Output = output, Error = output });

        return (code, output.ToString());
    }

    private void Save(float[] sound)
    {
        using var stream = File.Create(file);
        WavWriter.Write(stream, sound, GlobalConstants.SampleRate, channels: 1);
    }
}

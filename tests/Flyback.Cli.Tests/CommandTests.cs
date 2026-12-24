using System.CommandLine;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Flyback.Engine.Render;
using System.Text.Json;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Cli.Commands;
using Flyback.Cli.Common;
using Flyback.Cli.Models;
using Flyback.Plugins.Hosting;
using PluginRegistry = Flyback.Cli.Plugins;
using Shouldly;
using Xunit;

namespace Flyback.Cli.Tests;

/// <summary>
/// The commands, called the way the argument parser calls them.
/// </summary>
/// <remarks>
/// What is worth testing here is the part that is this program's own: which
/// exit code a shell gets, and whether the two output modes say the same thing.
/// The rendering underneath is Core's and is tested there; the parsing above is
/// System.CommandLine's and is not ours to prove.
/// </remarks>
public class CommandTests
{
    private static Patch Preset(string name) =>
        Presets.All.Single(p => p.Name == name).Build(NodeCatalog.BuiltIn);

    /// <summary>A patch naming a module nothing defines, which is what an error looks like.</summary>
    private static Patch Broken()
    {
        var patch = Preset("Plasma");
        patch.Nodes.Add(new NodeInstance { Id = Guid.NewGuid(), TypeId = "osc.nonesuch" });

        // Wired in, or the compiler never walks to it: an unknown module nothing
        // reaches costs nothing and is rightly not complained about.
        patch.Connect(patch.Nodes[^1].Id, 0, patch.Output.Id, OutputModule.ColorPort);

        return patch;
    }

    private static (int Code, string Out, string Error) Run(
        Func<TextWriter, TextWriter, int> command)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        return (command(output, error), output.ToString(), error.ToString());
    }

    // --- check ---------------------------------------------------------------

    [Fact]
    public void A_check_says_which_plugins_it_ran_with()
    {
        var (_, text, _) = Run((o, e) => CheckCommand.Run(Preset("Plasma"), "plasma.fbk", false, o, e));
        var (_, json, _) = Run((o, e) => CheckCommand.Run(Preset("Plasma"), "plasma.fbk", true, o, e));

        text.ShouldContain("plugins: ");
        JsonElement.Parse(json).TryGetProperty("plugins", out var plugins).ShouldBeTrue(json);
        plugins.ValueKind.ShouldBe(JsonValueKind.Array);
    }

    [Fact]
    public void A_check_names_the_packs_it_ran_with_apart_from_the_plugins()
    {
        var (modules, issues) = Flyback.Engine.Packs.PackModules.Into(NodeCatalog.BuiltIn, "pack ada.echoes 1.0.0\nmodule wobble(rate = 3) = sine(freq: rate)\n");
        issues.ShouldBeEmpty();

        CheckCommand.Loading(modules).ShouldBe("plugins: none. packs: ada.echoes.");
        CheckCommand.Loading(NodeCatalog.BuiltIn).ShouldBe("plugins: none.");
    }

    [Fact]
    public void A_patch_with_nothing_wrong_with_it_says_so_and_succeeds()
    {
        var (code, output, _) = Run((o, e) => CheckCommand.Run(Preset("Plasma"), "plasma.fbk", false, o, e));

        code.ShouldBe(Exit.Ok);
        output.ShouldContain("nothing to report");
    }

    /// <summary>
    /// The whole point of the command: a build can fail on it. A warning must
    /// not, or every patch with an unpatched domain would break somebody's
    /// pipeline over something they meant.
    /// </summary>
    [Fact]
    public void An_error_fails_and_a_warning_does_not()
    {
        var broken = Run((o, e) => CheckCommand.Run(Broken(), "broken.fbk", false, o, e));
        broken.Code.ShouldBe(Exit.Problems);

        // The empty preset is the Output alone, which warns and nothing more.
        var empty = Run((o, e) => CheckCommand.Run(Preset("Empty"), "empty.fbk", false, o, e));
        empty.Code.ShouldBe(Exit.Ok);
        empty.Out.ShouldContain("warning");
    }

    /// <summary>
    /// What a build asks for when a warning is not something it means to carry.
    /// The same patch and the same report either way — only the number the shell
    /// gets changes.
    /// </summary>
    [Fact]
    public void Strict_fails_on_a_warning_and_plain_does_not()
    {
        var plain = Run((o, e) => CheckCommand.Run(Preset("Empty"), "empty.fbk", false, o, e));
        var strict = Run((o, e) => CheckCommand.Run(Preset("Empty"), "empty.fbk", false, o, e, strict: true));

        plain.Code.ShouldBe(Exit.Ok);
        strict.Code.ShouldBe(Exit.Problems);
        strict.Out.ShouldBe(plain.Out);
    }

    /// <summary>An error is an error whether or not anybody asked for strictness.</summary>
    [Fact]
    public void Strict_changes_nothing_about_a_patch_that_already_fails()
    {
        Run((o, e) => CheckCommand.Run(Broken(), "broken.fbk", false, o, e, strict: true))
            .Code.ShouldBe(Exit.Problems);
    }

    [Fact]
    public void An_issue_names_the_module_rather_than_its_id()
    {
        var (_, output, _) = Run((o, e) => CheckCommand.Run(Preset("Empty"), "empty.fbk", false, o, e));

        output.ShouldContain("Output:");
        output.ShouldNotContain(Preset("Empty").Output.Id.ToString());
    }

    [Fact]
    public void The_json_and_the_prose_agree_about_how_bad_it_is()
    {
        var patch = Broken();

        var prose = Run((o, e) => CheckCommand.Run(patch, "broken.fbk", false, o, e));
        var json = Run((o, e) => CheckCommand.Run(patch, "broken.fbk", true, o, e));

        json.Code.ShouldBe(prose.Code);

        using var read = JsonDocument.Parse(json.Out);
        read.RootElement.GetProperty("errors").GetInt32().ShouldBeGreaterThan(0);
        read.RootElement.GetProperty("issues").GetArrayLength().ShouldBe(
            read.RootElement.GetProperty("errors").GetInt32()
            + read.RootElement.GetProperty("warnings").GetInt32());
    }

    /// <summary>
    /// Text that does not build is a patch with something wrong with it, said
    /// where in the text, and in JSON when JSON was asked for.
    /// </summary>
    [Fact]
    public void Text_that_does_not_build_is_reported_by_line_as_json()
    {
        using var directory = new Scratch();
        var file = directory.File("twice.fbks");

        File.WriteAllText(file.FullName, "x |> color.hsv(hue: _) |> out.color\ny |> color.hsv(hue: _) |> out.color\n");

        var output = new StringWriter();
        var code = Program.Run(
            ["check", file.FullName, "--json"],
            new PluginRegistry(() => PluginCatalog.Empty, "nowhere", null),
            new InvocationConfiguration { Output = output, Error = TextWriter.Null });

        code.ShouldBe(Exit.Problems);

        using var read = JsonDocument.Parse(output.ToString());
        var issue = read.RootElement.GetProperty("issues").EnumerateArray().ShouldHaveSingleItem();

        issue.GetProperty("severity").GetString().ShouldBe("error");
        issue.GetProperty("code").GetString().ShouldBe("wired-twice");
        issue.GetProperty("line").GetInt32().ShouldBe(2);
        issue.GetProperty("message").GetString().ShouldNotBeNull().ShouldContain("already wired on line 1");
    }

    /// <summary>Machine-readable means machine-readable: nothing but the document on stdout.</summary>
    [Fact]
    public void Json_output_is_a_document_and_nothing_else()
    {
        var (_, output, _) = Run((o, e) => InfoCommand.Run(Preset("Nebula"), "nebula.fbk", true, o, e));

        Should.NotThrow(() => JsonDocument.Parse(output));
    }

    // --- info ----------------------------------------------------------------

    /// <summary>
    /// The two halves are counted separately, which is the fact this command
    /// exists to show: Nebula is an elaborate picture and silence, so its sound
    /// program is a fraction of the size and says it has nothing wired in.
    /// </summary>
    [Fact]
    public void Each_half_is_costed_on_its_own()
    {
        var (code, output, _) = Run((o, e) => InfoCommand.Run(Preset("Nebula"), "nebula.fbk", false, o, e));

        code.ShouldBe(Exit.Ok);
        output.ShouldContain("picture");
        output.ShouldContain("sound");
        output.ShouldContain("nothing wired in");
    }

    /// <summary>A group is costed by the ops that go with it, and the patch is as it was afterwards.</summary>
    [Fact]
    public void A_group_is_costed_by_what_it_adds()
    {
        var patch = Preset("Plasma");
        var inside = patch.Nodes.Where(n => !OutputModule.IsSink(n.TypeId)).Take(3).Select(n => n.Id).ToArray();
        var group = patch.Group(inside).ShouldNotBeNull();

        group.Name = "Heart";

        var (code, output, _) = Run((o, e) => InfoCommand.Run(patch, "plasma.fbk", true, o, e, byGroup: true));

        code.ShouldBe(Exit.Ok);

        var listed = JsonElement.Parse(output).GetProperty("groups").EnumerateArray().Single();

        listed.GetProperty("name").GetString().ShouldBe("Heart");
        listed.GetProperty("modules").GetInt32().ShouldBe(3);
        listed.GetProperty("picture").GetInt32().ShouldBeGreaterThan(0);
        patch.Nodes.ShouldAllBe(n => !inside.Contains(n.Id) || !n.Off);
    }

    [Fact]
    public void A_patch_with_no_groups_says_so_under_by_group()
    {
        var (_, output, _) = Run((o, e) => InfoCommand.Run(Preset("Empty"), "empty.fbk", false, o, e, byGroup: true));

        output.ShouldContain("groups    none");
    }

    /// <summary>
    /// Said when there is some and left out when there is not, so that a row of
    /// zeroes never stands where a fact should be.
    /// </summary>
    /// <remarks>
    /// An oscillator emits a phase accumulator wherever it is compiled, the
    /// picture included — drawn rather than heard it falls back to a multiply,
    /// but the op is in the program either way. So the patch without one is the
    /// patch with no oscillator in it at all.
    /// </remarks>
    [Fact]
    public void State_is_mentioned_only_by_a_patch_that_has_some()
    {
        var oscillated = Run((o, e) => InfoCommand.Run(Preset("Plasma"), "plasma.fbk", false, o, e));
        var bare = Run((o, e) => InfoCommand.Run(Preset("Empty"), "empty.fbk", false, o, e));

        oscillated.Out.ShouldContain("phase accumulator");
        bare.Out.ShouldNotContain("phase accumulator");
    }

    /// <summary>A patch that sets no length still has one, the default, and says it is not its own.</summary>
    [Fact]
    public void The_length_is_reported_with_whether_the_patch_sets_it()
    {
        var unset = Preset("Nebula");
        var set = Preset("Nebula");
        set.Length = 90.5;

        using var none = JsonDocument.Parse(Run((o, e) => InfoCommand.Run(unset, "nebula.fbk", true, o, e)).Out);
        using var some = JsonDocument.Parse(Run((o, e) => InfoCommand.Run(set, "nebula.fbk", true, o, e)).Out);

        none.RootElement.GetProperty("length").GetProperty("seconds").GetDouble().ShouldBe(Patch.DefaultLength);
        none.RootElement.GetProperty("length").GetProperty("set").GetBoolean().ShouldBeFalse();
        some.RootElement.GetProperty("length").GetProperty("seconds").GetDouble().ShouldBe(90.5);
        some.RootElement.GetProperty("length").GetProperty("set").GetBoolean().ShouldBeTrue();
    }

    /// <summary>A polyphonic patch says how many voices it runs and on how many modules; any other says nothing.</summary>
    [Fact]
    public void Voices_are_mentioned_only_by_a_patch_that_has_some()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        var voice = builder.Add(PolyphonyModules.VoiceTypeId, 0, 0);
        var add = builder.Add("math.add", 0, 0);
        var output = builder.Add(OutputModule.TypeId, 0, 0);

        voice.SetState("voices", new System.Text.Json.Nodes.JsonObject { ["voices"] = 3f });
        builder.Wire(voice, 0, add, 0).Wire(add, 0, output, OutputModule.LeftPort);

        var poly = Run((o, e) => InfoCommand.Run(builder.Patch, "chord.fbk", false, o, e));
        var bare = Run((o, e) => InfoCommand.Run(Preset("Plasma"), "plasma.fbk", false, o, e));

        using var read = JsonDocument.Parse(Run((o, e) => InfoCommand.Run(builder.Patch, "chord.fbk", true, o, e)).Out);

        poly.Out.ShouldContain("voices    up to 3, on 2 modules");
        bare.Out.ShouldNotContain("voices");
        read.RootElement.GetProperty("voices").GetProperty("most").GetInt32().ShouldBe(3);
        read.RootElement.GetProperty("voices").GetProperty("modules").GetInt32().ShouldBe(2);
    }

    /// <summary>One of anything is not "1 things".</summary>
    [Fact]
    public void Counts_are_written_in_the_number_they_are()
    {
        Writing.Count(1, "delay line").ShouldBe("1 delay line");
        Writing.Count(2, "delay line").ShouldBe("2 delay lines");
        Writing.Count(0, "error").ShouldBe("0 errors");
    }

    // --- render --------------------------------------------------------------

    [Theory]
    [InlineData(".png")]
    [InlineData(".wav")]
    [InlineData(".avi")]
    public void Every_kind_of_file_is_written_and_is_not_empty(string extension)
    {
        using var directory = new Scratch();
        var file = directory.File($"out{extension}");

        var (code, _, _) = Run((_, e) => RenderCommand.Run(
            Preset("Drone"),
            new RenderOptions(file, 64, 36, Seconds: 0.25d, Fps: 8d),
            e));

        code.ShouldBe(Exit.Ok);
        file.Refresh();
        file.Exists.ShouldBeTrue();
        file.Length.ShouldBeGreaterThan(0);
    }

    [Theory]
    [InlineData(".wav")]
    [InlineData(".avi")]
    public void Asked_for_its_loudness_a_render_says_how_loud_it_came_out(string extension)
    {
        using var directory = new Scratch();

        var file = directory.File($"out{extension}");

        var (code, output, _) = Run((o, e) => RenderCommand.Run(
            Preset("Drone"),
            new RenderOptions(file, 64, 36, Seconds: 1d, Fps: 8d, Loudness: true),
            e,
            output: o));

        code.ShouldBe(Exit.Ok);
        output.ShouldMatch(@"loudness: -?\d+\.\d LUFS integrated, -?\d+\.\d dBTP true peak");
    }

    [Fact]
    public void A_still_has_no_loudness_to_report()
    {
        using var directory = new Scratch();

        var still = directory.File("out.png");

        var (_, output, _) = Run((o, e) => RenderCommand.Run(
            Preset("Drone"), new RenderOptions(still, 64, 36, Loudness: true), e, output: o));

        output.ShouldContain("no sound to measure");
    }

    [Fact]
    public void A_sound_from_a_second_in_is_the_tail_of_the_whole_sound()
    {
        using var directory = new Scratch();
        var whole = directory.File("whole.wav");
        var tail = directory.File("tail.wav");

        Run((_, e) => RenderCommand.Run(Preset("Drone"), new RenderOptions(whole, 64, 36, Seconds: 1.5d), e)).Code.ShouldBe(Exit.Ok);
        Run((_, e) => RenderCommand.Run(Preset("Drone"), new RenderOptions(tail, 64, 36, Seconds: 0.5d, From: 1d), e)).Code.ShouldBe(Exit.Ok);

        var all = WavReader.Read(whole.FullName, out _).ShouldNotBeNull().Samples;
        var rest = WavReader.Read(tail.FullName, out _).ShouldNotBeNull().Samples;

        rest.Length.ShouldBe(all.Length / 3);
        rest.ShouldBe(all[^rest.Length..]);
    }

    [Theory]
    [InlineData("out.png", 1d, "--at picks a still's moment")]
    [InlineData("out.wav", -1d, "from 0")]
    public void A_start_a_file_cannot_have_is_refused_before_anything_is_written(string name, double from, string said)
    {
        using var directory = new Scratch();
        var file = directory.File(name);

        var (code, _, error) = Run((_, e) => RenderCommand.Run(Preset("Drone"), new RenderOptions(file, 64, 36, From: from), e));

        code.ShouldBe(Exit.Failed);
        error.ShouldContain(said);
        file.Refresh();
        file.Exists.ShouldBeFalse();
    }

    /// <summary>
    /// Every one of these is multiplied by a rate into a count of samples or frames,
    /// so each is refused by name rather than overflowing or playing for ever.
    /// </summary>
    [Theory]
    [InlineData("out.wav", -1d, 0d, 0d, 30d, "--seconds")]
    [InlineData("out.wav", double.NaN, 0d, 0d, 30d, "--seconds")]
    [InlineData("out.wav", 1e6, 0d, 0d, 30d, "--seconds")]
    [InlineData("out.avi", double.PositiveInfinity, 0d, 0d, 30d, "--seconds")]
    [InlineData("out.wav", 1d, 1e12, 0d, 30d, "--from")]
    [InlineData("out.avi", 1d, 1e12, 0d, 30d, "--from")]
    [InlineData("out.png", 1d, 0d, 1e12, 30d, "--at")]
    [InlineData("out.png", 1d, 0d, double.NaN, 30d, "--at")]
    [InlineData("out.png", 1d, 0d, -5d, 30d, "--at")]
    [InlineData("out.avi", 1d, 0d, 0d, double.NaN, "--fps")]
    [InlineData("out.avi", 1d, 0d, 0d, 1e9, "--fps")]
    [InlineData("out.avi", 1d, 0d, 0d, -1d, "--fps")]
    [InlineData("out.avi", 1d, 0d, 0d, 0.001d, "--fps")]
    [InlineData("out.png", 1d, 0d, 1d, 0d, "--fps")]
    public void A_number_a_render_cannot_use_is_refused_before_anything_is_written(
        string name, double seconds, double from, double at, double fps, string said)
    {
        using var directory = new Scratch();
        var file = directory.File(name);

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Preset("Drone"), new RenderOptions(file, 64, 36, At: at, Seconds: seconds, Fps: fps, From: from), e));

        code.ShouldBe(Exit.Failed);
        error.ShouldContain(said);
        file.Refresh();
        file.Exists.ShouldBeFalse();
    }

    /// <summary>A quality outside 1 to 100 is refused, as the help says, rather than quietly clamped.</summary>
    [Theory]
    [InlineData("out.avi", 0)]
    [InlineData("out.avi", 101)]
    [InlineData("out.mp4", -5)]
    public void A_quality_outside_its_range_is_refused_before_anything_is_written(string name, int quality)
    {
        using var directory = new Scratch();
        var file = directory.File(name);

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Preset("Drone"), new RenderOptions(file, 64, 36, Seconds: 0.1, Quality: quality), e));

        code.ShouldBe(Exit.Failed);
        error.ShouldContain("--quality");
        file.Refresh();
        file.Exists.ShouldBeFalse();
    }

    /// <summary>
    /// A file made of stand-ins looks exactly like a real one, so it is not
    /// written at all.
    /// </summary>
    [Fact]
    public void A_patch_with_errors_is_refused_rather_than_rendered()
    {
        using var directory = new Scratch();
        var file = directory.File("out.png");

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Broken(), new RenderOptions(file, 64, 36), e));

        code.ShouldBe(Exit.Problems);
        error.ShouldContain("refusing");
        file.Refresh();
        file.Exists.ShouldBeFalse();
    }

    /// <summary>A warning is a patch somebody may have meant, so it is said and written anyway.</summary>
    [Fact]
    public void A_patch_that_only_warns_is_still_rendered()
    {
        using var directory = new Scratch();
        var file = directory.File("out.png");

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Preset("Empty"), new RenderOptions(file, 64, 36), e));

        code.ShouldBe(Exit.Ok);
        error.ShouldContain("warning");
        file.Refresh();
        file.Exists.ShouldBeTrue();
    }

    [Fact]
    public void An_extension_nothing_can_be_written_to_is_said_plainly()
    {
        using var directory = new Scratch();

        var gif = directory.File("out.gif");

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Preset("Plasma"), new RenderOptions(gif, 64, 36), e));

        code.ShouldBe(Exit.Failed);
        error.ShouldContain(".png");
        error.ShouldContain(".wav");
        error.ShouldContain(".avi");
        error.ShouldContain(".mp4");
    }

    /// <summary>A --format nothing defines is refused, not quietly read as the extension's.</summary>
    [Fact]
    public void A_format_nothing_defines_is_said_plainly()
    {
        using var directory = new Scratch();

        var file = directory.File("out.mp4");

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Preset("Plasma"), new RenderOptions(file, 64, 36, Seconds: 0.2d, Format: "h265"), e));

        code.ShouldBe(Exit.Failed);
        error.ShouldContain("h265");
        error.ShouldContain(ClipFormats.H265Mp4.Id);

        file.Refresh();
        file.Exists.ShouldBeFalse();
    }

    /// <summary>
    /// The formats written here have one container each. ffmpeg's are left to
    /// ffmpeg, which reads the container off the name.
    /// </summary>
    [Fact]
    public void A_format_written_here_is_refused_under_another_extension()
    {
        using var directory = new Scratch();

        var file = directory.File("out.mp4");

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Preset("Plasma"), new RenderOptions(file, 64, 36, Seconds: 0.2d, Format: ClipFormats.MotionJpegAvi.Id), e));

        code.ShouldBe(Exit.Failed);
        error.ShouldContain(ClipFormats.MotionJpegAvi.Extension);

        file.Refresh();
        file.Exists.ShouldBeFalse();
    }

    /// <summary>
    /// A format ffmpeg writes, asked for on a machine with no ffmpeg. Said before
    /// anything is rendered, and said with what to do about it — ADR-0089.
    /// </summary>
    /// <remarks>
    /// The program itself, run with an empty <c>PATH</c>: a missing <c>--ffmpeg</c> falls
    /// back to <c>PATH</c> by design, and this process's own is not for one test to change.
    /// </remarks>
    [Fact]
    public void A_format_needing_ffmpeg_says_so_when_there_is_none()
    {
        using var directory = new Scratch();

        var file = directory.File("out.mp4");

        var (code, error) = Cli("render", "--preset", "Plasma", "--out", file.FullName, "--size", "64x36", "--seconds", "0.2", "--ffmpeg", Missing);

        code.ShouldBe(Exit.Failed, error);
        error.ShouldContain("ffmpeg");
        error.ShouldContain("--ffmpeg");

        file.Refresh();
        file.Exists.ShouldBeFalse();
    }

    /// <summary>Runs flyback-cli with nothing on <c>PATH</c>, and answers how it ended and what it said on stderr.</summary>
    private static (int Code, string Error) Cli(params string[] arguments)
    {
        var program = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "flyback-cli.exe" : "flyback-cli");

        var start = new ProcessStartInfo(program, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            Environment =
            {
                ["PATH"] = "",
                ["DOTNET_ROOT"] = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..")),
            },
        };

        using var process = Process.Start(start)!;
        var said = process.StandardError.ReadToEndAsync();
        _ = process.StandardOutput.ReadToEndAsync();

        if (!process.WaitForExit(TimeSpan.FromMinutes(1)))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"flyback-cli ran past a minute and was ended: {said.Result}");
        }

        return (process.ExitCode, said.Result);
    }

    /// <summary>A path no ffmpeg is at, which is what pointing --ffmpeg at nothing looks like.</summary>
    private static string Missing => Path.Combine(Path.GetTempPath(), $"no-ffmpeg-{Guid.NewGuid():N}");

    [Fact]
    public void A_path_that_cannot_be_written_is_a_failure_rather_than_a_throw()
    {
        var nowhere = new FileInfo(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "out.png"));

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Preset("Plasma"), new RenderOptions(nowhere, 64, 36), e));

        code.ShouldBe(Exit.Failed);
        error.ShouldNotBeEmpty();
    }

    /// <summary>The same patch at the same moment is the same bytes on the processor.</summary>
    [Fact]
    public void The_same_still_twice_is_the_same_file()
    {
        using var directory = new Scratch();
        var first = directory.File("first.png");
        var second = directory.File("second.png");

        foreach (var file in new[] { first, second })
        {
            RenderCommand.Run(
                    Preset("Nebula"),
                    new RenderOptions(file, 96, 54, At: 1.75d, Backend: PictureBackend.Processor),
                    TextWriter.Null,
                    cancellation: TestContext.Current.CancellationToken)
                .ShouldBe(Exit.Ok);
        }

        File.ReadAllBytes(first.FullName).ShouldBe(File.ReadAllBytes(second.FullName));
    }

    /// <summary>A still of a feedback loop carries the trails the frames before it drew, as a clip's frame at that second does.</summary>
    [Fact]
    public void A_still_of_a_feedback_loop_is_drawn_through_the_frames_before_it()
    {
        const int width = 64, height = 36, fps = 30;
        const double at = 1d;

        using var directory = new Scratch();
        var still = directory.File("still.png");
        var drawn = directory.File("drawn.png");

        RenderCommand.Run(
                Preset("Trails"),
                new RenderOptions(still, width, height, At: at, Fps: fps, Backend: PictureBackend.Processor, Smoothing: Smoothing.Off),
                TextWriter.Null,
                cancellation: TestContext.Current.CancellationToken)
            .ShouldBe(Exit.Ok);

        var program = Preset("Trails").CompileForVideo(NodeCatalog.BuiltIn).Program;
        var frames = new SynthRenderer();
        var pixels = new byte[width * 4 * height];

        StillFrame.Remembers(program).ShouldBeTrue();
        for (var frame = 0; frame < at * fps; frame++) frames.Render(program, frame / (double)fps, width, height, pixels, width * 4);
        frames.Render(program, at, width, height, pixels, width * 4);
        PngWriter.WriteBgra(drawn.FullName, pixels, width, height, width * 4);

        File.ReadAllBytes(still.FullName).ShouldBe(File.ReadAllBytes(drawn.FullName));
    }

    /// <summary>A render smooths at four samples a pixel unless asked otherwise: the still drawn twice as large, averaged in fours.</summary>
    [Fact]
    public void A_still_is_drawn_twice_as_large_and_averaged_down()
    {
        const int width = 64, height = 36;

        using var directory = new Scratch();
        var still = directory.File("still.png");
        var drawn = directory.File("drawn.png");

        RenderCommand.Run(
                Preset("Nebula"),
                new RenderOptions(still, width, height, At: 2d, Backend: PictureBackend.Processor),
                TextWriter.Null,
                cancellation: TestContext.Current.CancellationToken)
            .ShouldBe(Exit.Ok);

        var program = Preset("Nebula").CompileForVideo(NodeCatalog.BuiltIn).Program;
        var large = new byte[width * 8 * height * 2];
        var pixels = new byte[width * 4 * height];

        StillFrame.Draw(new SynthRenderer(), program, 2d, MovieRenderer.DefaultFrameRate, width * 2, height * 2, large, width * 8);
        SmoothedFrames.Halve(large, width * 8, width, height, pixels, width * 4);
        PngWriter.WriteBgra(drawn.FullName, pixels, width, height, width * 4);

        File.ReadAllBytes(still.FullName).ShouldBe(File.ReadAllBytes(drawn.FullName));
    }

    /// <summary>A render on the processor runs compiled, and the interpreter is the reference it has to match.</summary>
    [Theory]
    [InlineData("Nebula", ".png")]
    [InlineData("Drone", ".wav")]
    [InlineData("Drone", ".avi")]
    public void A_compiled_render_is_the_same_file_as_an_interpreted_one(string preset, string extension)
    {
        using var directory = new Scratch();
        var compiled = directory.File($"compiled{extension}");
        var interpreted = directory.File($"interpreted{extension}");

        foreach (var (file, off) in new[] { (compiled, false), (interpreted, true) })
        {
            var (code, _, error) = Run((_, e) => RenderCommand.Run(
                Preset(preset),
                new RenderOptions(
                    file, 96, 54, At: 1.75d, Seconds: 0.5d, Fps: 8d, Interpreted: off, Backend: PictureBackend.Processor),
                e,
                cancellation: TestContext.Current.CancellationToken));

            code.ShouldBe(Exit.Ok);
            error.ShouldNotContain("interpreted");
        }

        File.ReadAllBytes(compiled.FullName).ShouldBe(File.ReadAllBytes(interpreted.FullName));
    }

    [Fact]
    public void A_render_asked_for_on_the_GPU_is_drawn_there_or_refused()
    {
        using var directory = new Scratch();
        var file = directory.File("out.png");

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Preset("Plasma"),
            new RenderOptions(file, 64, 36, At: 1d, Backend: PictureBackend.Gpu),
            e,
            cancellation: TestContext.Current.CancellationToken));

        // Never quietly on the processor: either the GPU drew it, or nothing was written.
        if (code == Exit.Ok)
        {
            error.ShouldBeEmpty();
            file.Exists.ShouldBeTrue();
        }
        else
        {
            code.ShouldBe(Exit.Failed);
            error.ShouldContain("--gpu");
            file.Exists.ShouldBeFalse();
        }
    }

    [Fact]
    public void The_GPU_and_the_interpreter_together_are_refused()
    {
        using var directory = new Scratch();
        var still = directory.File("out.png");

        var (code, _, error) = Run((_, e) => RenderCommand.Run(
            Preset("Plasma"),
            new RenderOptions(still, 64, 36, Interpreted: true, Backend: PictureBackend.Gpu),
            e,
            cancellation: TestContext.Current.CancellationToken));

        code.ShouldBe(Exit.Failed);
        error.ShouldContain("--interpreted");
    }

    /// <summary>A shipped preset is rendered by its name, with no file to have saved first.</summary>
    [Fact]
    public void A_preset_is_rendered_by_its_name()
    {
        using var directory = new Scratch();
        var file = directory.File("out.png");

        var code = Program.Run(
            ["render", "--preset", "plasma", "--out", file.FullName, "--size", "64x36"],
            new PluginRegistry(() => PluginCatalog.Empty, "nowhere", null),
            new InvocationConfiguration { Output = TextWriter.Null, Error = TextWriter.Null });

        code.ShouldBe(Exit.Ok);
        file.Refresh();
        file.Exists.ShouldBeTrue();
        file.Length.ShouldBeGreaterThan(0);
    }

    [Theory]
    [InlineData(new[] { "render", "--presets" }, Exit.Ok, "Whole band")]
    [InlineData(new[] { "render", "--preset", "Nonesuch", "--out", "out.png" }, Exit.Failed, "no preset is called 'Nonesuch'")]
    [InlineData(new[] { "render", "--out", "out.png" }, Exit.Failed, "say what to render")]
    [InlineData(new[] { "render", "plasma.fbk", "--preset", "Plasma", "--out", "out.png" }, Exit.Failed, "say what to render")]
    [InlineData(new[] { "render", "--preset", "Plasma" }, Exit.Failed, "--out says where to write it")]
    public void A_render_is_refused_short_of_a_patch_or_a_preset(string[] args, int exit, string said)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = Program.Run(
            args,
            new PluginRegistry(() => PluginCatalog.Empty, "nowhere", null),
            new InvocationConfiguration { Output = output, Error = error });

        code.ShouldBe(exit, error.ToString());
        (output.ToString() + error).ShouldContain(said);
    }

    // --- print ---------------------------------------------------------------

    /// <summary>
    /// The claim the language rests on, made about one patch rather than about
    /// the presets — which is the whole of what the verb adds to a build.
    /// </summary>
    [Fact]
    public void A_printing_reads_back_as_the_same_instrument()
    {
        var (code, output, _) = Run((o, e) => PrintCommand.Run(
            Preset("Whole band"), new FileInfo("band.fbk"), null, check: true, o, e));

        code.ShouldBe(Exit.Ok);
        output.ShouldContain("the same instrument");
    }

    /// <summary>
    /// A module with no definition has no socket names to write a call from, so
    /// the printer leaves it out — and a printing quietly short of a module is
    /// the one thing this must not hand back as though it were whole. Said, and
    /// written anyway, exactly as pack writes a bundle short of a file.
    /// </summary>
    [Fact]
    public void A_module_nothing_defines_is_reported_and_the_printing_says_so()
    {
        var (code, output, error) = Run((o, e) => PrintCommand.Run(
            Broken(), new FileInfo("broken.fbk"), null, check: false, o, e));

        code.ShouldBe(Exit.Problems);
        error.ShouldContain("osc.nonesuch");
        output.ShouldContain("out.color");
    }

    /// <summary>A shipped preset is printed by its name, with no file to have saved first.</summary>
    [Theory]
    [InlineData(new[] { "print", "--preset", "plasma" }, Exit.Ok, "out.color")]
    [InlineData(new[] { "print", "--presets" }, Exit.Ok, "Whole band")]
    [InlineData(new[] { "print", "--preset", "Nonesuch" }, Exit.Failed, "no preset is called 'Nonesuch'")]
    [InlineData(new[] { "print" }, Exit.Failed, "say what to print")]
    [InlineData(new[] { "print", "plasma.fbk", "--preset", "Plasma" }, Exit.Failed, "say what to print")]
    public void A_preset_is_printed_by_its_name(string[] args, int exit, string said)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = Program.Run(
            args,
            new PluginRegistry(() => PluginCatalog.Empty, "nowhere", null),
            new InvocationConfiguration { Output = output, Error = error });

        code.ShouldBe(exit, error.ToString());
        (output.ToString() + error).ShouldContain(said);
    }

    /// <summary>A shipped preset is described by its name, with no file to have saved first.</summary>
    [Theory]
    [InlineData(new[] { "info", "--preset", "plasma" }, Exit.Ok, "Plasma")]
    [InlineData(new[] { "info", "--preset", "plasma", "--json" }, Exit.Ok, "\"patch\": \"Plasma\"")]
    [InlineData(new[] { "info", "--presets" }, Exit.Ok, "Whole band")]
    [InlineData(new[] { "info", "--preset", "Nonesuch" }, Exit.Failed, "no preset is called 'Nonesuch'")]
    [InlineData(new[] { "info" }, Exit.Failed, "say what to describe")]
    [InlineData(new[] { "info", "plasma.fbk", "--preset", "Plasma" }, Exit.Failed, "say what to describe")]
    public void A_preset_is_described_by_its_name(string[] args, int exit, string said)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        var code = Program.Run(
            args,
            new PluginRegistry(() => PluginCatalog.Empty, "nowhere", null),
            new InvocationConfiguration { Output = output, Error = error });

        code.ShouldBe(exit, error.ToString());
        (output.ToString() + error).ShouldContain(said);
    }

    /// <summary>A preset that will not build, short of a plugin, is said and not thrown.</summary>
    [Fact]
    public void A_preset_that_will_not_build_is_said_rather_than_thrown()
    {
        var broken = new PatchPreset("Broken", _ => throw new InvalidOperationException("no module 'osc.nonesuch'"));
        var catalog = new PluginCatalog([], [], NodeCatalog.BuiltIn, [broken], []);
        var error = new StringWriter();

        var code = Program.Run(
            ["print", "--preset", "Broken"],
            new PluginRegistry(() => catalog, "nowhere", null),
            new InvocationConfiguration { Output = TextWriter.Null, Error = error });

        code.ShouldBe(Exit.Failed);
        error.ToString().ShouldContain("the 'Broken' preset would not build: no module 'osc.nonesuch'");
    }

    /// <summary>Standard output where no file was named, so a printing can be piped.</summary>
    [Fact]
    public void With_no_file_named_the_patch_goes_to_standard_output()
    {
        var (code, output, error) = Run((o, e) => PrintCommand.Run(
            Preset("Plasma"), new FileInfo("plasma.fbk"), null, check: false, o, e));

        code.ShouldBe(Exit.Ok);
        error.ShouldBeEmpty();
        output.ShouldContain("out.color");
    }

    /// <summary>
    /// And nothing else in it. A printing that is piped somewhere must be a
    /// patch and not a patch with a sentence about itself on top.
    /// </summary>
    [Fact]
    public void What_is_written_to_a_file_is_what_would_have_been_piped()
    {
        using var directory = new Scratch();
        var file = directory.File("plasma.fbks");

        var piped = Run((o, e) => PrintCommand.Run(
            Preset("Plasma"), new FileInfo("plasma.fbk"), null, check: false, o, e));

        var written = Run((o, e) => PrintCommand.Run(
            Preset("Plasma"), new FileInfo("plasma.fbk"), file, check: false, o, e));

        written.Code.ShouldBe(Exit.Ok);
        written.Out.ShouldBeEmpty();
        File.ReadAllText(file.FullName).ShouldBe(piped.Out);
    }

    /// <summary>
    /// Comments and groups do not survive a printing, so the one path this must
    /// not write to is the one it was read from.
    /// </summary>
    [Fact]
    public void The_file_being_read_is_not_written_over()
    {
        using var directory = new Scratch();
        var file = directory.File("plasma.fbks");

        File.WriteAllText(file.FullName, "// mine\nx |> out.color\n");

        var (code, _, error) = Run((o, e) => PrintCommand.Run(
            Preset("Plasma"), file, file, check: false, o, e));

        code.ShouldBe(Exit.Failed);
        error.ShouldContain("the file being read");
        File.ReadAllText(file.FullName).ShouldContain("// mine");
    }

    // --- compare -------------------------------------------------------------

    /// <summary>A picture and a sound, so either half can be turned on its own.</summary>
    private const string Hello = """
        let slowly = t * 0.2
        let signal = y |> sine(freq: 1.1, phase: slowly)
        x |> sine(freq: 0.9, phase: slowly)
          |> add(a: _, signal)
          |> remap(-2..2, 0..1)
          |> hsv(hue: _, saturation: 0.85, value: 1)
          |> out.color
        t |> sine(freq: 220) |> out.left
        """;

    private static Opened Written(string source)
    {
        var built = Engine.Language.PatchLanguage.Build(source);
        built.Ok.ShouldBeTrue(built.Report);

        return new Opened(built.Patch, new SampleLibrary(), new ImageLibrary());
    }

    private static (int Code, string Out, string Error) Compare(Opened was, Opened now, bool json = false) =>
        Run((o, e) => CompareCommand.Run(was, "was.fbks", now, "now.fbks", new CompareOptions(0.5, 64, 36, Json: json), o, e));

    /// <summary>
    /// A patch and its printing read back, which share no ids and not always a
    /// register, and still play the same samples and draw the same pixels.
    /// </summary>
    [Fact]
    public void A_patch_and_its_printing_are_the_same_instrument()
    {
        var patch = Preset("Whole band");
        var printed = Engine.Language.PatchLanguage.Build(Engine.Language.PatchPrinter.Print(patch)).Patch;

        var (code, output, _) = Compare(
            new Opened(patch, new SampleLibrary(), new ImageLibrary()),
            new Opened(printed, new SampleLibrary(), new ImageLibrary()));

        code.ShouldBe(Exit.Ok);
        output.ShouldContain("are the same instrument");
    }

    /// <summary>No time at all, or less than a frame of it, compares nothing, which is not two patches being the same.</summary>
    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0.008d)]
    public void A_length_that_compares_nothing_is_refused(double seconds)
    {
        var (code, output, error) = Run((o, e) => CompareCommand.Run(
            Written(Hello), "was.fbks", Written(Hello.Replace("freq: 220", "freq: 221", StringComparison.Ordinal)), "now.fbks",
            new CompareOptions(seconds, 64, 36), o, e, TestContext.Current.CancellationToken));

        code.ShouldBe(Exit.Failed);
        error.ShouldContain("--seconds");
        output.ShouldBeEmpty();
    }

    /// <summary>Only the half that was turned parts, and a script can read which.</summary>
    [Fact]
    public void A_turned_pitch_parts_the_sound_and_leaves_the_picture()
    {
        var (code, output, _) = Compare(
            Written(Hello), Written(Hello.Replace("freq: 220", "freq: 221", StringComparison.Ordinal)), json: true);

        code.ShouldBe(Exit.Problems);

        using var document = JsonDocument.Parse(output);
        document.RootElement.GetProperty("same").GetBoolean().ShouldBeFalse();
        document.RootElement.GetProperty("sound").GetProperty("channel").GetString().ShouldBe("left");
        document.RootElement.TryGetProperty("picture", out _).ShouldBeFalse();
    }

    [Fact]
    public void A_turned_color_parts_the_picture_and_leaves_the_sound()
    {
        var (code, output, _) = Compare(
            Written(Hello), Written(Hello.Replace("saturation: 0.85", "saturation: 0.8", StringComparison.Ordinal)));

        code.ShouldBe(Exit.Problems);
        output.ShouldContain("picture  parts at 0.000 s in frame 0");
        output.ShouldNotContain("sound    parts");
    }

    /// <summary>A stand-in plays, so two broken patches could agree about nothing real.</summary>
    [Fact]
    public void A_patch_with_errors_is_not_compared()
    {
        var broken = new Opened(Broken(), new SampleLibrary(), new ImageLibrary());

        var (code, output, error) = Compare(broken, broken);

        code.ShouldBe(Exit.Problems);
        output.ShouldBeEmpty();
        error.ShouldContain("refusing to compare");
    }

    // --- modules -------------------------------------------------------------

    /// <summary>
    /// The question a patch short of a plugin raises and nothing else answers.
    /// Every module comes out under whoever defines it, engine or plugin.
    /// </summary>
    [Fact]
    public void Every_module_is_listed_under_the_provider_that_defines_it()
    {
        var thing = new NodeDef("test.thing", "Thing", ModuleCategories.Sources, [], [], (_, _) => []);
        var catalog = NodeCatalog.BuiltIn.With(new ModuleProvider("test", "Test"), [thing]).Catalog;

        var (code, output, _) = Run((o, _) => ModulesCommand.Run(catalog, true, o));

        code.ShouldBe(Exit.Ok);

        using var document = JsonDocument.Parse(output);
        var modules = document.RootElement.GetProperty("modules").EnumerateArray().ToArray();

        Provider("test.thing").ShouldBe("test");
        Provider(OutputModule.TypeId).ShouldBe(NodeCatalog.BuiltInProvider.Id);

        document.RootElement.GetProperty("providers").EnumerateArray()
            .Select(provider => provider.GetProperty("id").GetString())
            .ShouldContain("test");

        string? Provider(string typeId) => modules
            .Single(module => module.GetProperty("typeId").GetString() == typeId)
            .GetProperty("provider")
            .GetString();
    }

    /// <summary>A socket's name is what somebody is looking for, so the document carries it.</summary>
    [Fact]
    public void A_module_brings_its_socket_names_with_it()
    {
        var (_, output, _) = Run((o, _) => ModulesCommand.Run(NodeCatalog.BuiltIn, true, o));

        using var document = JsonDocument.Parse(output);

        document.RootElement.GetProperty("modules").EnumerateArray()
            .Single(module => module.GetProperty("typeId").GetString() == OutputModule.TypeId)
            .GetProperty("inputs")
            .EnumerateArray()
            .Select(port => port.GetString())
            .ShouldContain("color");
    }

    /// <summary>Whatever the document lists, the prose lists — it is one catalog.</summary>
    [Fact]
    public void The_prose_and_the_json_say_the_same_modules()
    {
        var prose = Run((o, _) => ModulesCommand.Run(NodeCatalog.BuiltIn, false, o));
        var json = Run((o, _) => ModulesCommand.Run(NodeCatalog.BuiltIn, true, o));

        using var document = JsonDocument.Parse(json.Out);

        var listed = document.RootElement.GetProperty("modules").EnumerateArray()
            .Select(module => module.GetProperty("typeId").GetString()!)
            .ToArray();

        listed.Length.ShouldBe(NodeCatalog.BuiltIn.All.Count);

        foreach (var typeId in listed) prose.Out.ShouldContain(typeId);
    }

    /// <summary>
    /// What somebody writing a patch by hand needs and the list does not carry:
    /// where each socket sits unwired, how far it turns, and in the unit its
    /// knob is read in.
    /// </summary>
    [Fact]
    public void One_module_is_described_socket_by_socket()
    {
        var (code, output, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, "env.adsr", false, o, e));

        code.ShouldBe(Exit.Ok);
        output.ShouldContain("ADSR  env.adsr");
        output.ShouldContain("sound only");
        output.ShouldContain(NodeCatalog.BuiltIn.Require("env.adsr").Description);
        output.ShouldMatch(@"attack\s+10 ms\s+100 µs to 31\.62 s");
    }

    /// <summary>An input something drives already says what it reads, not a number the text would refuse.</summary>
    [Fact]
    public void A_described_module_says_what_a_normalled_input_reads()
    {
        var (_, prose, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, OutputModule.TypeId, false, o, e));
        var (_, json, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, OutputModule.TypeId, true, o, e));

        prose.ShouldMatch(@"right\s+reads left\s");

        using var document = JsonDocument.Parse(json);

        var reads = document.RootElement.GetProperty("inputs").EnumerateArray()
            .ToDictionary(port => port.GetProperty("name").GetString()!, port => port.TryGetProperty("reads", out var said) ? said.GetString() : null);

        reads["right"].ShouldBe("left");
        reads["left"].ShouldBeNull();
        reads["volume"].ShouldBeNull();
    }

    /// <summary>A knob that turns in decades gives its knee, so a script can sweep it as the editor does; an even one gives none.</summary>
    [Fact]
    public void A_described_module_says_where_a_knob_turns_in_decades()
    {
        var sine = NodeCatalog.BuiltIn.Require("osc.sine");
        var (_, json, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, sine.TypeId, true, o, e));

        using var document = JsonDocument.Parse(json);

        var knees = document.RootElement.GetProperty("inputs").EnumerateArray()
            .ToDictionary(port => port.GetProperty("name").GetString()!, port => port.TryGetProperty("knee", out var knee) && knee.ValueKind == JsonValueKind.Number ? knee.GetSingle() : (float?)null);

        foreach (var port in sine.Inputs.Where(p => p.Ranged))
            knees[port.Name].ShouldBe(port.Knee > 0f ? port.Knee : null);
        knees.Values.ShouldContain(k => k > 0f);
    }

    /// <summary>Each socket's help is under its row, and in the JSON beside it, outputs included.</summary>
    [Fact]
    public void A_described_module_says_what_each_socket_is_for()
    {
        var filter = NodeCatalog.BuiltIn.Require(FilterModule.TypeId);

        var (_, prose, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, filter.TypeId, false, o, e));
        var (_, json, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, filter.TypeId, true, o, e));

        using var document = JsonDocument.Parse(json);

        var helped = document.RootElement.GetProperty("inputs").EnumerateArray()
            .Concat(document.RootElement.GetProperty("outputs").EnumerateArray())
            .ToDictionary(port => port.GetProperty("name").GetString()!, port => port.GetProperty("help").GetString());

        foreach (var (port, _) in filter.Inputs.Select(p => (p, true)).Concat(filter.Outputs.Select(p => (p, false))))
        {
            var help = port.Help;

            helped[port.Name].ShouldBe(help);
            if (help.Length > 0) prose.ShouldContain(help);
        }
    }

    /// <summary>What each setting on the node is for is under the one it belongs to, and in the JSON beside it.</summary>
    [Fact]
    public void A_described_module_says_what_each_setting_is_for()
    {
        var formula = NodeCatalog.BuiltIn.Require(MathModules.ExpressionTypeId).Extras.Single().Fields.Single();

        var (_, prose, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, MathModules.ExpressionTypeId, false, o, e));
        var (_, json, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, MathModules.ExpressionTypeId, true, o, e));

        using var document = JsonDocument.Parse(json);

        formula.Help.ShouldNotBeEmpty();
        prose.ShouldContain($"{formula.Key}: {formula.Help}");
        document.RootElement.GetProperty("carries")[0].GetProperty("help").GetProperty(formula.Key).GetString().ShouldBe(formula.Help);
    }

    /// <summary>The palette's name finds a module as well as its type id, whichever case it is typed in.</summary>
    [Fact]
    public void A_module_is_found_by_its_name_as_well_as_its_type_id()
    {
        var byName = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, "sine", true, o, e));
        var byId = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, "osc.sine", true, o, e));

        byName.Code.ShouldBe(Exit.Ok);
        byName.Out.ShouldBe(byId.Out);
    }

    /// <summary>A module this build lacks fails the shell and names the ones it might have meant.</summary>
    [Fact]
    public void A_module_nothing_defines_fails_and_offers_the_nearest()
    {
        var (code, output, error) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, "osc.sin", false, o, e));

        code.ShouldBe(Exit.Failed);
        output.ShouldBeEmpty();
        error.ShouldContain("osc.sine");
    }

    /// <summary>What a module carries besides its sockets is half of a Sequencer, so it is said.</summary>
    [Fact]
    public void A_module_says_what_it_carries_besides_its_sockets()
    {
        var (_, output, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, "seq.values", true, o, e));

        using var document = JsonDocument.Parse(output);

        document.RootElement.GetProperty("carries").EnumerateArray()
            .Select(extra => extra.GetProperty("key").GetString())
            .ShouldContain("notes");
    }

    /// <summary>
    /// The sockets the description marks as piped are the ones the language wires
    /// a bare <c>|&gt;</c> into, for every module, and a module with none marked
    /// refuses a bare pipe rather than guessing.
    /// </summary>
    [Fact]
    public void The_piped_socket_is_where_the_language_lands_a_pipe()
    {
        var wrong = new List<string>();

        foreach (var def in NodeCatalog.BuiltIn.All.Where(def => def.Inputs.Count > 0 && def.TypeId != OutputModule.TypeId))
        {
            var (_, output, _) = Run((o, e) => ModulesCommand.Describe(NodeCatalog.BuiltIn, def.TypeId, true, o, e));

            using var document = JsonDocument.Parse(output);
            var marked = document.RootElement.GetProperty("piped").EnumerateArray().Select(p => p.GetString()).ToArray();

            // A position, so a module that takes one has something to take.
            var load = Engine.Language.PatchLanguage.Build(
                $"let source = space.rotate()\nlet stage = source |> {def.TypeId}()",
                NodeCatalog.BuiltIn);

            if (marked.Length == 0)
            {
                if (!load.Report.Contains("say where the pipe lands")) wrong.Add($"{def.TypeId}: marked nothing, and was not refused");
                continue;
            }

            var source = load.Patch.Nodes.First(node => node.TypeId == "space.rotate").Id;

            // A small Maths module is folded into an Expression, so there is no node left to land on.
            if (load.Patch.Nodes.LastOrDefault(node => node.TypeId == def.TypeId)?.Id is not { } stage) continue;

            var landed = load.Patch.Connections
                .Where(wire => wire.SourceNode == source && wire.TargetNode == stage)
                .OrderBy(wire => wire.TargetPort)
                .Select(wire => def.Inputs[wire.TargetPort].Name)
                .ToArray();

            if (!landed.SequenceEqual(marked))
                wrong.Add($"{def.TypeId}: marked {string.Join(",", marked)}, landed {string.Join(",", landed)} {load.Report}");
        }

        wrong.ShouldBeEmpty();
    }

    // --- pack ----------------------------------------------------------------

    /// <summary>A shipped preset is packed and checked by its name, with no file to have saved first.</summary>
    [Theory]
    [InlineData(new[] { "pack", "--preset", "plasma", "--out", "{0}" }, Exit.Ok, "carried  0 files")]
    [InlineData(new[] { "pack", "--preset", "plasma", "--out", "{0}", "--json" }, Exit.Ok, "\"whole\": true")]
    [InlineData(new[] { "pack", "--presets", "--json" }, Exit.Ok, "\"Whole band\"")]
    [InlineData(new[] { "pack", "--preset", "Nonesuch", "--out", "{0}" }, Exit.Failed, "    Whole band")]
    [InlineData(new[] { "pack", "--out", "{0}" }, Exit.Failed, "say what to pack")]
    [InlineData(new[] { "pack", "--preset", "Plasma" }, Exit.Failed, "--out says where to write the bundle")]
    [InlineData(new[] { "check", "--preset", "plasma" }, Exit.Ok, "Plasma")]
    [InlineData(new[] { "check", "--preset", "plasma", "--json" }, Exit.Ok, "Plasma")]
    [InlineData(new[] { "check", "--presets" }, Exit.Ok, "Whole band")]
    [InlineData(new[] { "check", "--preset", "Nonesuch" }, Exit.Failed, "no preset is called 'Nonesuch'")]
    [InlineData(new[] { "check" }, Exit.Failed, "say what to check")]
    public void A_preset_is_packed_and_checked_by_its_name(string[] args, int exit, string said)
    {
        using var scratch = new Scratch();
        var packed = scratch.File("preset.fbkb").FullName;

        var output = new StringWriter();
        var error = new StringWriter();

        var code = Program.Run(
            [.. args.Select(arg => string.Format(System.Globalization.CultureInfo.InvariantCulture, arg, packed))],
            new PluginRegistry(() => PluginCatalog.Empty, "nowhere", null),
            new InvocationConfiguration { Output = output, Error = error });

        code.ShouldBe(exit, error.ToString());
        (output.ToString() + error).ShouldContain(said);
    }

    /// <summary>
    /// The whole case for a bundle, end to end: a patch and its picture packed
    /// into one file, and that file rendered somewhere the picture has never
    /// been. Nothing is unpacked on the way — a build server holding one file
    /// writes one frame.
    /// </summary>
    [Fact]
    public void A_bundle_renders_where_none_of_its_files_are()
    {
        using var made = new Scratch();
        using var elsewhere = new Scratch();

        var picture = made.File("moon.png");
        WritePicture(picture);

        var patch = Preset("Plasma");
        var shown = NodeInstance.Create(NodeCatalog.BuiltIn.Require(SourceModules.PictureTypeId), 0, 0);

        PictureExtra.Set(shown, "moon.png");
        patch.Nodes.Add(shown);
        patch.Connect(shown.Id, 0, patch.Output.Id, OutputModule.ColorPort);

        var file = made.File("shown.fbk");
        File.WriteAllText(file.FullName, PatchIO.ToJson(patch, NodeCatalog.BuiltIn));

        var bundle = elsewhere.File("shown.fbkb");

        var (code, output, _) = Run((o, e) => PackCommand.Run(file, bundle, e, o));

        code.ShouldBe(Exit.Ok);
        output.ShouldContain("moon.png");
        bundle.Refresh();
        bundle.Exists.ShouldBeTrue();

        // Nothing beside it but itself, which is the case a loose patch fails.
        Directory.GetFiles(bundle.DirectoryName!).ShouldHaveSingleItem();

        var frame = elsewhere.File("out.png");

        Run((_, e) => RenderCommand.Run(
                Patches.Open(bundle, e)!.Value.Patch,
                new RenderOptions(frame, 32, 18, 0d, 1d, 30d, 80),
                e,
                null,
                Patches.Open(bundle, e)!.Value.Samples,
                Patches.Open(bundle, e)!.Value.Pictures))
            .Code.ShouldBe(Exit.Ok);

        frame.Refresh();
        frame.Exists.ShouldBeTrue();

        // The picture is a flat red, so the middle of the frame it drew is red —
        // which says the bytes went in, came out and were decoded, rather than
        // merely that a file appeared.
        //
        // The middle rather than a corner, because a square picture on a wide
        // frame is placed at its own shape and the corners are the black beside
        // it. That is the module's rule, not a shortcoming of the bundle.
        var drawn = PngReader.Read(frame.FullName, out _).ShouldNotBeNull();
        var center = (drawn.Height / 2 * drawn.Width + drawn.Width / 2) * 3;

        drawn.Pixels[center].ShouldBe(1f, 0.02f);
        drawn.Pixels[center + 1].ShouldBe(0f, 0.02f);

        // And a corner is the black beside it, which is the same rule said the
        // other way round.
        drawn.Pixels[0].ShouldBe(0f, 0.02f);
    }

    /// <summary>
    /// A file that has gone is said and the bundle is still written, which is the
    /// same call check makes: the patch opens, compiles and draws without it, so
    /// what is refused is the claim to be self-contained rather than the file.
    /// </summary>
    [Fact]
    public void A_bundle_missing_a_file_is_written_and_reported()
    {
        using var scratch = new Scratch();

        var patch = Preset("Plasma");
        var shown = NodeInstance.Create(NodeCatalog.BuiltIn.Require(SourceModules.PictureTypeId), 0, 0);

        PictureExtra.Set(shown, "gone.png");
        patch.Nodes.Add(shown);
        patch.Connect(shown.Id, 0, patch.Output.Id, OutputModule.ColorPort);

        var file = scratch.File("shown.fbk");
        File.WriteAllText(file.FullName, PatchIO.ToJson(patch, NodeCatalog.BuiltIn));

        var bundle = scratch.File("shown.fbkb");
        var (code, _, error) = Run((o, e) => PackCommand.Run(file, bundle, e, o));

        code.ShouldBe(Exit.Problems);
        error.ShouldContain("gone.png");

        bundle.Refresh();
        bundle.Exists.ShouldBeTrue();
    }

    /// <summary>
    /// The two output modes agree about what was carried and what was not, the
    /// way check's two do about how bad a patch is.
    /// </summary>
    [Fact]
    public void The_json_and_the_prose_agree_about_what_a_bundle_holds()
    {
        using var scratch = new Scratch();

        var picture = scratch.File("moon.png");
        WritePicture(picture);

        var patch = Preset("Plasma");
        var shown = NodeInstance.Create(NodeCatalog.BuiltIn.Require(SourceModules.PictureTypeId), 0, 0);

        PictureExtra.Set(shown, "moon.png");
        patch.Nodes.Add(shown);
        patch.Connect(shown.Id, 0, patch.Output.Id, OutputModule.ColorPort);

        var file = scratch.File("shown.fbk");
        File.WriteAllText(file.FullName, PatchIO.ToJson(patch, NodeCatalog.BuiltIn));

        var proseFile = scratch.File("prose.fbkb");
        var jsonFile = scratch.File("json.fbkb");

        var prose = Run((o, e) => PackCommand.Run(file, proseFile, e, o));
        var json = Run((o, e) => PackCommand.Run(file, jsonFile, e, o, json: true));

        json.Code.ShouldBe(prose.Code);

        using var document = JsonDocument.Parse(json.Out);

        document.RootElement.GetProperty("whole").GetBoolean().ShouldBeTrue();
        document.RootElement.GetProperty("carried").EnumerateArray()
            .Select(carried => carried.GetString())
            .ShouldContain(carried => carried!.Contains("moon.png"));
    }

    /// <summary>A small red PNG, written the way the program writes every other one.</summary>
    private static void WritePicture(FileInfo file)
    {
        const int width = 4;
        const int height = 4;

        var stride = width * 4;
        var bgra = new byte[stride * height];

        for (var i = 0; i < width * height; i++)
        {
            bgra[i * 4 + 2] = 255;
            bgra[i * 4 + 3] = 255;
        }

        PngWriter.WriteBgra(file.FullName, bgra, width, height, stride);
    }

    // --- --size ---------------------------------------------------------------

    [Theory]
    [InlineData("1920x1080", 1920, 1080)]
    [InlineData("640X360", 640, 360)]
    [InlineData("8192x8192", 8192, 8192)]
    public void A_size_it_can_draw_is_read(string text, int width, int height) =>
        FrameSize.Of(text).ShouldBe((width, height));

    /// <summary>
    /// A frame is asked for as a number somebody typed, and every buffer behind
    /// it is that number times four. 27000x27000 overflows the multiplication, so
    /// the refusal is a sentence rather than an arithmetic exception with the
    /// output file's name in front of it.
    /// </summary>
    [Theory]
    [InlineData("0x0")]
    [InlineData("-4x-4")]
    [InlineData("1920")]
    [InlineData("wide x tall")]
    [InlineData("27000x27000")]
    [InlineData("100000x100000")]
    public void A_size_it_cannot_draw_is_refused(string text) => FrameSize.Of(text).ShouldBeNull();

    [Fact]
    public void A_frame_too_large_is_refused_for_being_too_large()
    {
        FrameSize.Refuse("27000x27000").ShouldContain("729,000,000 pixels");
        FrameSize.Refuse("nonsense").ShouldContain("WIDTHxHEIGHT");
    }

    /// <summary>A directory of its own per test, taken away afterwards.</summary>
    private sealed class Scratch : IDisposable
    {
        private readonly string path = Directory.CreateTempSubdirectory("flyback-cli").FullName;

        public FileInfo File(string name) => new(Path.Combine(path, name));

        public void Dispose() => Directory.Delete(path, recursive: true);
    }
}

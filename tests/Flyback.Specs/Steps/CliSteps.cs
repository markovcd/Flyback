using System.CommandLine;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Flyback.Cli.Common;
using Flyback.Core;
using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Flyback.Engine.Language;
using Flyback.Engine.Render;
using Flyback.Host;
using Flyback.Plugins.Hosting;
using Flyback.Specs.Support;
using Flyback.Tests;
using Reqnroll;
using Reqnroll.UnitTestProvider;
using Shouldly;
using PluginRegistry = Flyback.Cli.Plugins;

namespace Flyback.Specs.Steps;

/// <summary>
/// flyback-cli asked about patch files on disk, the way a script or an agent asks
/// it: by its arguments, answered by its exit code and what it writes.
/// </summary>
[Binding]
public sealed class CliSteps(PatchContext context, IUnitTestRuntimeProvider runtime) : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("flyback-cli-specs");

    private const string PackageName = "figures.fbkp";

    private const string Bundle = "preset.fbkb";

    private const string ShotName = "shot.png";

    private string? packed;

    /// <summary>The patch an oversampled render is compared against.</summary>
    private string? oversampled;

    private int code;
    private string said = string.Empty;
    private PackageSigner? signer;
    private PageServer? site;

    [Given("the patch is saved as {string}")]
    public void GivenSaved(string name) => File.WriteAllText(Path(name), PatchIO.ToJson(context.Patch));

    [Given("the text saved as {string}:")]
    public void GivenTextSaved(string name, string text) => File.WriteAllText(Path(name), text);

    /// <summary>A mono 16-bit WAV of a sine, a second long at the engine's rate.</summary>
    [Given("a {float} Hz tone saved as {string}")]
    public void GivenToneSaved(float hertz, string name) => SaveSound(name, LineInSteps.Tone(hertz, GlobalConstants.SampleRate, 1));

    [Given("{int} seconds of chords at {int} BPM, with no kick, saved as {string}")]
    public void GivenChordsSaved(int seconds, int bpm, string name) => SaveSound(name, ChordLoop.Play(bpm, seconds));

    [When("flyback-cli beats listens to {string}")]
    public void WhenBeatsListens(string name) => Run("beats", Path(name));

    [Then("it finds a beat at {int} BPM")]
    public void ThenFindsABeat(int bpm)
    {
        code.ShouldBe(Exit.Ok, said);
        said.ShouldContain("Found the beat");

        var heard = Regex.Matches(said, @"([\d.]+) bpm")[^1].Groups[1].Value;
        double.Parse(heard, CultureInfo.InvariantCulture).ShouldBe(bpm, 1);
    }

    [Then("the command says it hears no beat")]
    public void ThenNoBeat()
    {
        code.ShouldBe(Exit.Problems, said);
        said.ShouldContain("No beat heard.");
    }

    private void SaveSound(string name, float[] sound)
    {
        using var file = File.Create(Path(name));
        WavWriter.Write(file, sound, GlobalConstants.SampleRate, channels: 1);
    }

    /// <summary>A sine across and the same sine a quarter turn on up, at half full scale.</summary>
    [Given("a circle played as oscilloscope music onto a Beam, saved as {string}")]
    public void GivenCircleSaved(string name) =>
        File.WriteAllText(Path(name), """
            let left = sine(freq: 100, amp: 0.5)
            let right = sine(freq: 100, phase: 0.25, amp: 0.5)
            left |> out.left
            right |> out.right
            beam(x: left, y: right) |> out.color
            """);

    /// <summary>A saw at half scale, high enough that its harmonics fold back below the output rate differently at each factor.</summary>
    [Given("a saw bright enough to fold back, saved as {string}")]
    public void GivenSawSaved(string name)
    {
        oversampled = name;
        File.WriteAllText(Path(name), """
            saw(freq: 3321.7) * 0.5 |> out.left
            out.volume = 1
            """);
    }

    [Given("a {float} Hz tone that comes in at {float} seconds, saved as {string}")]
    public void GivenLateToneSaved(float hertz, float seconds, string name) =>
        File.WriteAllText(Path(name), $"""
            let gate = step(edge: {Number(seconds)}, in: time().t)
            sine(freq: {Number(hertz)}) * gate |> out.left
            out.volume = 1
            """);

    [Given("rings on the screen beside a {float} Hz sine called {string} that nothing is wired to, saved as {string}")]
    public void GivenLooseSineSaved(float hertz, string called, string name) =>
        File.WriteAllText(Path(name), $"""
            let {called} = sine(freq: {Number(hertz)})
            rings() |> out.color
            """);

    [Given("a {float} Hz sine saved as {string}")]
    public void GivenSineSaved(float hertz, string name) =>
        File.WriteAllText(Path(name), $"sine(freq: {Number(hertz)}) |> out.left");

    [Given("a patch that plays for {word}, saved as {string}")]
    public void GivenLengthSaved(string length, string name) =>
        File.WriteAllText(Path(name), $"length {length}\nsine(freq: 220) |> out.left");

    [Given("a patch that sets no length, saved as {string}")]
    public void GivenNoLengthSaved(string name) => GivenSineSaved(220, name);

    /// <summary>Black until a tenth of a second before, then up to white by <paramref name="seconds"/>.</summary>
    [Given("a picture that turns from black to white at {float} seconds, saved as {string}")]
    public void GivenDawnSaved(float seconds, string name) =>
        File.WriteAllText(Path(name), $"t |> smoothstep({Number(seconds - 0.1f)}, {Number(seconds)}) |> out.color");

    /// <summary>
    /// The shape played as oscilloscope music at 100 Hz onto a Beam. A drawing is fitted to the
    /// square and a model to the unit sphere, so a model's square face is a half-diagonal smaller.
    /// </summary>
    [Given("{string} traced onto a Beam at half its size, saved as {string}")]
    public void GivenTracedSaved(string shape, string name)
    {
        var amp = shape.EndsWith(".obj", StringComparison.OrdinalIgnoreCase) ? 0.7071f : 0.5f;

        File.WriteAllText(Path(name), $"""
            let shape = path("{shape}", freq: 100, amp: {Number(amp)})
            shape.x |> out.left
            shape.y |> out.right
            beam(x: shape.x, y: shape.y) |> out.color
            """);
    }

    [Given("a patch that traces {string}, saved as {string}")]
    public void GivenTraceSaved(string shape, string name) =>
        File.WriteAllText(Path(name), $"path(\"{shape}\") |> out.left");

    [When("flyback-cli draws a still of {string} at {float} second(s)")]
    public void WhenStill(string name, float seconds) => Still(Run, name, seconds);

    [When("flyback-cli, with the plugins, draws a still of {string} at {float} second(s)")]
    public void WhenStillWithPlugins(string name, float seconds) => Still(RunShipped, name, seconds);

    private void Still(Action<string[]> run, string name, float seconds)
    {
        run([
            "render", Path(name), "-o", Path(ShotName), "--size", "640x360", "--processor",
            "--at", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ]);

        code.ShouldBe(0, said);
    }

    [Then("the still is a ring half as wide as the picture is tall, dark inside and out")]
    public void ThenRing()
    {
        var still = Shot();

        // The brightest green across a few pixels either side of a radius, so a
        // line a pixel wide is found wherever it falls between pixel centers.
        double Green(double x, double y)
        {
            Span<double> rgb = stackalloc double[3];
            var most = 0d;

            for (var step = -4; step <= 4; step++)
            {
                var along = 1d + step * 0.01d;
                still.At(x * along, y * along, rgb);
                most = Math.Max(most, rgb[1]);
            }

            return most;
        }

        new[] { Green(0.5, 0), Green(0, 0.5), Green(-0.5, 0), Green(0, -0.5) }.ShouldAllBe(lit => lit > 0.3);

        Green(0.05, 0).ShouldBeLessThan(0.02);
        Green(0.9, 0).ShouldBeLessThan(0.02);
    }

    [Then("the still is lit round a square half as wide as the picture is tall, dark inside and out")]
    public void ThenSquare()
    {
        var still = Shot();

        // The brightest green a few pixels either side of each side's middle and corner.
        double Green(double x, double y)
        {
            Span<double> rgb = stackalloc double[3];
            var most = 0d;

            for (var step = -4; step <= 4; step++)
            {
                var along = 1d + step * 0.01d;
                still.At(x * along, y * along, rgb);
                most = Math.Max(most, rgb[1]);
            }

            return most;
        }

        new[] { Green(0.5, 0), Green(0, 0.5), Green(-0.5, 0), Green(0, -0.5), Green(0.5, 0.5), Green(-0.5, -0.5) }
            .ShouldAllBe(lit => lit > 0.3);

        Green(0.05, 0).ShouldBeLessThan(0.02);
        Green(0.25, 0.25).ShouldBeLessThan(0.02);
        Green(0.9, 0).ShouldBeLessThan(0.02);
    }

    /// <summary>
    /// A loop is a trace that goes out to an edge and back, so a line just inside
    /// that edge crosses it twice for every loop.
    /// </summary>
    [Then("the still has {int} loops along its top and {int} along its side")]
    public void ThenLoops(int across, int up)
    {
        var still = Shot();

        int Crossings(Func<double, (double X, double Y)> along)
        {
            Span<double> rgb = stackalloc double[3];
            var crossings = 0;
            var lit = false;

            for (var step = -99; step <= 99; step++)
            {
                var (x, y) = along(step / 100d);
                still.At(x, y, rgb);

                if (rgb[1] > 0.25 && !lit) crossings++;
                lit = rgb[1] > 0.25;
            }

            return crossings;
        }

        Crossings(t => (t, 0.8)).ShouldBe(across * 2, "crossings near the top");
        Crossings(t => (0.8, t)).ShouldBe(up * 2, "crossings near the side");
    }

    [Then("the still is an even gray of {float}")]
    public void ThenStillGray(float level) =>
        Shot().Pixels.ShouldAllBe(value => Math.Abs(value - level) < 0.03f);

    [Then("the still is black")]
    public void ThenStillBlack() => Shot().Pixels.ShouldAllBe(value => value == 0f);

    [Then("{string} plays a {float} Hz tone")]
    public void ThenPlaysATone(string written, float hertz)
    {
        var clip = WavReader.Read(Path(written), out var fault).ShouldNotBeNull(fault.ToString());

        LineInSteps.RisingCrossings([.. clip.Samples.Skip(200)], clip.SampleRate).ShouldBe(hertz, hertz * 0.02);
    }

    [Then("{string} is silent")]
    public void ThenIsSilent(string written) =>
        WavReader.Read(Path(written), out var fault).ShouldNotBeNull(fault.ToString()).Samples.ShouldAllBe(v => v == 0f);

    [Given("the editor's settings oversample the sound as they please")]
    public void GivenNoOversampleSetting() => File.WriteAllText(Path("settings.json"), "{}");

    [Given("the editor's settings oversample the sound {int} times")]
    public void GivenOversampleSetting(int factor) => new OutputSettings { Oversample = factor }.Save(Path("settings.json"));

    [Given("the editor's settings share the sound across {int} core(s)")]
    public void GivenCoresSetting(int cores) => new OutputSettings { SoundCores = cores }.Save(Path("settings.json"));

    [When("flyback-cli renders {string} as {string} for {float} seconds")]
    public void WhenRendered(string patch, string into, float seconds) => WhenRenderedWith(patch, into, seconds, "");

    [When("flyback-cli renders {string} as {string} for {float} seconds, {}")]
    public void WhenRenderedWith(string patch, string into, float seconds, string flags)
    {
        Run([
            "render", Path(patch), "-o", Path(into),
            "--seconds", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--settings", Path("settings.json"),
            .. flags.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Beside),
        ]);

        code.ShouldBe(0, said);
    }

    [When("flyback-cli renders the preset {string} as {string} for {float} seconds, {}")]
    public void WhenPresetRenderedWith(string name, string into, float seconds, string flags)
    {
        RunShipped([
            "render", "--preset", name, "-o", Path(into),
            "--seconds", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--settings", Path("settings.json"),
            .. flags.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Beside),
        ]);

        code.ShouldBe(0, said);
    }

    /// <summary>The file against the patch rendered here at <paramref name="factor"/>, and unlike it at every other factor.</summary>
    [Then("{string} is the patch's sound worked out at {int} times the output rate")]
    public void ThenWorkedOutAt(string written, int factor)
    {
        var heard = WavReader.Read(Path(written), out var fault).ShouldNotBeNull(fault.ToString()).Samples;
        var program = PatchLanguage.Build(File.ReadAllText(Path(oversampled.ShouldNotBeNull())), NodeCatalog.BuiltIn).Patch.CompileForAudio().Program;

        float Furthest(int at)
        {
            var stereo = new float[heard.Length * 2];
            new AudioRenderer(oversample: at).Render(program, stereo);

            return heard.Select((sample, i) => MathF.Abs(sample - (stereo[i * 2] + stereo[i * 2 + 1]) / 2)).Max();
        }

        Furthest(factor).ShouldBeLessThanOrEqualTo(2f / 32768f, "a step of 16 bits either way");

        foreach (var other in AudioRenderer.Oversamples.Where(other => other != factor))
            Furthest(other).ShouldBeGreaterThan(8f / 32768f, $"{other}× would have written the same file, so this proves nothing");
    }

    [Then("{string} and {string} hold the same samples")]
    public void ThenSameSamples(string one, string other)
    {
        var first = WavReader.Read(Path(one), out var fault).ShouldNotBeNull(fault.ToString()).Samples;
        var second = WavReader.Read(Path(other), out fault).ShouldNotBeNull(fault.ToString()).Samples;

        first.Length.ShouldBeGreaterThan(0);
        first.ShouldBe(second);
    }

    [When("flyback-cli checks {string}")]
    public void WhenChecked(string name) => Run("check", Path(name));

    [When("flyback-cli, with the plugins, checks {string}")]
    public void WhenCheckedWithPlugins(string name) => RunShipped("check", Path(name));

    [When("flyback-cli tutorial checks {string} against {string}")]
    public void WhenCheckedAgainstTutorial(string name, string tutorial) => Run("tutorial", tutorial, Path(name));

    [When("flyback-cli compares {string} with {string}")]
    public void WhenCompared(string first, string second) => Run("compare", Path(first), Path(second));

    [When("flyback-cli complete is asked about line {int}, column {int} of {string}")]
    public void WhenCompleted(int line, int column, string name) => Run("complete", Path(name), "--at", $"{line}:{column}");

    [When("flyback-cli hover is asked about line {int}, column {int} of {string}")]
    public void WhenHovered(int line, int column, string name) => Run("hover", Path(name), "--at", $"{line}:{column}");

    [Given("a plugin package signed by its author")]
    public void GivenPackage() => File.WriteAllBytes(Path(PackageName), Package());

    [Given("a plugin package changed after it was signed")]
    public void GivenChangedPackage()
    {
        using var memory = new MemoryStream();
        memory.Write(Package());

        using (var archive = new ZipArchive(memory, ZipArchiveMode.Update, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry("any/added.txt").Open());
            writer.Write("added after signing");
        }

        File.WriteAllBytes(Path(PackageName), memory.ToArray());
    }

    [When("flyback-cli measures {string}")]
    public void WhenMeasured(string name) => Run("measure", Path(name), "--seconds", "3", "--json");

    [Then("it says {string} swings from {int} to {int}, {int} times a second")]
    public void ThenSwings(string socket, int low, int high, int hz)
    {
        var dot = socket.LastIndexOf('.');
        var json = said[..said.LastIndexOf('}')] + "}";

        var sound = JsonNode.Parse(json)!["measurements"]!.AsArray()
            .Single(m => (string?)m!["module"] == socket[..dot] && (string?)m["socket"] == socket[(dot + 1)..])!["sound"]![0]!;

        ((double)sound["min"]!).ShouldBe(low, 1e-3);
        ((double)sound["max"]!).ShouldBe(high, 1e-3);
        ((double)sound["hz"]!).ShouldBe(hz, 0.01);
    }

    [When("flyback-cli checks the mix of {string}")]
    public void WhenMixChecked(string name) => Run("mix", Path(name), "--seconds", "2");

    [When("flyback-cli lists the levels of {string} around {string}")]
    public void WhenLevelsListed(string name, string module) => Run("levels", Path(name), "--of", module);

    [When("flyback-cli packs install {string} into the folder {string}")]
    public void WhenPackInstalled(string name, string packs) => Run("packs", "install", Path(name), "--folder", Path(packs));

    [Given("the preset site shares the pack:")]
    public void GivenSiteShares(string text)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var header = text.Split('\n', 2)[0].Split(' ');
        var listing = new JsonObject
        {
            ["items"] = new JsonArray(new JsonObject
            {
                ["id"] = "v1",
                ["pack"] = header[1],
                ["version"] = header[2],
                ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                ["file"] = "/api/v1/packs/v1/file",
                ["modules"] = new JsonArray(),
            }),
            ["total"] = 1,
            ["page"] = 1,
            ["pageSize"] = 24,
        };

        site ??= new PageServer();
        site.Answer("/api/v1/packs", "packs.json", System.Text.Encoding.UTF8.GetBytes(listing.ToJsonString()));
        site.Answer("/api/v1/packs/v1/file", "pack.fbks", bytes);
    }

    [When("flyback-cli packs search {string} on the preset site")]
    public void WhenPacksSearched(string words) => Run("packs", "search", words, "--server", Site.AbsoluteUri);

    [When("flyback-cli packs get {string} from the preset site into the folder {string}")]
    public void WhenPackGot(string pack, string packs) => Run("packs", "get", pack, "--server", Site.AbsoluteUri, "--folder", Path(packs));

    private Uri Site => (site ?? throw new InvalidOperationException("No pack is shared on the preset site.")).Root;

    [When("flyback-cli packs remove {string} from the folder {string}")]
    public void WhenPackRemoved(string pack, string packs) => Run("packs", "remove", pack, "--folder", Path(packs));

    [When("flyback-cli packs list the folder {string}")]
    public void WhenPacksListed(string packs) => Run("packs", "list", "--folder", Path(packs));

    [When("flyback-cli describes the preset {string}")]
    public void WhenDescribed(string name) => RunShipped("info", "--preset", name);

    [When("flyback-cli describes {string}")]
    public void WhenFileDescribed(string name) => Run("info", Path(name));

    [When("flyback-cli packs the preset {string}")]
    public void WhenPresetPacked(string name)
    {
        packed = name;
        RunShipped("pack", "--preset", name, "--out", Path(Bundle));
    }

    [When("flyback-cli saves the preset {string} as {string}")]
    public void WhenPresetSaved(string name, string into) => RunShipped("save", "--preset", name, "--out", Path(into));

    [Then("{string} opens as the preset {string}")]
    public void ThenOpensAsPreset(string saved, string name)
    {
        var preset = ShippedPlugins.Loaded.Presets.Single(p => p.Name == name).Build(ShippedPlugins.Loaded.Modules);
        var opened = PatchFile.Open(new FileInfo(Path(saved))).Patch.ShouldNotBeNull().Patch;

        opened.CompileForAudio(ShippedPlugins.Loaded.Modules).Program.Ops
            .ShouldBe(preset.CompileForAudio(ShippedPlugins.Loaded.Modules).Program.Ops);
    }

    [Then("the command says to save it as a bundle to take its recordings along")]
    public void ThenSaysBundle()
    {
        code.ShouldBe(Exit.Problems, said);
        said.ShouldContain($"save it as {PatchBundle.Extension}");
    }

    [When("flyback-cli prints the preset {string}")]
    public void WhenPresetPrinted(string name) => Run("print", "--preset", name);

    [Then("the bundle holds the preset and every file it carries")]
    public void ThenBundleHoldsPreset()
    {
        var preset = ShippedPlugins.Loaded.Presets.Single(p => p.Name == packed);

        using var archive = File.OpenRead(Path(Bundle));
        var bundle = PatchBundle.Read(archive, ShippedPlugins.Loaded.Modules);

        bundle.Patch.Nodes.Count.ShouldBe(preset.Build(ShippedPlugins.Loaded.Modules).Nodes.Count);
        preset.Files.ShouldNotBeNull();
        bundle.Files.Values.Select(Convert.ToBase64String).Order()
            .ShouldBe(preset.Files().Values.Select(Convert.ToBase64String).Order());
    }

    [Then("the command fails, listing the presets there are")]
    public void ThenFailsListingPresets()
    {
        code.ShouldBe(Exit.Failed, said);

        foreach (var preset in PluginCatalog.Empty.Presets) said.ShouldContain($"    {preset.Name}");
    }

    [When("flyback-cli draws the stills")]
    public void WhenStillsDrawn()
    {
        Needs.Tool(runtime, TestCategory.Ffmpeg, Ffmpeg.OnPath() is not null, "no ffmpeg on this machine, and the stills are WebP");

        Run("stills", "--out", Path("stills"));
    }

    [Then("the index lists every preset in the editor's order, under its heading, each picture with its still")]
    public void ThenEveryPresetIsIndexed()
    {
        var json = File.ReadAllText(Path(System.IO.Path.Combine("stills", StillIndex.FileName)));
        var index = StillIndex.Read(json).ShouldNotBeNull();
        var ordered = PluginCatalog.Empty.Presets.OrderBy(preset => preset.Kind).ToList();

        index.Current.ShouldBeTrue();
        index.Presets.Select(entry => entry.Name).ShouldBe(ordered.Select(preset => preset.Name));
        JsonNode.Parse(json)!["presets"]!.AsArray().Select(entry => (string)entry!["heading"]!)
            .ShouldBe(ordered.Select(preset => PresetKinds.Heading(preset.Kind)));
        index.Presets.ShouldContain(entry => entry.Still == StillKind.Picture);

        foreach (var entry in index.Presets.Where(entry => entry.Still == StillKind.Picture))
            File.Exists(Path(System.IO.Path.Combine("stills", entry.File.ShouldNotBeNull()))).ShouldBeTrue(entry.Name);
    }

    [Then("the index gives every preset the tags the presets page filters by")]
    public void ThenEveryPresetIsTaggedInTheIndex()
    {
        var index = StillIndex.Read(File.ReadAllText(Path(System.IO.Path.Combine("stills", StillIndex.FileName)))).ShouldNotBeNull();
        var tagged = PluginCatalog.Empty.Presets.ToDictionary(preset => preset.Name, preset => preset.Tags);

        foreach (var entry in index.Presets)
            entry.Tags.ShouldNotBeNull(entry.Name).ShouldBe(tagged[entry.Name].ShouldNotBeNull(entry.Name), entry.Name);
    }

    [When("flyback-cli describes the package")]
    public void WhenPackageDescribed() => Run("plugin", "describe", Path(PackageName));

    [When("flyback-cli shoots {string} at {int} second(s)")]
    public void WhenShot(string name, int seconds) => Shoot(name, seconds);

    [When("flyback-cli shoots {string} at {int} second(s), cropped to the modules")]
    public void WhenShotCropped(string name, int seconds) => Shoot(name, seconds, "--crop");

    [When("flyback-cli shoots {string} at {int} second(s), with the assistant's column open")]
    public void WhenShotWithAssistant(string name, int seconds) => Shoot(name, seconds, "--assistant");

    [Then("the shot has the assistant's column at its left")]
    public void ThenAssistantColumn() => AssistantBadge(Shot()).ShouldBeTrue();

    [Then("the shot has no assistant's column")]
    public void ThenNoAssistantColumn() => AssistantBadge(Shot()).ShouldBeFalse();

    /// <summary>Whether the column's badge, in the scheme's accent, sits at its top left, beside the word Assistant.</summary>
    private static bool AssistantBadge(LoadedImage shot)
    {
        var at = (83 * shot.Width + 26) * 3;
        var accent = Ui.Controls.Colors.Attention;

        return Math.Abs(shot.Pixels[at] - accent.R / 255f) < 0.1f
            && Math.Abs(shot.Pixels[at + 1] - accent.G / 255f) < 0.1f
            && Math.Abs(shot.Pixels[at + 2] - accent.B / 255f) < 0.1f;
    }

    [When("flyback-cli shoots {string} with the editor {string}")]
    public void WhenShotWithEditor(string name, string editor) =>
        Run(["shot", Path(name), "-o", Path(ShotName), "--editor", Path(editor)]);

    [Then("the command says the editor is not there")]
    public void ThenSaysNoEditor()
    {
        code.ShouldBe(Exit.Failed, said);
        said.ShouldContain("the editor is not here");
    }

    private void Shoot(string name, int seconds, params string[] more)
    {
        Run(["shot", Path(name), "--at", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture), "-o", Path(ShotName), "--editor", BuiltEditor(), .. more]);
    }

    /// <summary>
    /// The editor in its own build output, which is laid out as it ships. This folder holds a
    /// copy of it too, but beside the site's framework, which is not the editor's.
    /// </summary>
    private static string BuiltEditor()
    {
        var output = new DirectoryInfo(AppContext.BaseDirectory);
        var (framework, configuration) = (output.Name, output.Parent!.Name);

        return Repository.Path(
            "src", "Flyback.Editor.Desktop", "bin", configuration, framework,
            OperatingSystem.IsWindows() ? "Flyback.exe" : "Flyback");
    }

    [Then("the shot is {int} by {int} with a black picture in it")]
    public void ThenShotBlack(int width, int height)
    {
        var shot = Shot();

        (shot.Width, shot.Height).ShouldBe((width, height));
        White(shot).ShouldBeLessThan(0.01);
    }

    /// <summary>A Sine and the Output beside it, with nothing of the toolbar or the preview around them.</summary>
    [Then("the shot is two modules side by side, smaller than the window")]
    public void ThenShotCropped()
    {
        var shot = Shot();

        shot.Width.ShouldBeLessThan(1440 * 2 / 3);
        shot.Height.ShouldBeLessThan(900 / 2);
        shot.Width.ShouldBeGreaterThan(shot.Height * 2);
    }

    /// <summary>The preview is a tenth of the window or more, and nothing else in it is pure white in bulk.</summary>
    [Then("the shot has a white picture in it")]
    public void ThenShotWhite() => White(Shot()).ShouldBeGreaterThan(0.05);

    [Then("the command succeeds")]
    public void ThenSucceeds() => code.ShouldBe(Exit.Ok, said);

    [Then("the command says the patch has problems")]
    public void ThenProblems() => code.ShouldBe(Exit.Problems, said);

    [Then("it names {string}")]
    public void ThenNames(string name) => said.ShouldContain(name);

    [Then("it does not name {string}")]
    public void ThenDoesNotName(string name) => said.ShouldNotContain(name);

    [Then("it points at line {int}")]
    public void ThenPointsAt(int line) => said.ShouldContain($":{line}:");

    [Then("it says they are the same instrument")]
    public void ThenSame() => said.ShouldContain("are the same instrument");

    [Then("it says they are not the same instrument")]
    public void ThenNotSame() => said.ShouldContain("are not the same instrument");

    [Then("it says what the picture costs")]
    public void ThenPictureCost() => said.ShouldMatch(@"picture\s+\d+ ops");

    [Then("it says the patch plays for {word}")]
    public void ThenPlaysFor(string length) =>
        Regex.IsMatch(said, $@"length\s+{Regex.Escape(length)}\r?$", RegexOptions.Multiline).ShouldBeTrue(said);

    [Then("it says the patch requires {string}")]
    public void ThenRequires(string plugins) => said.Split('\n').Single(l => l.Contains("requires")).ShouldContain(plugins);

    [Then("it says the patch sets no length")]
    public void ThenNoLength() => said.ShouldMatch(@"length\s+not set");

    [Then("it names the modules the package declares")]
    public void ThenNamesModules() => said.ShouldContain("Plate (flyback.figures.plate)");

    [Then("it names the key that signed it")]
    public void ThenNamesKey() => said.ShouldContain($"key {signer!.Fingerprint}");

    [Then("the command says the package is refused")]
    public void ThenRefused()
    {
        code.ShouldBe(Exit.Problems, said);
        said.ShouldContain("refused");
    }

    public void Dispose()
    {
        site?.Dispose();
        folder.Delete(recursive: true);
    }

    /// <summary>The shipped Figures build, packed for any system and signed with a key of its own.</summary>
    private byte[] Package()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        signer = PackageSigner.Of(key);

        return PackageSigner.Sign(PluginPackage.Pack([(PluginPackage.AnyPlatform, System.IO.Path.Combine(PluginHost.DefaultDirectory, "Figures"))]), key);
    }

    /// <summary>A flag's value that names a file saved by an earlier step is that file; anything else is itself.</summary>
    private string Beside(string argument) => File.Exists(Path(argument)) ? Path(argument) : argument;

    private static string Number(float value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private string Path(string name) => System.IO.Path.Combine(folder.FullName, name);

    private LoadedImage Shot() => PngReader.Read(Path(ShotName), out _).ShouldNotBeNull();

    /// <summary>The share of the picture's pixels that are white.</summary>
    private static double White(LoadedImage image)
    {
        var white = 0;

        for (var i = 0; i < image.Pixels.Length; i += 3)
            if (image.Pixels[i] > 0.98f && image.Pixels[i + 1] > 0.98f && image.Pixels[i + 2] > 0.98f) white++;

        return white / (image.Pixels.Length / 3d);
    }

    private void Run(params string[] arguments) => Run(() => PluginCatalog.Empty, arguments);

    /// <summary>Runs with the plugins that ship, as the installed program loads them.</summary>
    private void RunShipped(params string[] arguments) => Run(() => ShippedPlugins.Loaded, arguments);

    private void Run(Func<PluginCatalog> catalog, string[] arguments)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        code = InProcessCli.Run(
            arguments,
            new PluginRegistry(catalog, folder.FullName, null),
            new InvocationConfiguration { Output = output, Error = error });

        said = output + Environment.NewLine + error;
    }
}

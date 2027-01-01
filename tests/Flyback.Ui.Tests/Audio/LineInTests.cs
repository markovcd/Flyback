using System.Text.Json.Nodes;
using Flyback.Core;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Flyback.Host;
using Flyback.Plugins.Audio;
using Flyback.Plugins.Hosting;
using Flyback.Plugins.Settings;
using Flyback.Plugins.Testing;
using Flyback.Tests;
using Flyback.Ui.Audio;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Flyback.Ui.Tests.Audio;

/// <summary>
/// The microphone is held open for exactly as long as the sound that is playing reads
/// it, and what it hears is what the patch plays.
/// </summary>
public class LineInTests
{
    private const int Frames = 2048;

    /// <summary>A microphone the test speaks into.</summary>
    private sealed class Microphone : IAudioCapture
    {
        private AudioCaptureCallback? deliver;

        public int SampleRate { get; init; } = GlobalConstants.SampleRate;

        public int Channels => 2;

        public bool IsRunning { get; set; }

        public int Opened { get; private set; }

        public int Closed { get; private set; }

        /// <summary>Whether it opens and then will not listen, as a device taken by another program does.</summary>
        public bool Silent { get; init; }

        public void Start(AudioCaptureCallback callback)
        {
            if (Silent) throw new InvalidOperationException("taken by another program");

            deliver = callback;
            IsRunning = true;
            Opened++;
        }

        public void Dispose()
        {
            Closed++;
            IsRunning = false;
            deliver = null;
        }

        public void Say(float[] interleaved) => deliver!(interleaved);
    }

    private sealed class Backend(Microphone microphone, bool works = true) : IAudioInput
    {
        public bool Works { get; set; } = works;

        public string Id => "fake";

        public string Name => "Fake";

        public int Priority => 0;

        public bool IsSupported => true;

        public IAudioCapture Create(AudioFormat format, SettingValues settings) =>
            Works ? microphone : throw new InvalidOperationException("taken by another program");
    }

    private static Patch ThroughLineIn()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);

        var line = builder.Add(SourceModules.LineInTypeId, 0, 0);
        var speaker = builder.Add(OutputModule.TypeId, 0, 0, (OutputModule.VolumePort, 1f));

        return builder.Wire(line, 0, speaker, OutputModule.LeftPort).Patch;
    }

    /// <summary>A Clock In following the beat the Line In hears, on <paramref name="port"/> of the Output.</summary>
    private static Patch OnTheBeat(int port)
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);

        var clock = builder.Add(MidiModules.ClockTypeId, 0, 0);
        clock.SetState(MidiClockExtra.StateKey, new JsonObject { [MidiClockExtra.DeviceField] = MidiSources.LineIn });
        var output = builder.Add(OutputModule.TypeId, 0, 0, (OutputModule.VolumePort, 1f));

        return builder.Wire(clock, 0, output, port).Patch;
    }

    private static LiveValues Pictured(Patch patch) =>
        new(patch.CompileForVideo(NodeCatalog.BuiltIn).Program.LiveInputs);

    private static Patch Silent()
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);

        builder.Add(OutputModule.TypeId, 0, 0, (OutputModule.VolumePort, 1f));

        return builder.Patch;
    }

    private static PluginCatalog Catalog(params IAudioInput[] inputs) =>
        new([], [], NodeCatalog.BuiltIn, Presets.All, [], audioInputs: inputs);

    private sealed class Rig : IDisposable
    {
        public Rig(Microphone microphone, bool works = true, bool installed = true)
        {
            Backend = new Backend(microphone, works);
            Engine = new AudioEngine(new AudioSetup(Speakers));
            Line = new LineIn(
                installed ? Catalog(Backend) : Catalog(),
                Engine,
                () => new OutputSettings());
            Line.Trouble += message => Said.Add(message);
        }

        public LoopbackDevice Speakers { get; } = new();

        public Backend Backend { get; }

        public AudioEngine Engine { get; }

        public LineIn Line { get; }

        public List<string> Said { get; } = [];

        public void Play(Patch patch)
        {
            Engine.Update(patch);
            Engine.Start();
            Line.Follow();
        }

        public void Dispose()
        {
            Line.Dispose();
            Engine.Dispose();
        }
    }

    [Fact]
    public void A_patch_with_a_line_in_opens_the_microphone_once_it_plays()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);

        rig.Engine.Update(ThroughLineIn());
        rig.Line.Follow();

        microphone.Opened.ShouldBe(0);

        rig.Engine.Start();
        rig.Line.Follow();

        microphone.Opened.ShouldBe(1);
        rig.Line.IsListening.ShouldBeTrue();
    }

    [Fact]
    public void A_patch_without_one_never_opens_it()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);

        rig.Play(Silent());

        microphone.Opened.ShouldBe(0);
    }

    [Fact]
    public void Following_again_does_not_open_it_again()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);

        rig.Play(ThroughLineIn());
        rig.Line.Follow();
        rig.Line.Follow();

        microphone.Opened.ShouldBe(1);
    }

    [Fact]
    public void Stopping_the_sound_lets_the_microphone_go()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);

        rig.Play(ThroughLineIn());
        rig.Engine.Stop();
        rig.Line.Follow();

        microphone.Closed.ShouldBe(1);
        rig.Line.IsListening.ShouldBeFalse();
    }

    [Fact]
    public void Taking_the_line_in_out_of_the_patch_lets_the_microphone_go()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);

        rig.Play(ThroughLineIn());
        rig.Engine.Update(Silent());
        rig.Line.Follow();

        microphone.Closed.ShouldBe(1);
    }

    [Fact]
    public void What_the_microphone_hears_is_what_the_patch_plays()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);

        rig.Play(ThroughLineIn());

        var said = new float[Frames * 2];

        for (var i = 0; i < Frames; i++)
            said[i * 2] = said[i * 2 + 1] = 0.5f * MathF.Sin(MathF.Tau * 1000f * i / GlobalConstants.SampleRate);

        microphone.Say(said);

        var played = rig.Speakers.Pump(Frames);
        var sum = 0d;

        for (var frame = 500; frame < Frames; frame++) sum += played[frame * 2] * played[frame * 2];

        Math.Sqrt(sum / (Frames - 500)).ShouldBe(0.5 / Math.Sqrt(2), 0.03);
    }

    /// <summary>What it hears is played at the sound's rate, so a device at another rate would change its pitch.</summary>
    [Fact]
    public void A_microphone_at_another_rate_is_said_and_let_go()
    {
        var microphone = new Microphone { SampleRate = GlobalConstants.SampleRate / 2 };
        using var rig = new Rig(microphone);

        rig.Play(ThroughLineIn());
        rig.Line.Follow();

        rig.Said.ShouldHaveSingleItem().ShouldContain($"{GlobalConstants.SampleRate / 2} Hz");
        rig.Line.IsListening.ShouldBeFalse();
        microphone.Closed.ShouldBe(1);
    }

    [Fact]
    public void A_microphone_that_will_not_open_is_said_once_and_left_alone()
    {
        using var rig = new Rig(new Microphone(), works: false);

        rig.Play(ThroughLineIn());
        rig.Line.Follow();
        rig.Line.Follow();

        rig.Said.ShouldHaveSingleItem().ShouldContain("taken by another program");
        rig.Line.IsListening.ShouldBeFalse();
    }

    [Fact]
    public void A_microphone_that_opens_and_will_not_listen_is_let_go()
    {
        var microphone = new Microphone { Silent = true };
        using var rig = new Rig(microphone);

        rig.Play(ThroughLineIn());

        rig.Said.ShouldHaveSingleItem().ShouldContain("taken by another program");
        microphone.Closed.ShouldBe(1);
    }

    [Fact]
    public void Saving_the_settings_tries_a_refused_microphone_again()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone, works: false);

        rig.Play(ThroughLineIn());
        rig.Said.Count.ShouldBe(1);

        rig.Backend.Works = true;
        rig.Line.Follow();

        microphone.Opened.ShouldBe(0);

        rig.Line.Reconfigure();

        microphone.Opened.ShouldBe(1);
        rig.Line.IsListening.ShouldBeTrue();
    }

    [Fact]
    public void A_machine_with_no_sound_input_says_so_and_stays_silent()
    {
        using var rig = new Rig(new Microphone(), installed: false);

        rig.Play(ThroughLineIn());

        rig.Said.ShouldHaveSingleItem().ShouldContain("no sound input");
        rig.Speakers.Pump(Frames).ShouldAllBe(sample => sample == 0f);
    }

    [Fact]
    public void A_sound_that_follows_the_heard_beat_opens_the_microphone_and_listens_for_it()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);

        rig.Play(OnTheBeat(OutputModule.LeftPort));

        rig.Line.IsListening.ShouldBeTrue();
        rig.Engine.HearsBeat.ShouldBeTrue();

        rig.Play(ThroughLineIn());

        rig.Line.IsListening.ShouldBeTrue();
        rig.Engine.HearsBeat.ShouldBeFalse();
    }

    [Fact]
    public void A_picture_that_follows_the_heard_beat_opens_the_microphone_and_is_told_the_beat()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);
        var patch = OnTheBeat(OutputModule.ColorPort);
        var picture = Pictured(patch);
        var drawn = patch.CompileForVideo(NodeCatalog.BuiltIn).Program;
        var music = ChordLoop.Play(100, 8);

        rig.Play(patch);
        rig.Line.IsListening.ShouldBeFalse();

        rig.Line.Follow(picture);
        rig.Line.IsListening.ShouldBeTrue();

        for (var at = 0; at + Frames <= music.Length; at += Frames)
        {
            microphone.Say([.. music.Skip(at).Take(Frames).SelectMany(sample => new[] { sample, sample })]);
            rig.Speakers.Pump(Frames);
        }

        rig.Engine.Listen(drawn, picture);

        ((double)picture.Find(MidiSignal.ClockKey(MidiSources.LineIn, MidiSignal.Rate)).ShouldNotBeNull()).ShouldBe(100 / 60d, 0.02);

        rig.Line.Follow(LiveValues.None);

        rig.Line.IsListening.ShouldBeFalse();
        rig.Engine.HearsBeat.ShouldBeFalse();
        microphone.Closed.ShouldBe(1);
    }

    [Fact]
    public void A_beat_with_no_microphone_to_hear_it_says_it_is_the_clock_that_hears_nothing()
    {
        using var rig = new Rig(new Microphone(), works: false);

        rig.Play(OnTheBeat(OutputModule.LeftPort));

        rig.Said.ShouldHaveSingleItem().ShouldStartWith("A Clock In hears no beat");
        rig.Engine.HearsBeat.ShouldBeFalse();
    }

    [Fact]
    public void A_microphone_that_stops_on_its_own_is_said_and_not_reopened()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);

        rig.Play(ThroughLineIn());
        microphone.IsRunning = false;

        rig.Line.Follow();
        rig.Line.Follow();

        rig.Said.ShouldHaveSingleItem().ShouldContain("stopped listening");
        microphone.Opened.ShouldBe(1);
    }

    /// <summary>The shells start and stop the sound through the transport, so it is what opens and closes the microphone.</summary>
    [Fact]
    public void The_transport_listens_while_it_plays_and_lets_go_when_it_stops()
    {
        var microphone = new Microphone();
        using var rig = new Rig(microphone);
        using var services = new ServiceCollection()
            .AddTransport()
            .AddSingleton<IAudioEngine>(rig.Engine)
            .AddSingleton(rig.Line)
            .AddSingleton(Catalog().PreferredMidiInput)
            .BuildServiceProvider();
        var transport = services.GetRequiredService<Transport>();

        transport.Load(ThroughLineIn(), null, null, null);
        microphone.Opened.ShouldBe(0);

        transport.Start();
        microphone.Opened.ShouldBe(1);

        transport.Stop();
        microphone.Closed.ShouldBe(1);
    }
}

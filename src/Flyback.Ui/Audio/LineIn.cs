using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Flyback.Engine.Render;
using Flyback.Host;
using Flyback.Plugins.Audio;
using Flyback.Plugins.Hosting;

namespace Flyback.Ui.Audio;

/// <summary>
/// The microphone, held open for exactly as long as the sound that is playing reads it.
/// </summary>
/// <remarks>
/// A Line In is the one module that listens to the person, so nothing is opened until a
/// running program holds one, and the device is let go when the sound stops, is paused
/// or loses the module (ADR-0178). A Clock In that follows the beat in it wants it as
/// much, whether the sound reads it or only the picture does. What it hears goes into a <see cref="LineInFeed"/>
/// the sound's renderer drains. A device that will not open, or that stops on its own,
/// is said once and left alone until the settings change.
/// </remarks>
internal sealed class LineIn : IDisposable
{
    private readonly PluginCatalog plugins;
    private readonly IAudioEngine audio;
    private readonly Func<OutputSettings> settings;
    private readonly IAudioInput? own;
    private readonly LineInFeed feed = new();

    private IAudioCapture? capture;

    /// <summary>Set once a device has refused or stopped, so an edit does not retry it every frame of a drag.</summary>
    private bool refused;

    /// <summary>The blocks of every program playing, the picture's among them, as last told.</summary>
    private LiveValues[] playing = [];

    /// <param name="input">The sound input to listen through, where the host has one of its own; otherwise the plugins' preferred.</param>
    public LineIn(PluginCatalog plugins, IAudioEngine audio, Func<OutputSettings> settings, IAudioInput? input = null)
    {
        this.plugins = plugins;
        this.audio = audio;
        this.settings = settings;
        own = input;

        audio.Input = feed;
    }

    /// <summary>The device would not open, or stopped. Said out loud because the patch goes on naming a Line In that is now silent.</summary>
    public event Action<string>? Trouble;

    /// <summary>Whether a device is open and listening; tests read it back.</summary>
    public bool IsListening => capture is { IsRunning: true };

    /// <summary>Opens or closes the device to match what is playing.</summary>
    /// <param name="blocks">The blocks of the programs now playing. None keeps those last told, beside the sound's own.</param>
    public void Follow(params LiveValues[] blocks)
    {
        if (blocks.Length > 0) playing = blocks;

        if (capture is { IsRunning: false })
        {
            Close();
            Refuse("the sound input stopped listening.");
        }

        if (Wanted()) Open();
        else Close();

        audio.HearsBeat = capture is not null && Followed;
    }

    /// <summary>Takes up the Sound settings just saved: the device is opened anew if it is wanted.</summary>
    public void Reconfigure()
    {
        Close();
        refused = false;
        Follow();
    }

    public void Dispose() => Close();

    private bool Wanted() => audio.IsRunning && (Heard || Followed);

    /// <summary>Whether the sound plays a Line In.</summary>
    private bool Heard => audio.Live.Reads(LineInSignal.Left) || audio.Live.Reads(LineInSignal.Right);

    /// <summary>Whether a Clock In in the sound or the picture follows the beat heard.</summary>
    private bool Followed => HeardBeat.ReadBy(audio.Live.Keys) || playing.Any(block => HeardBeat.ReadBy(block.Keys));

    private void Open()
    {
        if (capture is not null || refused) return;

        if ((own ?? plugins.PreferredAudioInput) is not { } input)
        {
            Refuse("no sound input is installed.");
            return;
        }

        IAudioCapture? opened = null;

        try
        {
            var format = AudioFormat.Default with
            {
                SampleRate = audio.SampleRate,
                LatencyMilliseconds = settings().LatencyMilliseconds,
            };

            opened = input.Create(format, settings().SoundInOf(input.Id));

            feed.Clear();
            opened.Start(heard => feed.Write(heard, opened.Channels));

            // The feed is played at the sound's rate as it stands, so any other would change its pitch.
            if (opened.SampleRate != format.SampleRate)
            {
                LetGo(opened);
                Refuse($"{input.Name} listens at {opened.SampleRate} Hz, not the {format.SampleRate} Hz the sound plays at.");
                return;
            }

            capture = opened;
        }
        catch (Exception ex)
        {
            if (opened is not null) LetGo(opened);
            Refuse($"{input.Name} could not listen — {ex.Message}");
        }
    }

    private void Close()
    {
        var closing = capture;
        capture = null;
        audio.HearsBeat = false;

        if (closing is not null) LetGo(closing);
    }

    private void LetGo(IAudioCapture closing)
    {
        try
        {
            closing.Dispose();
        }
        catch
        {
            // A device that will not close is gone either way.
        }

        feed.Clear();
    }

    private void Refuse(string why)
    {
        refused = true;
        Trouble?.Invoke($"{(Heard ? "A Line In is silent" : "A Clock In hears no beat")}: {why}");
    }
}

using System.Diagnostics;
using Flyback.Plugins.Audio;

namespace Flyback.Plugins.Ndi;

/// <summary>
/// The sound sent as an NDI source, in blocks of the asked latency, paced by its own
/// clock since the network has no sound card to pull at the sample rate.
/// </summary>
internal sealed unsafe class NdiAudioDevice : IAudioDevice
{
    /// <summary>The callback fills interleaved stereo.</summary>
    private const int Channels = 2;

    /// <summary>The shortest block sent: shorter only adds packets.</summary>
    private const int ShortestMilliseconds = 5;

    /// <summary>Blocks sent ahead of the clock, so a late wake-up does not leave a gap.</summary>
    private const int Ahead = 1;

    private readonly NdiRuntime.Api api;
    private readonly NdiSender sender;
    private readonly int frames;
    private readonly float[] planar;
    private BlockWriter? writer;
    private bool disposed;

    public NdiAudioDevice(NdiRuntime.Api api, AudioFormat format, string name)
    {
        if (format.SampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(format), "Sound needs a sample rate.");

        this.api = api;
        SampleRate = format.SampleRate;
        frames = BlockFrames(format);
        planar = new float[frames * Channels];
        sender = NdiSender.Acquire(api, name);
    }

    public int SampleRate { get; }

    public bool IsRunning => writer?.IsRunning == true;

    /// <summary>A block in hand before it is sent, and the one sent ahead.</summary>
    public TimeSpan Latency => BlockLength(frames, SampleRate) * (1 + Ahead);

    /// <summary>The frames in each block for <paramref name="format"/>'s latency.</summary>
    internal static int BlockFrames(AudioFormat format) =>
        (int)((long)format.SampleRate * Math.Max(format.LatencyMilliseconds, ShortestMilliseconds) / 1000);

    internal static TimeSpan BlockLength(int frames, int sampleRate) => TimeSpan.FromSeconds(frames / (double)sampleRate);

    /// <summary>When the block after <paramref name="sent"/> blocks may go, counted from the first.</summary>
    internal static TimeSpan Due(long sent, TimeSpan block) => block * Math.Max(0, sent - Ahead);

    /// <summary>Puts <paramref name="interleaved"/> one channel after another, as NDI takes it.</summary>
    internal static void Planar(ReadOnlySpan<float> interleaved, Span<float> planar, int channels)
    {
        var length = interleaved.Length / channels;

        for (var i = 0; i < length; i++)
            for (var c = 0; c < channels; c++)
                planar[c * length + i] = interleaved[i * channels + c];
    }

    public void Start(AudioCallback fill)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Stop();

        var clock = new Stopwatch();
        var block = BlockLength(frames, SampleRate);
        long sent = 0;

        writer = BlockWriter.Start(new float[frames * Channels], fill, (samples, wanted) =>
        {
            if (!clock.IsRunning) clock.Start();

            var due = Due(sent, block);

            while (wanted() && clock.Elapsed < due)
                Thread.Sleep(Math.Max(1, (int)(due - clock.Elapsed).TotalMilliseconds));

            if (!wanted()) return false;

            Send(samples);
            sent++;

            return true;
        }, () => { });
    }

    private void Send(float[] interleaved)
    {
        Planar(interleaved, planar, Channels);

        fixed (float* samples = planar)
        {
            api.SendAudio(sender.Handle, new NdiAudioFrame
            {
                SampleRate = SampleRate,
                Channels = Channels,
                Samples = frames,
                Timecode = NdiAudioFrame.Synthesized,
                Data = (IntPtr)samples,
                ChannelStride = frames * sizeof(float),
            });
        }
    }

    public void Stop()
    {
        writer?.Stop();
        writer = null;
    }

    public void Dispose()
    {
        if (disposed) return;

        disposed = true;
        Stop();
        sender.Dispose();
    }
}

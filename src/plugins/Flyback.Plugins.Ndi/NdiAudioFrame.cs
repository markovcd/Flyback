using System.Runtime.InteropServices;

namespace Flyback.Plugins.Ndi;

/// <summary>NDI's <c>NDIlib_audio_frame_v2_t</c>, laid out as the C header has it: 32-bit float, one channel after another.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NdiAudioFrame
{
    /// <summary><c>NDIlib_send_timecode_synthesize</c>: NDI stamps the block with its own clock.</summary>
    public const long Synthesized = long.MaxValue;

    public int SampleRate;
    public int Channels;
    public int Samples;
    public long Timecode;
    public IntPtr Data;

    /// <summary>Bytes from one channel's first sample to the next channel's.</summary>
    public int ChannelStride;

    /// <summary>No metadata is sent; the field holds the C layout, which a test pins.</summary>
    public IntPtr Metadata;

    /// <summary>Filled in by NDI on receipt; the field holds the C layout, which a test pins.</summary>
    public long Timestamp;
}

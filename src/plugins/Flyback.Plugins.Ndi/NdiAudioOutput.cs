using Flyback.Plugins.Audio;
using Flyback.Plugins.Settings;

namespace Flyback.Plugins.Ndi;

/// <summary>
/// The sound sent over the network as an NDI source rather than played; under the
/// picture output's name, the two arrive as one source.
/// </summary>
internal sealed class NdiAudioOutput : IAudioOutput
{
    public string Id => "ndi";

    public string Name => "NDI (network)";

    /// <summary>Below every backend that plays: the sound goes to the network only when picked.</summary>
    public int Priority => -100;

    public bool IsSupported => NdiVideoOutput.Installed;

    public IReadOnlyList<SettingField> Form(SettingValues values) =>
    [
        new SettingField.Text(NdiVideoOutput.NameKey, "Seen as", NdiVideoOutput.DefaultName, NdiVideoOutput.DefaultName)
        {
            Note = "The NDI source the sound is sent as. The same name as Settings → Send puts picture and sound in one source.",
        },
    ];

    public IAudioDevice Create(AudioFormat format, SettingValues settings) =>
        new NdiAudioDevice(NdiRuntime.Open(), format, settings.Text(NdiVideoOutput.NameKey, NdiVideoOutput.DefaultName));
}

using Flyback.Plugins.Settings;
using Flyback.Plugins.Video;

namespace Flyback.Plugins.Syphon;

/// <summary>The picture as a Syphon source, for VJ software on the same Mac.</summary>
internal sealed class SyphonVideoOutput : IVideoOutput
{
    public const string NameKey = "name";

    public string Id => "syphon";

    public string Name => "Syphon (this Mac)";

    public bool IsSupported => OperatingSystem.IsMacOS();

    public IReadOnlyList<SettingField> Form(SettingValues values) =>
    [
        new SettingField.Text(NameKey, "Seen as", Placeholder: SyphonServer.AppName)
        {
            Note = "The name VJ software lists this source by, after Flyback's own. Left empty, it is listed as Flyback alone.",
        },
    ];

    public IVideoFeed Create(VideoFormat format, SettingValues settings)
    {
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException("Syphon is only on macOS; NDI sends the picture from other systems.");

        return new SyphonFeed(format, settings.Text(NameKey).Trim());
    }
}

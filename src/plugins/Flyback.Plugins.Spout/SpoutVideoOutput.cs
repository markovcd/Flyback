using Flyback.Plugins.Settings;
using Flyback.Plugins.Video;

namespace Flyback.Plugins.Spout;

/// <summary>The picture as a Spout sender, for VJ software on the same Windows PC.</summary>
internal sealed class SpoutVideoOutput : IVideoOutput
{
    public const string NameKey = "name";

    public const string DefaultName = "Flyback";

    public string Id => "spout";

    public string Name => "Spout (this PC)";

    public bool IsSupported => OperatingSystem.IsWindows();

    public IReadOnlyList<SettingField> Form(SettingValues values) =>
    [
        new SettingField.Text(NameKey, "Seen as", DefaultName, DefaultName)
        {
            Note = "The name VJ software lists this sender by. If another sender has it, a number is added.",
        },
    ];

    public IVideoFeed Create(VideoFormat format, SettingValues settings)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Spout is only on Windows; NDI sends the picture from other systems.");

        return new SpoutFeed(format, settings.Text(NameKey, DefaultName).Trim());
    }
}

namespace Flyback.Plugins.Spout;

/// <summary>Entry point of the Spout plugin: the picture shared with other programs on the same Windows PC.</summary>
/// <remarks>Loading this assembly calls nothing in Windows, so it lists itself harmlessly elsewhere.</remarks>
public sealed class SpoutPlugin : IFlybackPlugin
{
    public PluginInfo Info { get; } = new(
        "spout",
        "Spout",
        "Shares the picture with VJ software on the same Windows PC, such as Resolume, as a Spout source.");

    public void Register(IPluginRegistry registry) => registry.AddVideoOutput(new SpoutVideoOutput());
}

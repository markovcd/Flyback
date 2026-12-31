namespace Flyback.Plugins.Syphon;

/// <summary>Entry point of the Syphon plugin: the picture shared with other programs on the same Mac.</summary>
/// <remarks>Loading this assembly calls nothing in macOS, so it lists itself harmlessly elsewhere.</remarks>
public sealed class SyphonPlugin : IFlybackPlugin
{
    public PluginInfo Info { get; } = new(
        "syphon",
        "Syphon",
        "Shares the picture with VJ software on the same Mac, such as Resolume, as a Syphon source.");

    public void Register(IPluginRegistry registry) => registry.AddVideoOutput(new SyphonVideoOutput());
}

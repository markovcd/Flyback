using Flyback.Core.Graph;

namespace Flyback.Plugins;

/// <summary>
/// The engine's category accents, for a module of this repository's own plugins that paints
/// its own background and stays in its category's family (ADR-0118). Those plugins see this
/// assembly's internals and not the engine's; a third-party plugin is promised neither.
/// </summary>
internal static class CategoryAccents
{
    public static Swatch Of(string category) => Core.Graph.CategoryAccents.Of(category);
}

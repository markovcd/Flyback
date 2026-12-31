using System.Reflection;
using Flyback.Core.Graph;
using Flyback.Engine.Packs;

namespace Flyback.Plugins;

/// <summary>Modules written in the text language, as a module pack's are, baked into the plugin that ships them.</summary>
public static class ModuleText
{
    /// <summary>
    /// The modules the <c>.fbks</c> resource <paramref name="resource"/> of <paramref name="assembly"/>
    /// offers, for <see cref="IPluginRegistry.AddModules"/>.
    /// </summary>
    /// <remarks>
    /// The text opens with a <c>pack</c> line whose id is the plugin's own provider id, so each
    /// module is <c>&lt;provider&gt;.&lt;name&gt;</c>, and places only Flyback's built-in modules.
    /// A text that does not read throws with every complaint, since a shipped one that fails is a
    /// bug in the plugin; a module's body is built the first time a patch places it, so its
    /// choices may combine any number of ways. What the text cannot say, such as a picture for
    /// <see cref="NodeDef.Skin"/>, is added to a module with <c>with</c>.
    /// </remarks>
    public static IReadOnlyList<NodeDef> Modules(Assembly assembly, string resource)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(resource);

        return PackModules.Shipped(TextResource.Read(assembly, resource), resource);
    }
}

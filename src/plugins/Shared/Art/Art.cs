using Flyback.Core.Graph;

namespace Flyback.Plugins;

/// <summary>The pictures behind a plugin's modules, each read once out of the assembly it is compiled into.</summary>
internal static class Art
{
    /// <summary>A block picture and the panel's, named as the resources are.</summary>
    /// <param name="format">The extension both are filed under.</param>
    public static ModuleSkin.Artwork Skin(string name, string format = "svg") => new(Bytes($"art.{name}.{format}"))
    {
        Panel = Bytes($"art.{name}-panel.{format}"),
    };

    /// <summary><paramref name="modules"/>, each with the pictures filed under the last part of its type id.</summary>
    public static IEnumerable<NodeDef> On(IEnumerable<NodeDef> modules) =>
        modules.Select(module => module with { Skin = Skin(module.TypeId[(module.TypeId.LastIndexOf('.') + 1)..]) });

    private static byte[] Bytes(string resource)
    {
        using var stream = typeof(Art).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"{resource} is not embedded in the plugin.");
        using var memory = new MemoryStream();

        stream.CopyTo(memory);

        return memory.ToArray();
    }
}

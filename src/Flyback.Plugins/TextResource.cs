using System.Reflection;

namespace Flyback.Plugins;

/// <summary>A text baked into an assembly.</summary>
internal static class TextResource
{
    public static string Read(Assembly assembly, string resource)
    {
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"{assembly.GetName().Name} carries no resource '{resource}'.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}

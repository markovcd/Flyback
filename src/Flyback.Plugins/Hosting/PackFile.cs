namespace Flyback.Plugins.Hosting;

/// <summary>A pack the packs folder holds that reads cleanly.</summary>
/// <param name="Modules">The modules it offers, by type id and name.</param>
/// <param name="File">Where it is.</param>
internal sealed record PackFile(string Id, string Version, IReadOnlyList<(string Id, string Name)> Modules, string File);

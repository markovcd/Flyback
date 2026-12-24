using Flyback.Core.Compile;
using Flyback.Core.Graph;

namespace Flyback.Engine.Packs;

/// <summary>
/// The two modules a pack's module is built around to find its edges: a socket stands
/// for each input, a result takes each output. Neither is ever compiled; expanding a
/// placed module takes both out.
/// </summary>
internal static class PackStandIns
{
    public static readonly ModuleProvider Provider = new("flyback.pack", "Pack sockets");

    public const string SocketTypeId = "flyback.pack.socket";
    public const string ResultTypeId = "flyback.pack.result";

    private static readonly NodeDef Socket = new(
        SocketTypeId, "Socket", "Packs", [], [new PortSpec("out", PortKind.Any)], Never);

    private static readonly NodeDef Result = new(
        ResultTypeId, "Result", "Packs", [new PortSpec("in", PortKind.Any)], [], Never);

    // Lazy, so nothing here is worked out while the catalog's own statics are.
    private static readonly Lazy<ModuleCatalog> Built = new(() => NodeCatalog.BuiltIn.With(Provider, [Socket, Result]).Catalog);

    /// <summary>The engine's modules and the stand-ins, which a module's stencil is built against.</summary>
    public static ModuleCatalog Catalog => Built.Value;

    private static Slot[] Never(Emitter emitter, EmitContext node) =>
        throw new InvalidOperationException("A pack's stand-in is taken out before the patch is compiled.");
}

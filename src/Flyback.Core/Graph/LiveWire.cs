namespace Flyback.Core.Graph;

/// <summary>Which wire really feeds a socket, past the modules switched off on the way to it.</summary>
/// <remarks>
/// A module switched off carries whatever is patched into the input it passes on, see
/// <see cref="NodeDef.Through"/>. Where nothing is, nothing arrives and the socket does what one
/// with no wire does: switching a module off is pulling its wires out, not sending silence down them.
/// </remarks>
internal static class LiveWire
{
    /// <summary>The wire that <paramref name="wire"/> carries, itself where it comes from a module switched on, or null where nothing arrives.</summary>
    /// <param name="passing">Told each wire on the way, <paramref name="wire"/> first.</param>
    public static Connection? Of(IWiring patch, ModuleCatalog modules, Connection? wire, Action<Connection>? passing = null)
    {
        HashSet<Guid>? through = null;

        while (wire is not null)
        {
            passing?.Invoke(wire);

            if (patch.Find(wire.SourceNode) is not { } source) return null;
            if (!source.Off) return wire;
            if (modules.Get(source.TypeId) is not { } def) return null;

            // A ring of modules that are all off has nothing at the end to arrive at.
            if (!(through ??= []).Add(source.Id)) return null;

            var port = def.Through(wire.SourcePort);

            wire = port < 0 ? null : patch.IncomingTo(source.Id, port);
        }

        return null;
    }
}

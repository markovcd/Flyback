namespace Flyback.Core.Graph;

/// <summary>A patch's modules and wires, asked for one at a time.</summary>
internal interface IWiring
{
    /// <summary>The module with <paramref name="id"/>, or null where there is none.</summary>
    NodeInstance? Find(Guid id);

    /// <summary>The wire into a socket, the first of two, or null where there is none.</summary>
    Connection? IncomingTo(Guid node, int port);
}

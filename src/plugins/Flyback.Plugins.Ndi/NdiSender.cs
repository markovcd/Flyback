namespace Flyback.Plugins.Ndi;

/// <summary>
/// One NDI source on the network, shared by everything sent under its name, so the
/// picture and the sound sent as "Flyback" arrive as one source rather than two.
/// </summary>
/// <remarks>Open as long as anything holds it; the last <see cref="Dispose"/> takes it off the network.</remarks>
internal sealed class NdiSender : IDisposable
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, Shared> Open = new(StringComparer.Ordinal);

    private readonly Shared shared;
    private bool released;

    private NdiSender(Shared shared) => this.shared = shared;

    /// <summary>NDI's handle for the source; valid until this holder is disposed.</summary>
    public IntPtr Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(released, this);
            return shared.Handle;
        }
    }

    /// <summary>How many hold the source called <paramref name="name"/>; tests read it back.</summary>
    internal static int Holders(string name)
    {
        lock (Gate) return Open.TryGetValue(name, out var shared) ? shared.Holders : 0;
    }

    /// <summary>The source called <paramref name="name"/>, made the first time it is asked for.</summary>
    /// <param name="make">Makes the source, or returns zero where NDI refused one.</param>
    /// <param name="destroy">Takes the source off the network, once the last holder lets go.</param>
    public static NdiSender Acquire(string name, Func<string, IntPtr> make, Action<IntPtr> destroy)
    {
        lock (Gate)
        {
            if (!Open.TryGetValue(name, out var shared))
            {
                var handle = make(name);

                if (handle == IntPtr.Zero) throw new InvalidOperationException($"NDI would not make a source called {name}.");

                shared = new Shared(handle, name, destroy);
                Open[name] = shared;
            }

            shared.Holders++;

            return new NdiSender(shared);
        }
    }

    /// <summary>The source called <paramref name="name"/> on <paramref name="api"/>.</summary>
    public static NdiSender Acquire(NdiRuntime.Api api, string name) => Acquire(name, api.CreateSender, api.DestroySender);

    public void Dispose()
    {
        lock (Gate)
        {
            if (released) return;

            released = true;

            if (--shared.Holders > 0) return;

            Open.Remove(shared.Name);
        }

        shared.Destroy(shared.Handle);
    }

    private sealed class Shared(IntPtr handle, string name, Action<IntPtr> destroy)
    {
        public Action<IntPtr> Destroy { get; } = destroy;

        public IntPtr Handle { get; } = handle;

        public string Name { get; } = name;

        public int Holders { get; set; }
    }
}

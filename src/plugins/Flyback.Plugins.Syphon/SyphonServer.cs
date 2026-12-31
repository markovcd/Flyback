using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Flyback.Plugins.Apple;

namespace Flyback.Plugins.Syphon;

/// <summary>
/// One Syphon source, speaking Syphon's protocol as its own framework does: announced by
/// distributed notification, found by clients through a message port named by its id, and
/// telling each client which shared surface to draw and when a new frame is in it.
/// </summary>
/// <remarks>
/// Everything that talks to clients runs on one thread of its own with a run loop, so a
/// client that stops answering never holds up the frame being drawn. The message types and
/// names are Syphon's (github.com/Syphon/Syphon-Framework, <c>SyphonPrivate.h</c>).
/// macOS hands distributed notifications only to a program's main run loop, which
/// <c>flyback-cli</c> never runs, so a client's request to announce may go unheard; the
/// source announces itself every <see cref="AnnounceEvery"/> as well, well inside the six
/// seconds a Syphon client waits before taking a silent source for gone.
/// </remarks>
internal sealed unsafe class SyphonServer : IDisposable
{
    public const string AppName = "Flyback";

    private const string Identifier = "info.v002.Syphon";

    /// <summary>What clients send the server: <c>SyphonMessageTypeAddClientForInfo</c> and the rest.</summary>
    internal enum Request { AddInfoClient = 0, AddFrameClient = 1, RemoveInfoClient = 2, RemoveFrameClient = 3 }

    /// <summary>What the server sends clients: <c>SyphonMessageTypeUpdateServerName</c> and the rest.</summary>
    internal enum Notice { NewFrame = 1, SurfaceId = 2, Retire = 3 }

    /// <summary>How often the source announces itself unasked.</summary>
    internal static readonly TimeSpan AnnounceEvery = TimeSpan.FromSeconds(1);

    /// <summary>The longest client id taken; Syphon's are its identifier and a UUID.</summary>
    internal const int LongestClientId = 128;

    /// <summary>The most clients served at once; a program asking for more is not answered.</summary>
    internal const int MostClients = 64;

    /// <summary>How long a notice waits for a client's queue to have room, well under a frame.</summary>
    private const double SendPatience = 0.01;

    /// <summary>How many notices in a row a client may leave unread before it is taken for gone.</summary>
    private const int MostMisses = 30;

    /// <summary>
    /// The servers whose callbacks may still arrive, by the key macOS hands back. A callback
    /// already on its way when a server closes finds nothing here and does nothing.
    /// </summary>
    private static readonly ConcurrentDictionary<nint, SyphonServer> Live = new();

    private static long keys;

    private readonly string name;
    private readonly Thread thread;
    private readonly ManualResetEventSlim started = new();
    private readonly Dictionary<string, IntPtr> infoClients = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IntPtr> frameClients = new(StringComparer.Ordinal);
    private readonly Dictionary<IntPtr, int> misses = [];
    private readonly nint key = (nint)Interlocked.Increment(ref keys);

    private IntPtr loop;
    private IntPtr port;
    private IntPtr wake;
    private IntPtr timer;
    private Exception? failed;

    private uint surfaceId;
    private uint pendingSurface;
    private int pendingFrame;
    private int stopping;

    public SyphonServer(string name)
    {
        this.name = name;
        Uuid = $"{Identifier}.{Guid.NewGuid().ToString().ToUpperInvariant()}";
        Live[key] = this;

        thread = new Thread(Run) { IsBackground = true, Name = "Syphon" };
        thread.Start();
        started.Wait();

        if (failed is not null)
        {
            thread.Join();
            Live.TryRemove(key, out _);
            started.Dispose();
            throw failed;
        }
    }

    /// <summary>The id clients reach this source by, and the name of its message port.</summary>
    public string Uuid { get; }

    /// <summary>Tells every client that a new frame is in the surface <paramref name="surface"/>. Returns at once.</summary>
    public void Publish(uint surface)
    {
        Volatile.Write(ref pendingSurface, surface);
        Interlocked.Exchange(ref pendingFrame, 1);
        Wake();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref stopping, 1) == 1) return;

        Wake();
        thread.Join();
        Live.TryRemove(key, out _);
        started.Dispose();
    }

    private void Wake()
    {
        CoreFoundation.CFRunLoopSourceSignal(wake);
        CoreFoundation.CFRunLoopWakeUp(loop);
    }

    private void Run()
    {
        var info = key;
        var center = CoreFoundation.CFNotificationCenterGetDistributedCenter();
        var request = CFStrings.Make($"{Identifier}.ServerAnnounceRequest");

        try
        {
            loop = CoreFoundation.CFRunLoopGetCurrent();

            var portName = CFStrings.Make(Uuid);
            var context = new CoreFoundation.Context { Info = info };

            try
            {
                port = CoreFoundation.CFMessagePortCreateLocal(IntPtr.Zero, portName, &Received, &context, null);
            }
            finally
            {
                CFStrings.Release(portName);
            }

            if (port == IntPtr.Zero) throw new InvalidOperationException("macOS would not open the port Syphon clients reach a source by.");

            var portSource = CoreFoundation.CFMessagePortCreateRunLoopSource(IntPtr.Zero, port, 0);
            CoreFoundation.CFRunLoopAddSource(loop, portSource, CoreFoundation.DefaultMode);
            CFStrings.Release(portSource);

            var wakeContext = new CoreFoundation.SourceContext { Info = info, Perform = (IntPtr)(delegate* unmanaged<IntPtr, void>)&Woken };
            wake = CoreFoundation.CFRunLoopSourceCreate(IntPtr.Zero, 0, &wakeContext);
            CoreFoundation.CFRunLoopAddSource(loop, wake, CoreFoundation.DefaultMode);

            CoreFoundation.CFNotificationCenterAddObserver(center, info, &AskedToAnnounce, request, IntPtr.Zero, CoreFoundation.DeliverImmediately);

            var every = AnnounceEvery.TotalSeconds;
            var timerContext = new CoreFoundation.Context { Info = info };
            timer = CoreFoundation.CFRunLoopTimerCreate(IntPtr.Zero, CoreFoundation.CFAbsoluteTimeGetCurrent() + every, every, 0, 0, &Due, &timerContext);
            CoreFoundation.CFRunLoopAddTimer(loop, timer, CoreFoundation.DefaultMode);
        }
        catch (Exception ex)
        {
            failed = ex;
            Close(center, info);
            CFStrings.Release(request);
            started.Set();
            return;
        }

        started.Set();
        Broadcast("ServerAnnounce");

        CoreFoundation.CFRunLoopRun();

        foreach (var client in infoClients.Values) Send(client, Notice.Retire);

        Broadcast("ServerRetire");
        Close(center, info);
        CFStrings.Release(request);
    }

    private void Close(IntPtr center, IntPtr info)
    {
        CoreFoundation.CFNotificationCenterRemoveEveryObserver(center, info);

        foreach (var client in infoClients.Values.Concat(frameClients.Values).Distinct()) CFStrings.Release(client);

        infoClients.Clear();
        frameClients.Clear();

        if (timer != IntPtr.Zero)
        {
            CoreFoundation.CFRunLoopTimerInvalidate(timer);
            CFStrings.Release(timer);
        }

        if (wake != IntPtr.Zero)
        {
            CoreFoundation.CFRunLoopSourceInvalidate(wake);
            CFStrings.Release(wake);
        }

        if (port != IntPtr.Zero)
        {
            CoreFoundation.CFMessagePortInvalidate(port);
            CFStrings.Release(port);
            port = IntPtr.Zero;
        }
    }

    /// <summary>The server's description, as a distributed notification carries it.</summary>
    private void Broadcast(string what)
    {
        var center = CoreFoundation.CFNotificationCenterGetDistributedCenter();
        var notification = CFStrings.Make($"{Identifier}.{what}");
        var uuid = CFStrings.Make(Uuid);
        var description = Description(uuid);

        try
        {
            CoreFoundation.CFNotificationCenterPostNotification(center, notification, uuid, description, 1);
        }
        finally
        {
            CFStrings.Release(description);
            CFStrings.Release(uuid);
            CFStrings.Release(notification);
        }
    }

    /// <summary><c>SyphonServerBase.serverDescription</c>: version, name, id, program, and the one kind of surface it shares.</summary>
    private IntPtr Description(IntPtr uuid)
    {
        var owned = new List<IntPtr>();

        IntPtr Own(IntPtr value)
        {
            owned.Add(value);
            return value;
        }

        try
        {
            var surface = Own(CoreFoundation.Dictionary(
                [Own(CFStrings.Make("SyphonSurfaceType"))],
                [Own(CFStrings.Make("SyphonSurfaceTypeIOSurface"))]));

            return CoreFoundation.Dictionary(
                [
                    Own(CFStrings.Make("SyphonServerDescriptionDictionaryVersionKey")),
                    Own(CFStrings.Make("SyphonServerDescriptionNameKey")),
                    Own(CFStrings.Make("SyphonServerDescriptionUUIDKey")),
                    Own(CFStrings.Make("SyphonServerDescriptionAppNameKey")),
                    Own(CFStrings.Make("SyphonServerDescriptionSurfacesKey")),
                ],
                [
                    Own(CoreFoundation.Number(0)),
                    Own(CFStrings.Make(name)),
                    uuid,
                    Own(CFStrings.Make(AppName)),
                    Own(CoreFoundation.Array([surface])),
                ]);
        }
        finally
        {
            foreach (var value in owned) CFStrings.Release(value);
        }
    }

    private void Handle(Request request, string client)
    {
        switch (request)
        {
            case Request.AddInfoClient:
                if (infoClients.ContainsKey(client) || infoClients.Count >= MostClients || Connect(client) is not { } info) return;

                infoClients[client] = info;
                if (surfaceId != 0) Send(info, Notice.SurfaceId, surfaceId);
                break;

            case Request.AddFrameClient:
                if (frameClients.ContainsKey(client) || frameClients.Count >= MostClients) return;

                var frames = infoClients.TryGetValue(client, out var shared) ? CoreFoundation.CFRetain(shared) : Connect(client);
                if (frames is not { } remote) return;

                frameClients[client] = remote;
                if (surfaceId != 0) Send(remote, Notice.NewFrame);
                break;

            case Request.RemoveInfoClient:
                Drop(infoClients, client);
                break;

            case Request.RemoveFrameClient:
                Drop(frameClients, client);
                break;
        }
    }

    private void Frame()
    {
        if (Interlocked.Exchange(ref pendingFrame, 0) == 0) return;

        var surface = Volatile.Read(ref pendingSurface);

        if (surface != surfaceId)
        {
            surfaceId = surface;
            Gone(infoClients, client => Send(client, Notice.SurfaceId, surface));
        }

        Gone(frameClients, client => Send(client, Notice.NewFrame));
    }

    /// <summary>
    /// Sends to every client in <paramref name="clients"/>, dropping those whose port has gone and
    /// those that have left <see cref="MostMisses"/> notices in a row unread, so one stuck client
    /// never holds up the others for long.
    /// </summary>
    private void Gone(Dictionary<string, IntPtr> clients, Func<IntPtr, Sent> send)
    {
        foreach (var (id, client) in clients.ToList())
        {
            switch (send(client))
            {
                case Sent.Read:
                    misses.Remove(client);
                    break;

                case Sent.Unread when misses.GetValueOrDefault(client) + 1 < MostMisses:
                    misses[client] = misses.GetValueOrDefault(client) + 1;
                    break;

                default:
                    misses.Remove(client);
                    Drop(clients, id);
                    break;
            }
        }
    }

    private static void Drop(Dictionary<string, IntPtr> clients, string id)
    {
        if (clients.Remove(id, out var client)) CFStrings.Release(client);
    }

    private static IntPtr? Connect(string client)
    {
        var portName = CFStrings.Make(client);

        try
        {
            var remote = CoreFoundation.CFMessagePortCreateRemote(IntPtr.Zero, portName);
            return remote == IntPtr.Zero ? null : remote;
        }
        finally
        {
            CFStrings.Release(portName);
        }
    }

    /// <summary>What became of a notice.</summary>
    private enum Sent { Read, Unread, Gone }

    /// <summary>Sends one notice, waiting no longer than <see cref="SendPatience"/> for room.</summary>
    private static Sent Send(IntPtr client, Notice notice, uint? surface = null)
    {
        var data = IntPtr.Zero;

        if (surface is { } id)
        {
            var number = KeyedArchive.Number(id);

            try
            {
                data = KeyedArchive.Archive(number);
            }
            finally
            {
                CFStrings.Release(number);
            }
        }

        try
        {
            return CoreFoundation.CFMessagePortSendRequest(client, (int)notice, data, SendPatience, 0, IntPtr.Zero, null) switch
            {
                0 => Sent.Read,
                CoreFoundation.SendTimedOut => Sent.Unread,
                _ => Sent.Gone,
            };
        }
        finally
        {
            if (data != IntPtr.Zero) CFStrings.Release(data);
        }
    }

    private static SyphonServer? Of(IntPtr info) => Live.TryGetValue(info, out var server) ? server : null;

    /// <summary>The id a client sent, or null for anything that is not a short string.</summary>
    internal static string? ClientId(IntPtr data)
    {
        var value = KeyedArchive.Unarchive(data, KeyedArchive.Class("NSString"));

        if (value == IntPtr.Zero) return null;

        try
        {
            return CFStrings.Read(value, LongestClientId) is { Length: > 0 } id ? id : null;
        }
        finally
        {
            CFStrings.Release(value);
        }
    }

    /// <summary>Runs a callback's work for the server <paramref name="info"/> names, if it is still open, inside an autorelease pool of its own.</summary>
    private static void For(IntPtr info, Action<SyphonServer> work)
    {
        if (Of(info) is not { } server) return;

        var pool = KeyedArchive.PoolPush();

        try
        {
            work(server);
        }
        catch
        {
            // A callback that throws would take the process down; the next message, tick or frame is handled instead.
        }
        finally
        {
            KeyedArchive.PoolPop(pool);
        }
    }

    [UnmanagedCallersOnly]
    private static IntPtr Received(IntPtr local, int message, IntPtr data, IntPtr info)
    {
        For(info, server =>
        {
            if (message is >= 0 and <= 3 && ClientId(data) is { } client) server.Handle((Request)message, client);
        });

        return IntPtr.Zero;
    }

    [UnmanagedCallersOnly]
    private static void AskedToAnnounce(IntPtr center, IntPtr observer, IntPtr name, IntPtr @object, IntPtr userInfo) =>
        For(observer, server => server.Broadcast("ServerAnnounce"));

    [UnmanagedCallersOnly]
    private static void Due(IntPtr timer, IntPtr info) => For(info, server => server.Broadcast("ServerAnnounce"));

    [UnmanagedCallersOnly]
    private static void Woken(IntPtr info) => For(info, server =>
    {
        try
        {
            server.Frame();
        }
        finally
        {
            if (Volatile.Read(ref server.stopping) == 1) CoreFoundation.CFRunLoopStop(server.loop);
        }
    });
}

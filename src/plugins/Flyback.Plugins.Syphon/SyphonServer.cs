using System.Runtime.InteropServices;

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

    private readonly string name;
    private readonly Thread thread;
    private readonly ManualResetEventSlim started = new();
    private readonly Dictionary<string, IntPtr> infoClients = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IntPtr> frameClients = new(StringComparer.Ordinal);

    private GCHandle self;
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
        self = GCHandle.Alloc(this);

        thread = new Thread(Run) { IsBackground = true, Name = "Syphon" };
        thread.Start();
        started.Wait();

        if (failed is not null)
        {
            thread.Join();
            self.Free();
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
        self.Free();
        started.Dispose();
    }

    private void Wake()
    {
        CoreFoundation.CFRunLoopSourceSignal(wake);
        CoreFoundation.CFRunLoopWakeUp(loop);
    }

    private void Run()
    {
        var info = GCHandle.ToIntPtr(self);
        var center = CoreFoundation.CFNotificationCenterGetDistributedCenter();
        var request = CoreFoundation.String($"{Identifier}.ServerAnnounceRequest");

        try
        {
            loop = CoreFoundation.CFRunLoopGetCurrent();

            var portName = CoreFoundation.String(Uuid);
            var context = new CoreFoundation.Context { Info = info };

            try
            {
                port = CoreFoundation.CFMessagePortCreateLocal(IntPtr.Zero, portName, &Received, &context, null);
            }
            finally
            {
                CoreFoundation.CFRelease(portName);
            }

            if (port == IntPtr.Zero) throw new InvalidOperationException("macOS would not open the port Syphon clients reach a source by.");

            var portSource = CoreFoundation.CFMessagePortCreateRunLoopSource(IntPtr.Zero, port, 0);
            CoreFoundation.CFRunLoopAddSource(loop, portSource, CoreFoundation.DefaultMode);
            CoreFoundation.CFRelease(portSource);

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
            CoreFoundation.CFRelease(request);
            started.Set();
            return;
        }

        started.Set();
        Broadcast("ServerAnnounce");

        CoreFoundation.CFRunLoopRun();

        foreach (var client in infoClients.Values) Send(client, Notice.Retire);

        Broadcast("ServerRetire");
        Close(center, info);
        CoreFoundation.CFRelease(request);
    }

    private void Close(IntPtr center, IntPtr info)
    {
        CoreFoundation.CFNotificationCenterRemoveEveryObserver(center, info);

        foreach (var client in infoClients.Values.Concat(frameClients.Values).Distinct()) CoreFoundation.CFRelease(client);

        infoClients.Clear();
        frameClients.Clear();

        if (timer != IntPtr.Zero)
        {
            CoreFoundation.CFRunLoopTimerInvalidate(timer);
            CoreFoundation.CFRelease(timer);
        }

        if (wake != IntPtr.Zero)
        {
            CoreFoundation.CFRunLoopSourceInvalidate(wake);
            CoreFoundation.CFRelease(wake);
        }

        if (port != IntPtr.Zero)
        {
            CoreFoundation.CFMessagePortInvalidate(port);
            CoreFoundation.CFRelease(port);
            port = IntPtr.Zero;
        }
    }

    /// <summary>The server's description, as a distributed notification carries it.</summary>
    private void Broadcast(string what)
    {
        var center = CoreFoundation.CFNotificationCenterGetDistributedCenter();
        var notification = CoreFoundation.String($"{Identifier}.{what}");
        var uuid = CoreFoundation.String(Uuid);
        var description = Description(uuid);

        try
        {
            CoreFoundation.CFNotificationCenterPostNotification(center, notification, uuid, description, 1);
        }
        finally
        {
            CoreFoundation.CFRelease(description);
            CoreFoundation.CFRelease(uuid);
            CoreFoundation.CFRelease(notification);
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
                [Own(CoreFoundation.String("SyphonSurfaceType"))],
                [Own(CoreFoundation.String("SyphonSurfaceTypeIOSurface"))]));

            return CoreFoundation.Dictionary(
                [
                    Own(CoreFoundation.String("SyphonServerDescriptionDictionaryVersionKey")),
                    Own(CoreFoundation.String("SyphonServerDescriptionNameKey")),
                    Own(CoreFoundation.String("SyphonServerDescriptionUUIDKey")),
                    Own(CoreFoundation.String("SyphonServerDescriptionAppNameKey")),
                    Own(CoreFoundation.String("SyphonServerDescriptionSurfacesKey")),
                ],
                [
                    Own(CoreFoundation.Number(0)),
                    Own(CoreFoundation.String(name)),
                    uuid,
                    Own(CoreFoundation.String(AppName)),
                    Own(CoreFoundation.Array([surface])),
                ]);
        }
        finally
        {
            foreach (var value in owned) CoreFoundation.CFRelease(value);
        }
    }

    private void Handle(Request request, string client)
    {
        switch (request)
        {
            case Request.AddInfoClient:
                if (infoClients.ContainsKey(client) || Connect(client) is not { } info) return;

                infoClients[client] = info;
                if (surfaceId != 0) Send(info, Notice.SurfaceId, surfaceId);
                break;

            case Request.AddFrameClient:
                if (frameClients.ContainsKey(client)) return;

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

    /// <summary>Sends to every client in <paramref name="clients"/>, dropping those whose port has gone.</summary>
    private static void Gone(Dictionary<string, IntPtr> clients, Func<IntPtr, bool> send)
    {
        foreach (var (id, client) in clients.ToList())
            if (!send(client)) Drop(clients, id);
    }

    private static void Drop(Dictionary<string, IntPtr> clients, string id)
    {
        if (clients.Remove(id, out var client)) CoreFoundation.CFRelease(client);
    }

    private static IntPtr? Connect(string client)
    {
        var portName = CoreFoundation.String(client);

        try
        {
            var remote = CoreFoundation.CFMessagePortCreateRemote(IntPtr.Zero, portName);
            return remote == IntPtr.Zero ? null : remote;
        }
        finally
        {
            CoreFoundation.CFRelease(portName);
        }
    }

    /// <summary>Sends one notice, false once the client has gone.</summary>
    private static bool Send(IntPtr client, Notice notice, uint? surface = null)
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
                CoreFoundation.CFRelease(number);
            }
        }

        try
        {
            return CoreFoundation.CFMessagePortSendRequest(client, (int)notice, data, 1, 0, IntPtr.Zero, null) != CoreFoundation.PortIsInvalid;
        }
        finally
        {
            if (data != IntPtr.Zero) CoreFoundation.CFRelease(data);
        }
    }

    private static SyphonServer Of(IntPtr info) => (SyphonServer)GCHandle.FromIntPtr(info).Target!;

    /// <summary>The id a client sent, or null for anything that is not a short string.</summary>
    internal static string? ClientId(IntPtr data)
    {
        var value = KeyedArchive.Unarchive(data, KeyedArchive.Class("NSString"));

        if (value == IntPtr.Zero) return null;

        try
        {
            return CoreFoundation.Text(value) is { Length: > 0 and <= LongestClientId } id ? id : null;
        }
        finally
        {
            CoreFoundation.CFRelease(value);
        }
    }

    [UnmanagedCallersOnly]
    private static IntPtr Received(IntPtr local, int message, IntPtr data, IntPtr info)
    {
        try
        {
            if (message is >= 0 and <= 3 && ClientId(data) is { } client) Of(info).Handle((Request)message, client);
        }
        catch
        {
            // A message nobody can read is dropped; throwing here would take the process down.
        }

        return IntPtr.Zero;
    }

    [UnmanagedCallersOnly]
    private static void AskedToAnnounce(IntPtr center, IntPtr observer, IntPtr name, IntPtr @object, IntPtr userInfo)
    {
        try
        {
            Of(observer).Broadcast("ServerAnnounce");
        }
        catch
        {
            // As above: the next request is answered instead.
        }
    }

    [UnmanagedCallersOnly]
    private static void Due(IntPtr timer, IntPtr info)
    {
        try
        {
            Of(info).Broadcast("ServerAnnounce");
        }
        catch
        {
            // As above: the next tick announces instead.
        }
    }

    [UnmanagedCallersOnly]
    private static void Woken(IntPtr info)
    {
        var server = Of(info);

        try
        {
            server.Frame();
        }
        catch
        {
            // As above: the next frame is told instead.
        }

        if (Volatile.Read(ref server.stopping) == 1) CoreFoundation.CFRunLoopStop(server.loop);
    }
}

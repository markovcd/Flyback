using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Flyback.Plugins.Syphon;
using Shouldly;

namespace Flyback.Plugins.Syphon.Tests;

/// <summary>
/// A Syphon client as Syphon's framework is one: it hears servers announce themselves,
/// asks one for its frames through the server's port, and is told on a port of its own.
/// </summary>
internal sealed unsafe partial class SyphonClient : IDisposable
{
    private readonly Thread thread;
    private readonly ManualResetEventSlim started = new();
    private GCHandle self;
    private IntPtr loop;
    private IntPtr port;

    public SyphonClient()
    {
        Uuid = $"info.v002.Syphon.{Guid.NewGuid().ToString().ToUpperInvariant()}";
        self = GCHandle.Alloc(this);
        thread = new Thread(Run) { IsBackground = true, Name = "Syphon client" };
        thread.Start();
        started.Wait();
    }

    public string Uuid { get; }

    /// <summary>The ids of servers announced, in order.</summary>
    public BlockingCollection<(string Uuid, string? Name, string? App)> Announced { get; } = [];

    /// <summary>What the server sent: the notice and, for a surface, its id.</summary>
    public BlockingCollection<(int Notice, uint? Surface)> Told { get; } = [];

    /// <summary>Asks the server whose id is <paramref name="server"/> for its frames.</summary>
    public void Join(string server)
    {
        Ask(server, 0);
        Ask(server, 1);
    }

    /// <summary>Asks every server to announce itself, as a client does when it starts.</summary>
    public static void AskForServers()
    {
        var name = CoreFoundation.String("info.v002.Syphon.ServerAnnounceRequest");
        CoreFoundation.CFNotificationCenterPostNotification(CoreFoundation.CFNotificationCenterGetDistributedCenter(), name, IntPtr.Zero, IntPtr.Zero, 1);
        CoreFoundation.CFRelease(name);
    }

    private void Ask(string server, int request)
    {
        var name = CoreFoundation.String(server);
        var remote = CoreFoundation.CFMessagePortCreateRemote(IntPtr.Zero, name);
        CoreFoundation.CFRelease(name);

        if (remote == IntPtr.Zero) throw new InvalidOperationException($"No Syphon server has the port {server}.");

        var id = CoreFoundation.String(Uuid);
        var data = KeyedArchive.Archive(id);

        try
        {
            CoreFoundation.CFMessagePortSendRequest(remote, request, data, 1, 0, IntPtr.Zero, null).ShouldBe(0);
        }
        finally
        {
            CoreFoundation.CFRelease(data);
            CoreFoundation.CFRelease(id);
            CoreFoundation.CFRelease(remote);
        }
    }

    private void Run()
    {
        loop = CoreFoundation.CFRunLoopGetCurrent();

        var info = GCHandle.ToIntPtr(self);
        var name = CoreFoundation.String(Uuid);
        var context = new CoreFoundation.PortContext { Info = info };
        port = CoreFoundation.CFMessagePortCreateLocal(IntPtr.Zero, name, &Received, &context, null);
        CoreFoundation.CFRelease(name);

        var source = CoreFoundation.CFMessagePortCreateRunLoopSource(IntPtr.Zero, port, 0);
        CoreFoundation.CFRunLoopAddSource(loop, source, CoreFoundation.DefaultMode);
        CoreFoundation.CFRelease(source);

        var announce = CoreFoundation.String("info.v002.Syphon.ServerAnnounce");
        CoreFoundation.CFNotificationCenterAddObserver(CoreFoundation.CFNotificationCenterGetDistributedCenter(), info, &Heard, announce, IntPtr.Zero, CoreFoundation.DeliverImmediately);
        CoreFoundation.CFRelease(announce);

        started.Set();
        CoreFoundation.CFRunLoopRun();

        CoreFoundation.CFNotificationCenterRemoveEveryObserver(CoreFoundation.CFNotificationCenterGetDistributedCenter(), info);
        CoreFoundation.CFMessagePortInvalidate(port);
        CoreFoundation.CFRelease(port);
    }

    public void Dispose()
    {
        CoreFoundation.CFRunLoopStop(loop);
        thread.Join();
        self.Free();
        started.Dispose();
    }

    private static SyphonClient Of(IntPtr info) => (SyphonClient)GCHandle.FromIntPtr(info).Target!;

    [UnmanagedCallersOnly]
    private static IntPtr Received(IntPtr local, int message, IntPtr data, IntPtr info)
    {
        uint? surface = null;
        var number = KeyedArchive.Unarchive(data, KeyedArchive.Class("NSNumber"));

        if (number != IntPtr.Zero)
        {
            uint read;
            CFNumberGetValue(number, 3, &read);
            surface = read;
            CoreFoundation.CFRelease(number);
        }

        Of(info).Told.Add((message, surface));
        return IntPtr.Zero;
    }

    [UnmanagedCallersOnly]
    private static void Heard(IntPtr center, IntPtr observer, IntPtr name, IntPtr @object, IntPtr userInfo)
    {
        Of(observer).Announced.Add((
            CoreFoundation.Text(@object)!,
            Value(userInfo, "SyphonServerDescriptionNameKey"),
            Value(userInfo, "SyphonServerDescriptionAppNameKey")));
    }

    private static string? Value(IntPtr dictionary, string key)
    {
        if (dictionary == IntPtr.Zero) return null;

        var name = CoreFoundation.String(key);
        var value = CFDictionaryGetValue(dictionary, name);
        CoreFoundation.CFRelease(name);

        return CoreFoundation.Text(value);
    }

    [LibraryImport(CoreFoundation.Library)] private static partial byte CFNumberGetValue(IntPtr number, nint type, void* into);
    [LibraryImport(CoreFoundation.Library)] private static partial IntPtr CFDictionaryGetValue(IntPtr dictionary, IntPtr key);
}

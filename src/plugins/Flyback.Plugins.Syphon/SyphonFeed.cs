using Flyback.Plugins.Video;

namespace Flyback.Plugins.Syphon;

/// <summary>The picture shared as a Syphon source: each frame copied into one shared surface, and the clients told.</summary>
internal sealed class SyphonFeed : IVideoFeed
{
    private readonly SharedSurface surface;
    private readonly SyphonServer server;

    public SyphonFeed(VideoFormat format, string name)
    {
        surface = new SharedSurface(format.Width, format.Height);

        try
        {
            server = new SyphonServer(name);
        }
        catch
        {
            surface.Dispose();
            throw;
        }
    }

    public void Send(in VideoFrame frame)
    {
        surface.Write(frame.Bgra, frame.Stride);
        server.Publish(surface.Id);
    }

    public void Dispose()
    {
        server.Dispose();
        surface.Dispose();
    }
}

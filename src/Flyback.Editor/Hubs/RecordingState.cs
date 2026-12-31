namespace Flyback.Editor.Hubs;

/// <summary>The recording state shared with playback without coupling their lifetimes.</summary>
internal sealed class RecordingState
{
    public bool Running { get; private set; }

    /// <summary>Whether a take is running, or stopped and its file not yet closed.</summary>
    public bool InHand { get; private set; }

    /// <summary>Whether a take is running, which is fed from the patch: says on <paramref name="report"/> that opening <paramref name="what"/> waits for it.</summary>
    public bool Refuses(ReportLine report, string what)
    {
        if (!Running) return false;

        report.Say($"Stop the recording before opening {what}.");
        return true;
    }

    internal void SetRunning(bool running) => Running = running;

    internal void SetInHand(bool inHand) => InHand = inHand;
}

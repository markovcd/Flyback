namespace Flyback.Assist;

/// <summary>What a conversation says about the pictures and clips in it, whichever format carries them.</summary>
internal static class MediaNotes
{
    /// <summary>Stands where a clip was, once it is no longer sent.</summary>
    public const string ClipNotKept =
        "(A clip was played here. It is no longer sent — listen again to hear the patch.)";

    /// <summary>Stands where a picture was, once it is no longer sent.</summary>
    public const string PictureNotKept =
        "(A picture was shown here. It is no longer sent — render again to see the patch.)";

    /// <summary>
    /// What to say over the pictures and clips riding back with the tool answers, or null where there are
    /// none. One sentence for both, because a turn that rendered and listened produced one set of
    /// observations about one patch. Marked as Flyback's, since a model that thinks the person sent them
    /// waits for them to say more instead of proposing.
    /// </summary>
    public static string? Caption(int pictures, int sounds) => (pictures, sounds) switch
    {
        (0, 0) => null,
        ( > 0, 0) => "[From Flyback, not the person: the frames you rendered.]",
        (0, > 0) => "[From Flyback, not the person: the clip you listened to.]",
        _ => "[From Flyback, not the person: the frames you rendered and the clip you listened to.]",
    };
}

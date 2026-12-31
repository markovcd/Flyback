using Flyback.Core.Graph;

namespace Flyback.Editor.Hubs;

/// <summary>A patch about to be the document, and everything that says which document it is.</summary>
/// <param name="Name">What the title bar says.</param>
/// <param name="Beside">The folder a relative sample or picture path is measured from, or null where there is none.</param>
/// <param name="Files">The files that came with it, by the path the patch names each by, and null where it is no bundle.</param>
/// <param name="Reopen">What a restart opens to bring it back, or null where nothing names it.</param>
/// <param name="Conversation">The conversation saved with it (ADR-0072), or null for none.</param>
internal sealed record ArrivingPatch(
    Patch Patch,
    string? Name,
    string? Beside = null,
    IReadOnlyDictionary<string, byte[]>? Files = null,
    Reopen? Reopen = null,
    string? Conversation = null);

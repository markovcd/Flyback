namespace Flyback.Editor.Notices;

/// <summary>A patch refused for what it lacked is to be opened again, now that it has it.</summary>
internal sealed record ReopenAsked(Reopen Reopen) : INotice;

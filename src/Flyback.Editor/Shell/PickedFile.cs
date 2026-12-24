using Avalonia.Platform.Storage;
using Flyback.Core;

namespace Flyback.Editor.Shell;

/// <summary>Writes the file a save dialog handed back.</summary>
internal static class PickedFile
{
    /// <summary>
    /// Writes <paramref name="bytes"/> on a worker, whole or not at all where the file is on a
    /// desktop's disk. A phone and a page hand back one with no folder to write beside.
    /// </summary>
    public static async Task WriteAsync(IStorageFile file, byte[] bytes)
    {
        if ((OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
            && file.TryGetLocalPath() is { } path)
        {
            await Task.Run(() => WholeFile.Write(path, bytes));
            return;
        }

        await using var stream = await file.OpenWriteAsync();
        await stream.WriteAsync(bytes);
    }
}

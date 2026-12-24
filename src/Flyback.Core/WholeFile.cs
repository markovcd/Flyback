using System.Text;

namespace Flyback.Core;

/// <summary>Writes a file whole or not at all: beside the one it replaces, then swapped for it.</summary>
/// <remarks>
/// A full disk or a crash halfway leaves the old file as it was, and what is reading the old one
/// goes on reading it whole.
/// </remarks>
internal static class WholeFile
{
    private const string Prefix = "flyback-", Suffix = ".tmp";

    /// <summary>Writes <paramref name="text"/> as UTF-8.</summary>
    public static void Write(string path, string text) => Write(path, Encoding.UTF8.GetBytes(text));

    /// <inheritdoc cref="Write(string, Action{Stream})"/>
    public static void Write(string path, byte[] bytes) => Write(path, stream => stream.Write(bytes));

    /// <summary>Puts what <paramref name="write"/> writes at <paramref name="path"/>, in a folder that is there already.</summary>
    /// <exception cref="IOException">It could not be written, and what was there still is.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is read-only, or neither it nor its folder may be written.</exception>
    public static void Write(string path, Action<Stream> write)
    {
        // Standard output and the like are written to, never replaced.
        if (path.StartsWith("/dev/", StringComparison.Ordinal))
        {
            using var device = File.OpenWrite(path);
            write(device);
            return;
        }

        var file = new FileInfo(path);

        // A link stays one, and what it points at is what is written.
        if (file.LinkTarget is not null && file.ResolveLinkTarget(returnFinalTarget: true) is FileInfo pointed) file = pointed;

        if (file is { Exists: true, IsReadOnly: true }) throw new UnauthorizedAccessException($"'{file.Name}' is read-only.");

        var writing = Path.Combine(file.DirectoryName!, $"{Prefix}{Guid.NewGuid():N}{Suffix}");

        try
        {
            FileStream aside;

            try
            {
                aside = File.Create(writing);
            }
            catch (UnauthorizedAccessException) when (file.Exists)
            {
                // A folder that takes no new file may still hold one that can be written.
                using var over = file.Open(FileMode.Create, FileAccess.Write);
                write(over);
                return;
            }

            using (aside) write(aside);

            Swap(writing, file);
        }
        catch
        {
            Forget(writing);
            throw;
        }
    }

    /// <summary>Deletes what a crash left half written in <paramref name="folder"/> over an hour ago; a newer one may still be being written.</summary>
    public static void Sweep(string folder)
    {
        foreach (var left in Directory.EnumerateFiles(folder, $"{Prefix}*{Suffix}"))
            if (File.GetLastWriteTimeUtc(left) < DateTime.UtcNow.AddHours(-1)) Forget(left);
    }

    private static void Swap(string writing, FileInfo file)
    {
        if (!file.Exists)
        {
            File.Move(writing, file.FullName, overwrite: true);
            return;
        }

        if (OperatingSystem.IsWindows())
        {
            // The one swap allowed over a file something is still reading. A drive that has no such swap takes the move.
            try
            {
                File.Replace(writing, file.FullName, destinationBackupFileName: null);
                return;
            }
            catch (IOException)
            {
            }
        }
        else if (File.GetUnixFileMode(writing) != file.UnixFileMode)
        {
            File.SetUnixFileMode(writing, file.UnixFileMode);
        }

        File.Move(writing, file.FullName, overwrite: true);
    }

    /// <summary>Deletes what was half written, which is nothing to fail over.</summary>
    private static void Forget(string writing)
    {
        try
        {
            File.Delete(writing);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}

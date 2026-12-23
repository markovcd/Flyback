using Avalonia.Platform.Storage;
using Flyback.Editor.Shell;

namespace Flyback.Editor.Tests.PluginPackages;

/// <summary>A file picker that answers with one file, or as if it was shut with none.</summary>
internal sealed class OneFilePicker(IStorageFile? file) : IFilePickers
{
    public Task<IStorageFile?> FromPath(string path) => Task.FromResult<IStorageFile?>(null);

    public Task<IReadOnlyList<IStorageFile>> Open(FilePickerOpenOptions options) =>
        Task.FromResult<IReadOnlyList<IStorageFile>>(file is null ? [] : [file]);

    public Task<IStorageFile?> Save(FilePickerSaveOptions options) => Task.FromResult<IStorageFile?>(null);

    public Task<IReadOnlyList<IStorageFolder>> OpenFolder(FolderPickerOpenOptions options) =>
        Task.FromResult<IReadOnlyList<IStorageFolder>>([]);
}

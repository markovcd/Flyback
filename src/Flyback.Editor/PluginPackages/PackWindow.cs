using Avalonia;
using Avalonia.Controls;
using Flyback.Editor.Controls;
using Flyback.Editor.Notices;
using Flyback.Ui.Controls;

namespace Flyback.Editor.PluginPackages;

/// <summary>The packs installed here and the ones the preset site shares, where plugins are not installed: in a page and on a phone.</summary>
internal sealed class PackWindow(PackSections sections, IDialog dialog) : IReactTo<PacksAsked>
{
    public Task On(PacksAsked notice) => ShowAsync();

    public async Task ShowAsync()
    {
        if (sections.Installed() is not { } installed) return;

        var search = new TextBox
        {
            Name = "pack-filter",
            PlaceholderText = "Search packs by name or module",
            FontSize = Text.Body,
            Margin = new Thickness(16, 8, 16, 2),
        };

        using var shared = sections.Shared(search);

        if (shared is not null) _ = shared.AskAsync();

        await dialog.Show("Packs", PackPage.Of(installed, shared), shared is null ? null : search, fill: true);
    }
}

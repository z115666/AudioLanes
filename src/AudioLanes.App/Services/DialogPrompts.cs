using AudioLanes.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AudioLanes.App;

/// <summary>ContentDialog-based implementation of <see cref="IUserPrompts"/>.</summary>
internal sealed class DialogPrompts(Window window) : IUserPrompts
{
    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = window.Content.XamlRoot,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = confirmText,
            CloseButtonText = cancelText,
            DefaultButton = ContentDialogButton.Close, // destructive action is never the default
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}

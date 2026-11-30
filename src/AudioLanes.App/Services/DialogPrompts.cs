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

    public async Task<string?> PromptTextAsync(string title, string message, string initialText, string confirmText, string cancelText)
    {
        var box = new TextBox { Text = initialText, MaxLength = 40, AcceptsReturn = false };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(box);
        var dialog = new ContentDialog
        {
            XamlRoot = window.Content.XamlRoot,
            Title = title,
            Content = panel,
            PrimaryButtonText = confirmText,
            CloseButtonText = cancelText,
            DefaultButton = ContentDialogButton.Primary,
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? box.Text : null;
    }
}

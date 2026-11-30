namespace AudioLanes.Presentation;

/// <summary>UI-agnostic dialogs.</summary>
public interface IUserPrompts
{
    Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText);

    /// <summary>Asks for a short text; returns null when cancelled.</summary>
    Task<string?> PromptTextAsync(string title, string message, string initialText, string confirmText, string cancelText);
}

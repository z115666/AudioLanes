namespace AudioLanes.Presentation;

/// <summary>UI-agnostic confirmation dialogs.</summary>
public interface IUserPrompts
{
    Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText);
}

namespace SasCodeHub.Services;

/// <summary>Toast tones the pages can ask the shell to show.</summary>
public enum UiToastKind
{
    Success,
    Info,
    Warning,
    Error
}

/// <summary>Lets pages send toasts without holding a reference to the shell component.</summary>
public static class UiFeedback
{
    public static event Action<string, string?, UiToastKind>? Requested;

    public static void Success(string title, string? description = null) =>
        Requested?.Invoke(title, description, UiToastKind.Success);

    public static void Info(string title, string? description = null) =>
        Requested?.Invoke(title, description, UiToastKind.Info);

    public static void Warning(string title, string? description = null) =>
        Requested?.Invoke(title, description, UiToastKind.Warning);

    public static void Error(string title, string? description = null) =>
        Requested?.Invoke(title, description, UiToastKind.Error);
}

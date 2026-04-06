/// <summary>
/// Abstraction for book interaction input.
/// Implement this for each input mode (desktop mouse, VR controllers, hand tracking).
/// </summary>
public interface IBookInteractor
{
    bool TurnPageForward { get; }
    bool TurnPageBackward { get; }
    bool ToggleOpen { get; }

    /// <summary>
    /// Whether this interactor is currently dragging a page (for manual page turn).
    /// </summary>
    bool IsDragging { get; }

    /// <summary>
    /// Normalized drag position across the book surface (0 = left edge, 1 = right edge).
    /// Only meaningful when IsDragging is true.
    /// </summary>
    float DragNormalizedX { get; }

    /// <summary>
    /// True on the frame dragging begins.
    /// </summary>
    bool DragStarted { get; }

    /// <summary>
    /// True on the frame dragging ends.
    /// </summary>
    bool DragEnded { get; }
}

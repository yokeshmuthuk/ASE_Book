using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Desktop input — lives on BookManager (scene object), NOT on each book.
/// Raycasts to detect which book the mouse is hovering and provides input for it.
/// - E key: turn page forward
/// - Q key: turn page backward
/// - Middle click: open/close
/// - F key: toggle focus mode (camera moves to book / returns)
/// - Escape: exit focus mode
/// </summary>
public class DesktopBookInteractor : MonoBehaviour, IBookInteractor
{
    [Header("Raycasting")]
    [SerializeField] private LayerMask bookLayer = ~0;

    [Header("Focus Mode")]
    [Tooltip("How far the camera sits from the book when focused.")]
    [SerializeField] private float focusDistance = 1.5f;
    [Tooltip("Height offset so the camera looks slightly down at the book.")]
    [SerializeField] private float focusHeightOffset = 0.5f;
    [SerializeField] private float focusMoveSpeed = 5.0f;

    // IBookInteractor — only valid for the currently hovered book
    public bool TurnPageForward => turnForwardThisFrame;
    public bool TurnPageBackward => turnBackwardThisFrame;
    public bool ToggleOpen => toggleOpenThisFrame;
    public bool IsDragging => isDragging;
    public float DragNormalizedX => dragNormalizedX;
    public bool DragStarted => dragStartedThisFrame;
    public bool DragEnded => dragEndedThisFrame;

    /// <summary>
    /// The Book currently under the mouse (or focused). Null if none.
    /// BookController uses this to know which book to apply input to.
    /// </summary>
    public Book ActiveBook { get; private set; }

    private bool turnForwardThisFrame;
    private bool turnBackwardThisFrame;
    private bool toggleOpenThisFrame;

    private bool isDragging;
    private float dragNormalizedX;
    private bool dragStartedThisFrame;
    private bool dragEndedThisFrame;

    private Camera sceneCamera;

    // Focus mode — camera moves, book stays
    private bool isFocused;
    private Transform focusedBookTransform;
    private Vector3 originalCamPosition;
    private Quaternion originalCamRotation;
    private Vector3 focusCamTargetPosition;
    private Quaternion focusCamTargetRotation;
    private bool isMovingToFocus;
    private bool isMovingBack;
    private BookAnnotationUI annotationUI;

    private void Start()
    {
        sceneCamera = Camera.main;
        annotationUI = FindFirstObjectByType<BookAnnotationUI>();
    }

    private void Update()
    {
        turnForwardThisFrame = false;
        turnBackwardThisFrame = false;
        toggleOpenThisFrame = false;
        dragStartedThisFrame = false;
        dragEndedThisFrame = false;

        if (Mouse.current == null || sceneCamera == null) return;

        // Don't process any input until at least one book exists in the scene
        if (FindFirstObjectByType<BookIdentity>() == null)
        {
            ActiveBook = null;
            return;
        }

        // Block all keyboard input while notes panel is open
        bool notesOpen = annotationUI != null && annotationUI.NotesPanelOpen;

        // Find which book the mouse is over
        UpdateHoveredBook();

        if (!notesOpen)
        {
            // Focus mode toggle
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                if (isFocused)
                    ExitFocusMode();
                else if (ActiveBook != null)
                    EnterFocusMode();
            }

            // Escape exits focus mode (only when notes panel is closed)
            if (isFocused && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                ExitFocusMode();
        }

        UpdateFocusMovement();

        // No active book — nothing to do
        if (ActiveBook == null) return;

        if (!notesOpen)
        {
            // Page turning: E = forward, Q = backward
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                turnForwardThisFrame = true;

            if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
                turnBackwardThisFrame = true;

            // Middle click: open/close
            if (Mouse.current.middleButton.wasPressedThisFrame)
                toggleOpenThisFrame = true;
        }
    }

    private void UpdateHoveredBook()
    {
        // If focused, keep the focused book active
        if (isFocused) return;

        ActiveBook = null;
        var ray = sceneCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, bookLayer))
        {
            var identity = hit.collider.GetComponentInParent<BookIdentity>();
            if (identity != null)
                ActiveBook = identity.Book;
        }
    }

    private void EnterFocusMode()
    {
        if (ActiveBook == null || ActiveBook.BookInstance == null) return;

        isFocused = true;
        focusedBookTransform = ActiveBook.BookInstance.transform;

        originalCamPosition = sceneCamera.transform.position;
        originalCamRotation = sceneCamera.transform.rotation;

        Vector3 bookPos = focusedBookTransform.position;

        // Place camera in front of the book's readable side (opposite of forward)
        focusCamTargetPosition = bookPos - focusedBookTransform.forward * focusDistance + Vector3.up * focusHeightOffset;
        focusCamTargetRotation = Quaternion.LookRotation(bookPos - focusCamTargetPosition, Vector3.up);

        isMovingToFocus = true;
        isMovingBack = false;
    }

    private void ExitFocusMode()
    {
        isFocused = false;
        focusedBookTransform = null;

        isMovingToFocus = false;
        isMovingBack = true;
    }

    private void UpdateFocusMovement()
    {
        if (isMovingToFocus)
        {
            sceneCamera.transform.position = Vector3.Lerp(sceneCamera.transform.position, focusCamTargetPosition, Time.deltaTime * focusMoveSpeed);
            sceneCamera.transform.rotation = Quaternion.Slerp(sceneCamera.transform.rotation, focusCamTargetRotation, Time.deltaTime * focusMoveSpeed);

            if (Vector3.Distance(sceneCamera.transform.position, focusCamTargetPosition) < 0.01f)
            {
                sceneCamera.transform.position = focusCamTargetPosition;
                sceneCamera.transform.rotation = focusCamTargetRotation;
                isMovingToFocus = false;
            }
        }
        else if (isMovingBack)
        {
            sceneCamera.transform.position = Vector3.Lerp(sceneCamera.transform.position, originalCamPosition, Time.deltaTime * focusMoveSpeed);
            sceneCamera.transform.rotation = Quaternion.Slerp(sceneCamera.transform.rotation, originalCamRotation, Time.deltaTime * focusMoveSpeed);

            if (Vector3.Distance(sceneCamera.transform.position, originalCamPosition) < 0.01f)
            {
                sceneCamera.transform.position = originalCamPosition;
                sceneCamera.transform.rotation = originalCamRotation;
                isMovingBack = false;
            }
        }
    }

    private void UpdateDragPosition()
    {
        var ray = sceneCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, bookLayer))
        {
            var collider = hit.collider as BoxCollider;
            if (collider != null)
            {
                dragNormalizedX = (hit.point.x + (collider.size.x / 2f)) / collider.size.x;
                dragNormalizedX = Mathf.Clamp01(dragNormalizedX);
                return;
            }
        }

        var viewport = sceneCamera.ScreenToViewportPoint(Mouse.current.position.ReadValue());
        dragNormalizedX = viewport.x >= 0.5f ? 1f : 0f;
    }
}

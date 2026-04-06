using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using echo17.EndlessBook;

/// <summary>
/// VR input implementation for book interaction.
/// - Grip: grab/move the book
/// - Right trigger: turn page forward
/// - A button: turn page backward
/// - B button: open/close the book
/// Highlighter (in BookAnnotationUI): Y button = toggle, Left trigger = draw
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class VRBookInteractor : MonoBehaviour, IBookInteractor
{
    [Header("Page Turn Zones")]
    [SerializeField] private BoxCollider rightPageZone;
    [SerializeField] private BoxCollider leftPageZone;

    [Header("Settings")]
    [SerializeField] private float dragStopSpeed = 0.3f;

    public bool TurnPageForward => turnForwardThisFrame;
    public bool TurnPageBackward => turnBackwardThisFrame;
    public bool ToggleOpen => toggleOpenThisFrame;

    public bool IsDragging => isDragging;
    public float DragNormalizedX => dragNormalizedX;
    public bool DragStarted => dragStartedThisFrame;
    public bool DragEnded => dragEndedThisFrame;

    private bool turnForwardThisFrame;
    private bool turnBackwardThisFrame;
    private bool toggleOpenThisFrame;
    private bool isDragging;
    private float dragNormalizedX;
    private bool dragStartedThisFrame;
    private bool dragEndedThisFrame;

    private XRGrabInteractable grabInteractable;
    private bool isHovered;

    // Input actions created in code
    private InputAction triggerInputAction;
    private InputAction openBookInputAction;
    private InputAction turnBackwardInputAction;

    private void Awake()
    {
        grabInteractable = GetComponent<XRGrabInteractable>();

        // Keep the book kinematic at all times — no gravity, no physics takeover
        grabInteractable.movementType = XRBaseInteractable.MovementType.Kinematic;
        grabInteractable.throwOnDetach = false;

        // Hover = controller ray pointing at book (no grab needed)
        grabInteractable.hoverEntered.AddListener(OnHoverEnter);
        grabInteractable.hoverExited.AddListener(OnHoverExit);

        // Right trigger — turn page forward
        triggerInputAction = new InputAction("BookPageTurn", InputActionType.Button);
        triggerInputAction.AddBinding("<XRController>{RightHand}/triggerPressed");

        // A button (primaryButton) — turn page backward
        turnBackwardInputAction = new InputAction("BookPageBack", InputActionType.Button);
        turnBackwardInputAction.AddBinding("<XRController>{RightHand}/primaryButton");
        turnBackwardInputAction.AddBinding("<XRController>{LeftHand}/primaryButton");

        // B button (secondaryButton) — open/close
        openBookInputAction = new InputAction("BookOpenClose", InputActionType.Button);
        openBookInputAction.AddBinding("<XRController>{RightHand}/secondaryButton");
        openBookInputAction.AddBinding("<XRController>{LeftHand}/secondaryButton");
    }

    private void OnEnable()
    {
        triggerInputAction.Enable();
        triggerInputAction.performed += OnTriggerPressed;

        turnBackwardInputAction.Enable();
        turnBackwardInputAction.performed += OnTurnBackwardPressed;

        openBookInputAction.Enable();
        openBookInputAction.performed += OnOpenBookPressed;
    }

    private void OnDisable()
    {
        triggerInputAction.performed -= OnTriggerPressed;
        triggerInputAction.Disable();

        turnBackwardInputAction.performed -= OnTurnBackwardPressed;
        turnBackwardInputAction.Disable();

        openBookInputAction.performed -= OnOpenBookPressed;
        openBookInputAction.Disable();
    }

    private void OnDestroy()
    {
        if (grabInteractable != null)
        {
            grabInteractable.hoverEntered.RemoveListener(OnHoverEnter);
            grabInteractable.hoverExited.RemoveListener(OnHoverExit);
        }

        triggerInputAction?.Dispose();
        turnBackwardInputAction?.Dispose();
        openBookInputAction?.Dispose();
    }

    private void LateUpdate()
    {
        turnForwardThisFrame = false;
        turnBackwardThisFrame = false;
        toggleOpenThisFrame = false;
        dragStartedThisFrame = false;
        dragEndedThisFrame = false;
    }

    /// <summary>
    /// B button pressed while pointing at book — toggle open/close.
    /// </summary>
    private void OnOpenBookPressed(InputAction.CallbackContext ctx)
    {
        if (!isHovered) return;
        toggleOpenThisFrame = true;
    }

    /// <summary>
    /// Trigger pressed while pointing at book — turn page forward.
    /// </summary>
    private void OnTriggerPressed(InputAction.CallbackContext ctx)
    {
        if (!isHovered) return;
        turnForwardThisFrame = true;
    }

    /// <summary>
    /// A button pressed while pointing at book — turn page backward.
    /// </summary>
    private void OnTurnBackwardPressed(InputAction.CallbackContext ctx)
    {
        if (!isHovered) return;
        turnBackwardThisFrame = true;
    }

    private void OnHoverEnter(HoverEnterEventArgs args)
    {
        isHovered = true;
    }

    private void OnHoverExit(HoverExitEventArgs args)
    {
        if (grabInteractable.interactorsHovering.Count == 0)
            isHovered = false;
    }

    public void OnRightPagePoke()
    {
        turnForwardThisFrame = true;
    }

    public void OnLeftPagePoke()
    {
        turnBackwardThisFrame = true;
    }

    public void BeginPageDrag(Vector3 startWorldPos)
    {
        isDragging = true;
        dragStartedThisFrame = true;
    }

    public void UpdatePageDrag(Vector3 currentWorldPos)
    {
        if (!isDragging) return;

        Vector3 localPos = transform.InverseTransformPoint(currentWorldPos);
        var bookCollider = GetComponent<BoxCollider>();
        if (bookCollider != null)
        {
            dragNormalizedX = (localPos.x + (bookCollider.size.x / 2f)) / bookCollider.size.x;
            dragNormalizedX = Mathf.Clamp01(dragNormalizedX);
        }
    }

    public void EndPageDrag()
    {
        if (!isDragging) return;
        isDragging = false;
        dragEndedThisFrame = true;
    }
}

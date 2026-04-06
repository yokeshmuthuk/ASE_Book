using echo17.EndlessBook;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central orchestrator for the book system.
/// Manages book request and render queues, instantiates book prefabs,
/// and wires up the controller + renderer.
/// </summary>
public class BookSystem : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("Max queue items processed per frame.")]
    [SerializeField] private int maxRequestsPerFrame = 30;

    [Header("Prefab")]
    [SerializeField] private GameObject bookPrefab;

    [Header("Spawn Settings")]
    [Tooltip("The transform above which the book will spawn (e.g. a cube). If null, falls back to camera-based positioning.")]
    [SerializeField] private Transform spawnAnchor;
    [SerializeField] private float spawnHeightOffset = 0.5f;
    [SerializeField] private float bookScale = 1.0f;

    // Queues
    private Queue<string> requestQueue;
    private Queue<Book> renderQueue;

    // Subsystems
    private BookRepository bookRepo;
    private BookController bookController;
    private BookRenderer bookRenderer;

    private void Awake()
    {
        bookRepo = gameObject.AddComponent<BookRepository>();

        if (bookPrefab == null)
            bookPrefab = Resources.Load<GameObject>("BookSystem/Prefabs/Book");

        requestQueue = new Queue<string>();
        renderQueue = new Queue<Book>();
    }

    private void Start()
    {
        bookController = FindFirstObjectByType<BookController>();
        bookRenderer = FindFirstObjectByType<BookRenderer>();
    }

    private void Update()
    {
        ProcessQueue(requestQueue, maxRequestsPerFrame, request => bookRepo.RequestBook(request));
        ProcessQueue(renderQueue, maxRequestsPerFrame, book => bookRenderer.DisplayCurrent(book));
    }

    private void ProcessQueue<T>(Queue<T> queue, int maxPerFrame, System.Action<T> action)
    {
        int count = Mathf.Min(maxPerFrame, queue.Count);
        for (int i = 0; i < count; i++)
            action(queue.Dequeue());
    }

    public void AddRenderRequest(Book book)
    {
        renderQueue.Enqueue(book);
    }

    public void AddBookRequest(string bookRequest)
    {
        requestQueue.Enqueue(bookRequest);
    }

    /// <summary>
    /// Instantiate a 3D book, attach interactor components, and wire everything up.
    /// Automatically adds VRBookInteractor if XR is active, otherwise DesktopBookInteractor.
    /// </summary>
    public void ProcessBookRequest(Book book)
    {
        Vector3 spawnPos;
        if (spawnAnchor != null)
        {
            spawnPos = spawnAnchor.position + Vector3.up * spawnHeightOffset;
        }
        else
        {
            Camera cam = Camera.main;
            Vector3 viewportCenter = new Vector3(0.5f, 0.4f, 3.5f);
            spawnPos = cam.ViewportToWorldPoint(viewportCenter);
            spawnPos.y += spawnHeightOffset;
        }

        GameObject bookObj = Instantiate(bookPrefab, spawnPos, Quaternion.identity);
        bookObj.transform.localScale = Vector3.one * bookScale;

        EndlessBook endlessBook = bookObj.GetComponent<EndlessBook>();
        book.SetBookInstance(endlessBook);

        // Link this GameObject back to its Book data
        var identity = bookObj.AddComponent<BookIdentity>();
        identity.Init(book);

        // Make the book physically interactive
        SetupPhysics(bookObj);

        // Attach the appropriate interactor based on platform
        AttachInteractor(bookObj);

        bookController.SetBook(book);
        bookRenderer.DisplayCurrent(book);
    }

    /// <summary>
    /// Ensures the book has a Rigidbody and collider for interaction.
    /// </summary>
    private void SetupPhysics(GameObject bookObj)
    {
        var rb = bookObj.GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = bookObj.AddComponent<Rigidbody>();
        }
        rb.useGravity = false;
        rb.isKinematic = true;

        // Expand the BoxCollider to cover both left and right pages when the book is open.
        // The prefab collider is offset to cover only the right page — center it and double the width.
        var box = bookObj.GetComponent<BoxCollider>();
        if (box != null)
        {
            box.center = new Vector3(0f, box.center.y, box.center.z);
            box.size = new Vector3(box.size.x * 2f, box.size.y, box.size.z);
        }
    }

    /// <summary>
    /// Attaches VRBookInteractor if XR is running, otherwise DesktopBookInteractor.
    /// </summary>
    private void AttachInteractor(GameObject bookObj)
    {
        bool xrActive = UnityEngine.XR.XRSettings.isDeviceActive;

        if (xrActive)
        {
            // VR mode: add XRGrabInteractable + VRBookInteractor
            var grab = bookObj.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab == null)
                grab = bookObj.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();

            // Keep book kinematic at all times — no gravity, no physics changes, no throw
            grab.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Kinematic;
            grab.throwOnDetach = false;

            if (bookObj.GetComponent<VRBookInteractor>() == null)
                bookObj.AddComponent<VRBookInteractor>();
        }
        // Desktop mode: DesktopBookInteractor lives on BookManager (scene object),
        // not on each book. No per-book component needed.
    }
}

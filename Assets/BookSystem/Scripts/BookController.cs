using UnityEngine;
using UnityEngine.InputSystem;
using echo17.EndlessBook;
using System.Collections.Generic;

/// <summary>
/// Drives books using their IBookInteractor (VR: per-book, Desktop: shared scene-level).
/// Supports multiple books — automatically responds to whichever book
/// the user is currently interacting with.
/// </summary>
public class BookController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BookSystem bookSystem;

    [Header("Page Turn Settings")]
    [Tooltip("Time in seconds for a single animated page turn.")]
    [SerializeField] private float pageTurnSpeed = 0.4f;
    [Tooltip("Speed for completing a drag-to-turn animation after release.")]
    [SerializeField] private float dragStopSpeed = 0.3f;
    [Tooltip("If true, a dragged page reverses if not past the midpoint.")]
    [SerializeField] private bool reverseIfNotMidway = true;

    private List<Book> trackedBooks = new List<Book>();
    private Book draggingBook;
    private DesktopBookInteractor desktopInteractor;

    private void Start()
    {
        if (bookSystem == null)
            bookSystem = FindFirstObjectByType<BookSystem>();

        desktopInteractor = FindFirstObjectByType<DesktopBookInteractor>();
    }

    /// <summary>
    /// Register a book so the controller responds to its interactor.
    /// </summary>
    public void SetBook(Book book)
    {
        if (book != null && !trackedBooks.Contains(book))
            trackedBooks.Add(book);
    }

    private void Update()
    {
        trackedBooks.RemoveAll(b => b == null || b.BookInstance == null);

        // Desktop mode: single shared interactor tells us which book is active
        if (desktopInteractor != null && desktopInteractor.ActiveBook != null)
        {
            var activeBook = desktopInteractor.ActiveBook;
            if (trackedBooks.Contains(activeBook))
                ProcessBook(activeBook, desktopInteractor);
            return;
        }

        // VR mode: each book has its own interactor
        for (int i = 0; i < trackedBooks.Count; i++)
        {
            var book = trackedBooks[i];
            var interactor = book.BookInstance.GetComponent<IBookInteractor>();
            if (interactor != null)
                ProcessBook(book, interactor);
        }
    }

    private void ProcessBook(Book book, IBookInteractor interactor)
    {
        var endlessBook = book.BookInstance;
        if (endlessBook == null) return;

        // Open / Close
        if (interactor.ToggleOpen)
        {
            book.ToggleBookOpening();
            bookSystem.AddRenderRequest(book);
            return;
        }

        // Only allow page interaction when book is open
        if (endlessBook.CurrentState != EndlessBook.StateEnum.OpenMiddle) return;

        // Manual drag-to-turn
        if (interactor.DragStarted && !endlessBook.IsTurningPages && !endlessBook.IsDraggingPage)
        {
            var direction = interactor.DragNormalizedX > 0.5f
                ? Page.TurnDirectionEnum.TurnForward
                : Page.TurnDirectionEnum.TurnBackward;

            if (endlessBook.TurnPageDragStart(direction))
                draggingBook = book;
        }

        if (draggingBook == book && interactor.IsDragging)
        {
            endlessBook.TurnPageDrag(interactor.DragNormalizedX);
        }

        if (draggingBook == book && interactor.DragEnded)
        {
            bool shouldReverse = reverseIfNotMidway && endlessBook.TurnPageDragNormalizedTime < 0.5f;
            endlessBook.TurnPageDragStop(dragStopSpeed, (left, right) =>
            {
                book.SyncPageIndex(left);
                bookSystem.AddRenderRequest(book);
            }, reverse: shouldReverse);
            draggingBook = null;
        }

        // Quick page turns
        bool isDraggingThis = draggingBook == book;
        if (!isDraggingThis && !endlessBook.IsTurningPages && !endlessBook.IsDraggingPage)
        {
            if (interactor.TurnPageForward && !endlessBook.IsLastPageGroup)
            {
                book.TurnPage(true);
                endlessBook.TurnForward(pageTurnSpeed);
                bookSystem.AddRenderRequest(book);
            }
            else if (interactor.TurnPageBackward && !endlessBook.IsFirstPageGroup)
            {
                book.TurnPage(false);
                endlessBook.TurnBackward(pageTurnSpeed);
                bookSystem.AddRenderRequest(book);
            }
        }
    }
}

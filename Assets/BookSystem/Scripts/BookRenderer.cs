using UnityEngine;
using TMPro;
using System.Collections.Generic;
using System;

/// <summary>
/// Renders book text content onto RenderTextures via offscreen cameras + TextMeshPro.
/// After rendering text, composites any annotation drawings on top.
/// </summary>
public class BookRenderer : MonoBehaviour
{
    [Header("Render System")]
    [SerializeField] private string renderingSystemPrefabPath = "BookSystem/Prefabs/BookRenderSystem";

    [Header("Text Formatting")]
    [SerializeField] private float titleFontSize = 20f;

    // Text areas: [0] cover, [1] left page, [2] right page
    private List<TextMeshPro> pages;

    // Cameras: [0] cover, [1] left page, [2] right page
    private List<Camera> cameras;

    // Material for blitting annotation textures on top of pages
    private Material annotationBlitMaterial;

    private void Awake()
    {
        var prefab = Resources.Load<GameObject>(renderingSystemPrefabPath);
        Debug.Assert(prefab != null, "[BookRenderer] BookRenderSystem prefab not found at: " + renderingSystemPrefabPath);

        var renderSystem = Instantiate(prefab, Vector3.up * 1000f, Quaternion.identity);
        renderSystem.name = "BookRenderSystem";

        cameras = new List<Camera>
        {
            renderSystem.transform.Find("CoverCamera")?.GetComponent<Camera>(),
            renderSystem.transform.Find("PageCamera-Left")?.GetComponent<Camera>(),
            renderSystem.transform.Find("PageCamera-Right")?.GetComponent<Camera>()
        };

        for (int i = 0; i < cameras.Count; i++)
        {
            if (cameras[i] == null)
            {
                string[] names = { "CoverCamera", "PageCamera-Left", "PageCamera-Right" };
                cameras[i] = GameObject.Find(names[i])?.GetComponent<Camera>();
            }
        }

        foreach (var cam in cameras)
        {
            if (cam == null) continue;
            cam.enabled = false;
            EnsureURPCameraData(cam);

            var listener = cam.GetComponent<AudioListener>();
            if (listener != null)
                Destroy(listener);
        }

        pages = new List<TextMeshPro>();
        string[] contentNames = { "CoverContent", "PageContent-Left", "PageContent-Right" };
        foreach (var contentName in contentNames)
        {
            var tmp = renderSystem.transform.Find(contentName)?.GetComponent<TextMeshPro>();
            if (tmp == null)
                tmp = GameObject.Find(contentName)?.GetComponent<TextMeshPro>();
            pages.Add(tmp);
        }

        // Create a simple transparent blit shader for annotation overlay
        CreateAnnotationBlitMaterial();
    }

    /// <summary>
    /// Render the current page spread, cover title, and annotation overlays.
    /// </summary>
    public void DisplayCurrent(Book book)
    {
        Tuple<string, string> pageContent = book.GetPageText();
        if (pageContent == null) return;

        // Update text content
        if (pages[0] != null)
        {
            pages[0].text = book.title ?? "";
            pages[0].fontSize = titleFontSize;
            pages[0].enableAutoSizing = false;
        }

        if (pages[1] != null)
        {
            pages[1].text = pageContent.Item1 ?? "";
            pages[1].fontSize = book.fontSize;
            pages[1].enableAutoSizing = false;
        }

        if (pages[2] != null)
        {
            pages[2].text = pageContent.Item2 ?? "";
            pages[2].fontSize = book.fontSize;
            pages[2].enableAutoSizing = false;
        }

        // Render text to page textures
        for (int i = 0; i < cameras.Count; i++)
        {
            if (cameras[i] == null || i >= book.renderTextures.Count) continue;
            cameras[i].targetTexture = book.renderTextures[i];
            cameras[i].Render();
        }

        // Composite annotation textures on top of left and right pages
        CompositeAnnotation(book.renderTextures[1], book.title, book.activePage);      // left page
        CompositeAnnotation(book.renderTextures[2], book.title, book.activePage + 1);  // right page
    }

    /// <summary>
    /// Blit the annotation texture on top of the page RenderTexture.
    /// </summary>
    private void CompositeAnnotation(RenderTexture pageRT, string bookTitle, int pageIndex)
    {
        if (!BookAnnotationStore.HasAnnotations(bookTitle, pageIndex)) return;

        var annotationTex = BookAnnotationStore.GetTexture(bookTitle, pageIndex);
        if (annotationTex == null) return;

        // Draw the annotation texture on top of the existing page render
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = pageRT;

        GL.PushMatrix();
        GL.LoadPixelMatrix(0, pageRT.width, pageRT.height, 0);

        // Draw annotation with transparency
        if (annotationBlitMaterial != null)
        {
            annotationBlitMaterial.mainTexture = annotationTex;
            annotationBlitMaterial.SetPass(0);
        }

        Graphics.DrawTexture(new Rect(0, 0, pageRT.width, pageRT.height), annotationTex);

        GL.PopMatrix();
        RenderTexture.active = prev;
    }

    private void CreateAnnotationBlitMaterial()
    {
        // Use a built-in transparent shader for the overlay
        Shader shader = Shader.Find("UI/Default");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader != null)
            annotationBlitMaterial = new Material(shader);
    }

    private void EnsureURPCameraData(Camera cam)
    {
        var urpCamType = System.Type.GetType(
            "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        if (urpCamType == null) return;

        var existing = cam.GetComponent(urpCamType);
        if (existing == null)
            cam.gameObject.AddComponent(urpCamType);
    }
}

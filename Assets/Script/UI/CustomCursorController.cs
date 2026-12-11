using System.Collections.Generic;
using UnityEngine;

/// <summary>Applies the game's default and interactive pointer textures across scene transitions.</summary>
public sealed class CustomCursorController : MonoBehaviour
{
    private static readonly Vector2 SystemCursorHotspot = Vector2.zero;

    public static CustomCursorController Instance { get; private set; }

    [Header("Cursor Textures")]
    [SerializeField] private Texture2D defaultCursorTexture;
    [SerializeField] private Texture2D pointerCursorTexture;

    [Header("Hotspots (pixels from texture top-left)")]
    [SerializeField] private Vector2 defaultCursorHotspot = Vector2.zero;
    [SerializeField] private Vector2 pointerCursorHotspot = Vector2.zero;

    [Header("Cursor Rendering")]
    [SerializeField] private CursorMode cursorMode = CursorMode.Auto;

    private readonly HashSet<CursorHoverTarget> hoveredTargets = new HashSet<CursorHoverTarget>();
    private bool isApplicationFocused = true;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        Cursor.visible = true;
        ApplyCursor();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        isApplicationFocused = hasFocus;
        if (hasFocus && Instance == this)
        {
            ApplyCursor();
        }
    }

    private void OnDestroy()
    {
        if (Instance != this)
        {
            return;
        }

        hoveredTargets.Clear();
        Instance = null;
        Cursor.SetCursor(null, SystemCursorHotspot, cursorMode);
    }

    /// <summary>Updates whether a marked UI target is currently under the pointer.</summary>
    /// <param name="target">The pointer-hover component reporting its state.</param>
    /// <param name="isPointerOverTarget">True when the pointer entered; false when it exited or disabled.</param>
    public void SetPointerHover(CursorHoverTarget target, bool isPointerOverTarget)
    {
        if (target == null || Instance != this)
        {
            return;
        }

        bool changed = isPointerOverTarget
            ? hoveredTargets.Add(target)
            : hoveredTargets.Remove(target);

        if (changed)
        {
            ApplyCursor();
        }
    }

    private void ApplyCursor()
    {
        if (Instance != this || !isApplicationFocused)
        {
            return;
        }

        bool isHoveringInteractiveTarget = hoveredTargets.Count > 0;
        Texture2D cursorTexture = isHoveringInteractiveTarget ? pointerCursorTexture : defaultCursorTexture;
        Vector2 hotspot = isHoveringInteractiveTarget ? pointerCursorHotspot : defaultCursorHotspot;

        Cursor.visible = true;
        Cursor.SetCursor(cursorTexture, hotspot, cursorMode);
    }
}

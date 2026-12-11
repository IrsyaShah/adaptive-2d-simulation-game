using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Brings a desktop window forward and optionally drags it within desktop bounds.
/// </summary>
public class DraggableDesktopWindow : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private readonly Vector3[] worldCorners = new Vector3[4];
    private RectTransform windowRoot;
    private RectTransform desktopBounds;
    private RectTransform borderTop;
    private RectTransform borderBottom;
    private RectTransform borderLeft;
    private RectTransform borderRight;
    private DesktopApplicationsController windowManager;
    private Vector2 pointerStartLocalPosition;
    private Vector2 windowStartAnchoredPosition;
    private bool allowDragging;
    private bool isDragging;

    /// <summary>
    /// Configures the window using the desktop's standard Border hierarchy when callers use the legacy signature.
    /// </summary>
    /// <param name="windowRoot">The window RectTransform that receives position changes.</param>
    /// <param name="desktopBounds">The desktop Canvas RectTransform used as the coordinate space.</param>
    /// <param name="windowManager">The desktop controller used to bring the window forward.</param>
    /// <param name="allowDragging">Whether pointer drag events can move the window.</param>
    public void Configure(
        RectTransform windowRoot,
        RectTransform desktopBounds,
        DesktopApplicationsController windowManager,
        bool allowDragging)
    {
        Configure(
            windowRoot,
            desktopBounds,
            FindFrameEdge(desktopBounds, "Border/BorderTop"),
            FindFrameEdge(desktopBounds, "Border/BorderBottom"),
            FindFrameEdge(desktopBounds, "Border/BorderLeft"),
            FindFrameEdge(desktopBounds, "Border/BorderRight"),
            windowManager,
            allowDragging);
    }

    private static RectTransform FindFrameEdge(RectTransform desktopBounds, string relativePath)
    {
        return desktopBounds == null ? null : desktopBounds.Find(relativePath) as RectTransform;
    }

    /// <summary>
    /// Configures the window root, frame bounds, focus manager, and dragging permission.
    /// </summary>
    /// <param name="windowRoot">The window RectTransform that receives position changes.</param>
    /// <param name="desktopBounds">The desktop Canvas RectTransform used as the coordinate space.</param>
    /// <param name="borderTop">The top frame edge defining the upper interior bound.</param>
    /// <param name="borderBottom">The bottom frame edge defining the lower interior bound.</param>
    /// <param name="borderLeft">The left frame edge defining the left interior bound.</param>
    /// <param name="borderRight">The right frame edge defining the right interior bound.</param>
    /// <param name="windowManager">The desktop controller used to bring the window forward.</param>
    /// <param name="allowDragging">Whether pointer drag events can move the window.</param>
    public void Configure(
        RectTransform windowRoot,
        RectTransform desktopBounds,
        RectTransform borderTop,
        RectTransform borderBottom,
        RectTransform borderLeft,
        RectTransform borderRight,
        DesktopApplicationsController windowManager,
        bool allowDragging)
    {
        this.windowRoot = windowRoot;
        this.desktopBounds = desktopBounds;
        this.borderTop = borderTop;
        this.borderBottom = borderBottom;
        this.borderLeft = borderLeft;
        this.borderRight = borderRight;
        this.windowManager = windowManager;
        this.allowDragging = allowDragging;
        isDragging = false;
    }

    /// <summary>
    /// Brings the configured window forward whenever its title bar receives a pointer press.
    /// </summary>
    /// <param name="eventData">Pointer event received by this title bar.</param>
    public void OnPointerDown(PointerEventData eventData)
    {
        if (windowRoot != null && windowManager != null)
        {
            windowManager.BringWindowToFront(windowRoot.gameObject);
        }
    }

    /// <summary>
    /// Caches the pointer and window positions at the beginning of an allowed drag.
    /// </summary>
    /// <param name="eventData">Pointer event received by this title bar.</param>
    public void OnBeginDrag(PointerEventData eventData)
    {
        isDragging = false;
        RectTransform parentRect = GetWindowParent();
        if (!allowDragging || windowRoot == null || parentRect == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint))
        {
            return;
        }

        pointerStartLocalPosition = localPoint;
        windowStartAnchoredPosition = windowRoot.anchoredPosition;
        isDragging = true;
    }

    /// <summary>
    /// Applies the parent-local pointer delta and clamps the window inside the visible frame.
    /// </summary>
    /// <param name="eventData">Pointer event received by this title bar.</param>
    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging || windowRoot == null)
        {
            return;
        }

        RectTransform parentRect = GetWindowParent();
        if (parentRect == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint))
        {
            return;
        }

        windowRoot.anchoredPosition = windowStartAnchoredPosition + localPoint - pointerStartLocalPosition;
        ClampWindowToDesktopBounds();
    }

    /// <summary>
    /// Stops moving the window when the pointer drag ends.
    /// </summary>
    /// <param name="eventData">Pointer event received by this title bar.</param>
    public void OnEndDrag(PointerEventData eventData)
    {
        isDragging = false;
    }

    private RectTransform GetWindowParent()
    {
        return windowRoot == null ? null : windowRoot.parent as RectTransform;
    }

    private void ClampWindowToDesktopBounds()
    {
        RectTransform parentRect = GetWindowParent();
        if (windowRoot == null || desktopBounds == null || parentRect == null)
        {
            return;
        }

        Rect bounds = GetUsableInteriorBounds();
        for (int iteration = 0; iteration < 3; iteration++)
        {
            windowRoot.GetWorldCorners(worldCorners);
            Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

            for (int cornerIndex = 0; cornerIndex < worldCorners.Length; cornerIndex++)
            {
                Vector3 localCorner = desktopBounds.InverseTransformPoint(worldCorners[cornerIndex]);
                minimum = Vector2.Min(minimum, new Vector2(localCorner.x, localCorner.y));
                maximum = Vector2.Max(maximum, new Vector2(localCorner.x, localCorner.y));
            }

            float horizontalCorrection = GetAxisCorrection(minimum.x, maximum.x, bounds.xMin, bounds.xMax);
            float verticalCorrection = GetAxisCorrection(minimum.y, maximum.y, bounds.yMin, bounds.yMax);
            if (Mathf.Approximately(horizontalCorrection, 0f) && Mathf.Approximately(verticalCorrection, 0f))
            {
                return;
            }

            Vector3 worldCorrection = desktopBounds.TransformVector(
                new Vector3(horizontalCorrection, verticalCorrection, 0f));
            Vector3 parentCorrection = parentRect.InverseTransformVector(worldCorrection);
            windowRoot.anchoredPosition += new Vector2(parentCorrection.x, parentCorrection.y);
        }
    }

    private Rect GetUsableInteriorBounds()
    {
        Rect fallbackBounds = desktopBounds.rect;
        if (borderTop == null || borderBottom == null || borderLeft == null || borderRight == null)
        {
            return fallbackBounds;
        }

        float xMin = GetFrameEdgeMaximumX(borderLeft);
        float xMax = GetFrameEdgeMinimumX(borderRight);
        float yMin = GetFrameEdgeMaximumY(borderBottom);
        float yMax = GetFrameEdgeMinimumY(borderTop);

        return xMin <= xMax && yMin <= yMax
            ? Rect.MinMaxRect(xMin, yMin, xMax, yMax)
            : fallbackBounds;
    }

    private float GetFrameEdgeMinimumX(RectTransform frameEdge)
    {
        frameEdge.GetWorldCorners(worldCorners);
        float minimumX = float.PositiveInfinity;
        for (int cornerIndex = 0; cornerIndex < worldCorners.Length; cornerIndex++)
        {
            Vector3 localCorner = desktopBounds.InverseTransformPoint(worldCorners[cornerIndex]);
            minimumX = Mathf.Min(minimumX, localCorner.x);
        }

        return minimumX;
    }

    private float GetFrameEdgeMaximumX(RectTransform frameEdge)
    {
        frameEdge.GetWorldCorners(worldCorners);
        float maximumX = float.NegativeInfinity;
        for (int cornerIndex = 0; cornerIndex < worldCorners.Length; cornerIndex++)
        {
            Vector3 localCorner = desktopBounds.InverseTransformPoint(worldCorners[cornerIndex]);
            maximumX = Mathf.Max(maximumX, localCorner.x);
        }

        return maximumX;
    }

    private float GetFrameEdgeMinimumY(RectTransform frameEdge)
    {
        frameEdge.GetWorldCorners(worldCorners);
        float minimumY = float.PositiveInfinity;
        for (int cornerIndex = 0; cornerIndex < worldCorners.Length; cornerIndex++)
        {
            Vector3 localCorner = desktopBounds.InverseTransformPoint(worldCorners[cornerIndex]);
            minimumY = Mathf.Min(minimumY, localCorner.y);
        }

        return minimumY;
    }

    private float GetFrameEdgeMaximumY(RectTransform frameEdge)
    {
        frameEdge.GetWorldCorners(worldCorners);
        float maximumY = float.NegativeInfinity;
        for (int cornerIndex = 0; cornerIndex < worldCorners.Length; cornerIndex++)
        {
            Vector3 localCorner = desktopBounds.InverseTransformPoint(worldCorners[cornerIndex]);
            maximumY = Mathf.Max(maximumY, localCorner.y);
        }

        return maximumY;
    }

    private static float GetAxisCorrection(float minimum, float maximum, float boundsMinimum, float boundsMaximum)
    {
        float windowExtent = maximum - minimum;
        float boundsExtent = boundsMaximum - boundsMinimum;
        if (windowExtent > boundsExtent)
        {
            return (boundsMinimum + boundsMaximum - minimum - maximum) * 0.5f;
        }

        if (minimum < boundsMinimum)
        {
            return boundsMinimum - minimum;
        }

        if (maximum > boundsMaximum)
        {
            return boundsMaximum - maximum;
        }

        return 0f;
    }
}


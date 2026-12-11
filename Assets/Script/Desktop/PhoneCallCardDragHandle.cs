using UnityEngine;

/// <summary>Configures the Phone Call handle to drag and focus its bounded desktop window.</summary>
public sealed class PhoneCallCardDragHandle : MonoBehaviour
{
    /// <summary>Configures the Phone Call panel to use the desktop's standard bounded dragging.</summary>
    /// <param name="targetPanelRoot">The SpamCall or Incall RectTransform to move.</param>
    /// <param name="desktopBounds">The root Canvas RectTransform used for desktop bounds.</param>
    /// <param name="borderTop">The desktop's upper frame edge.</param>
    /// <param name="borderBottom">The desktop's lower frame edge.</param>
    /// <param name="borderLeft">The desktop's left frame edge.</param>
    /// <param name="borderRight">The desktop's right frame edge.</param>
    /// <param name="windowManager">The desktop controller used to focus the panel.</param>
    /// <param name="allowDragging">Whether this handle may drag its panel.</param>
    public void Configure(
        RectTransform targetPanelRoot,
        RectTransform desktopBounds,
        RectTransform borderTop,
        RectTransform borderBottom,
        RectTransform borderLeft,
        RectTransform borderRight,
        DesktopApplicationsController windowManager,
        bool allowDragging)
    {
        bool hasClampReferences = targetPanelRoot != null && desktopBounds != null &&
                                  borderTop != null && borderBottom != null &&
                                  borderLeft != null && borderRight != null;
        if (allowDragging && (!hasClampReferences || windowManager == null))
        {
            Debug.LogWarning(
                "Phone Call dragging requires the root Canvas, all four desktop borders, and the desktop controller; dragging is disabled.",
                this);
        }

        DraggableDesktopWindow draggableWindow = GetComponent<DraggableDesktopWindow>();
        if (draggableWindow == null)
        {
            draggableWindow = gameObject.AddComponent<DraggableDesktopWindow>();
        }

        draggableWindow.Configure(
            targetPanelRoot,
            desktopBounds,
            borderTop,
            borderBottom,
            borderLeft,
            borderRight,
            windowManager,
            allowDragging && hasClampReferences && windowManager != null);
    }
}

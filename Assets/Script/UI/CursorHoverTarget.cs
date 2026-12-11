using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Opts a raycastable uGUI element into the custom pointer cursor hover state.</summary>
public sealed class CursorHoverTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Selectable selectable;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
    }

    /// <summary>Switches to the pointer cursor when an enabled interactable UI element is entered.</summary>
    /// <param name="eventData">The EventSystem pointer event.</param>
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectable == null)
        {
            selectable = GetComponent<Selectable>();
        }

        if (selectable != null && (!selectable.isActiveAndEnabled || !selectable.interactable))
        {
            return;
        }

        CustomCursorController.Instance?.SetPointerHover(this, true);
    }

    /// <summary>Restores the default cursor when the pointer exits this UI element.</summary>
    /// <param name="eventData">The EventSystem pointer event.</param>
    public void OnPointerExit(PointerEventData eventData)
    {
        CustomCursorController.Instance?.SetPointerHover(this, false);
    }

    private void OnDisable()
    {
        CustomCursorController.Instance?.SetPointerHover(this, false);
    }
}

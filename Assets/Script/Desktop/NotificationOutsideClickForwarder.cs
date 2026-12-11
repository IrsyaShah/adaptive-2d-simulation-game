using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Dismisses an open notification panel on an outside click and forwards the click to the desktop UI.
/// </summary>
public sealed class NotificationOutsideClickForwarder : MonoBehaviour, IPointerClickHandler
{
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

    private ObjectivesNotificationController notificationController;
    private RectTransform notificationPanelRectTransform;
    private GraphicRaycaster graphicRaycaster;
    private EventSystem eventSystem;

    private void Awake()
    {
        Canvas rootCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
        if (rootCanvas == null)
        {
            Debug.LogError("Notification outside-click overlay requires a parent Canvas.", this);
            enabled = false;
            return;
        }

        Transform notificationButtonTransform = rootCanvas.transform.Find("Taskbar/Notification");
        notificationController = notificationButtonTransform == null
            ? null
            : notificationButtonTransform.GetComponent<ObjectivesNotificationController>();
        notificationPanelRectTransform = notificationController == null
            ? null
            : notificationController.NotificationPanelRectTransform;
        graphicRaycaster = rootCanvas.GetComponent<GraphicRaycaster>();
        eventSystem = EventSystem.current;

        if (notificationController == null || notificationPanelRectTransform == null ||
            graphicRaycaster == null || eventSystem == null)
        {
            Debug.LogError(
                "Notification outside-click overlay requires the notification controller, panel, GraphicRaycaster, and EventSystem.",
                this
            );
            enabled = false;
        }
    }

    /// <summary>
    /// Closes the read notification panel when clicked outside, then invokes the underlying desktop button once.
    /// </summary>
    /// <param name="eventData">Pointer event received by the transparent overlay.</param>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (!enabled || eventData == null || eventData.button != PointerEventData.InputButton.Left ||
            notificationController == null || !notificationController.IsNotificationPanelOpen ||
            notificationPanelRectTransform == null)
        {
            return;
        }

        if (RectTransformUtility.RectangleContainsScreenPoint(
                notificationPanelRectTransform,
                eventData.position,
                eventData.pressEventCamera))
        {
            return;
        }

        notificationController.CloseNotificationPanelFromOutsideClick();
        ForwardPointerClick(eventData);
    }

    private void ForwardPointerClick(PointerEventData sourceEventData)
    {
        eventSystem = EventSystem.current;
        if (eventSystem == null || graphicRaycaster == null)
        {
            return;
        }

        raycastResults.Clear();
        graphicRaycaster.Raycast(sourceEventData, raycastResults);
        foreach (RaycastResult raycastResult in raycastResults)
        {
            GameObject hitObject = raycastResult.gameObject;
            if (hitObject == null || raycastResult.module != graphicRaycaster ||
                hitObject.transform == transform || hitObject.transform.IsChildOf(transform) ||
                (notificationPanelRectTransform != null &&
                 (hitObject.transform == notificationPanelRectTransform ||
                  hitObject.transform.IsChildOf(notificationPanelRectTransform))))
            {
                continue;
            }

            Button targetButton = hitObject.GetComponentInParent<Button>();
            if (targetButton == null)
            {
                return;
            }

            if (!targetButton.isActiveAndEnabled || !targetButton.interactable ||
                targetButton.transform == notificationController.transform)
            {
                return;
            }

            targetButton.onClick.Invoke();
            return;
        }
    }
}

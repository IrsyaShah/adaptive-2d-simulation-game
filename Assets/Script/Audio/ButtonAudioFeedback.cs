using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ButtonAudioFeedback : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IPointerClickHandler
{
    [SerializeField] private bool useMainMenuHoverSound;
    [SerializeField] private bool playClickSound = true;

    private int pointerDownId = int.MinValue;
    private bool wasInteractableAtPointerDown;

    /// <summary>Plays the configured hover sound when the pointer enters this UI element.</summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        Button button = GetComponent<Button>();
        if (button != null && !button.interactable)
        {
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            return;
        }

        if (useMainMenuHoverSound)
        {
            audioManager.MainMenuHover();
        }
        else
        {
            audioManager.PlayButtonHover();
        }
    }

    /// <summary>Records whether the button was enabled when the pointer press began.</summary>
    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData == null)
        {
            pointerDownId = int.MinValue;
            wasInteractableAtPointerDown = false;
            return;
        }

        Button button = GetComponent<Button>();
        pointerDownId = eventData.pointerId;
        wasInteractableAtPointerDown =
            eventData.button == PointerEventData.InputButton.Left &&
            (button == null || button.interactable);
    }

    /// <summary>Plays the configured click sound for a left-pointer click that began on an interactable button.</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        bool canPlayClickSound =
            playClickSound &&
            eventData != null &&
            eventData.button == PointerEventData.InputButton.Left &&
            eventData.pointerId == pointerDownId &&
            wasInteractableAtPointerDown;
        pointerDownId = int.MinValue;
        wasInteractableAtPointerDown = false;

        if (!canPlayClickSound)
        {
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            return;
        }

        audioManager.PlayButtonClick();
    }
}

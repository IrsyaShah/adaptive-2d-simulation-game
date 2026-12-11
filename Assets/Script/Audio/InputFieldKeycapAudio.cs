using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(TMP_InputField))]
public sealed class InputFieldKeycapAudio : MonoBehaviour
{
    private TMP_InputField inputField;
    private int lastPlayedFrame = -1;

    private void Awake()
    {
        inputField = GetComponent<TMP_InputField>();
    }

    private void OnEnable()
    {
        if (inputField == null)
        {
            inputField = GetComponent<TMP_InputField>();
        }

        if (inputField == null)
        {
            Debug.LogWarning("InputFieldKeycapAudio requires a TMP_InputField.", this);
            enabled = false;
            return;
        }

        inputField.onValueChanged.AddListener(HandleValueChanged);
        inputField.onSubmit.AddListener(HandleSubmit);
    }

    private void OnDisable()
    {
        if (inputField == null)
        {
            return;
        }

        inputField.onValueChanged.RemoveListener(HandleValueChanged);
        inputField.onSubmit.RemoveListener(HandleSubmit);
    }

    private void HandleValueChanged(string value)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.anyKey.wasPressedThisFrame)
        {
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            return;
        }

        if (keyboard.backspaceKey.wasPressedThisFrame ||
            keyboard.deleteKey.wasPressedThisFrame)
        {
            PlayOnceThisFrame(audioManager.PlayDeleteKeySound);
        }
        else if (keyboard.spaceKey.wasPressedThisFrame)
        {
            PlayOnceThisFrame(audioManager.PlaySpaceKeySound);
        }
        else
        {
            PlayOnceThisFrame(audioManager.PlayEnterKeySound);
        }
    }

    private void HandleSubmit(string value)
    {
        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
        {
            PlayOnceThisFrame(audioManager.PlayEnterKeySound);
        }
    }

    private void PlayOnceThisFrame(System.Action playSound)
    {
        if (lastPlayedFrame == Time.frameCount)
        {
            return;
        }

        lastPlayedFrame = Time.frameCount;
        playSound();
    }
}

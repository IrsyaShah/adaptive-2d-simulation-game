using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BootLoader : MonoBehaviour
{
    private const float EmptyProgress = 0f;
    private const float CompleteProgress = 1f;
    private const float BootDurationSeconds = 10f;
    private const float ReadyPauseSeconds = 0.8f;
    private const float DefaultLogoFadeDurationSeconds = 0.8f;
    private const float DefaultStatusFadeDurationSeconds = 0.4f;
    private const float DefaultStartupSoundAlphaThreshold = 0.2f;

    [SerializeField] private CanvasGroup logoGroup;
    [SerializeField] private CanvasGroup statusGroup;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private SceneFadeTransition sceneTransition;
    [SerializeField] private AudioSource startupAudioSource;
    [SerializeField] private AudioClip startupSound;
    [SerializeField] private float logoFadeDurationSeconds = DefaultLogoFadeDurationSeconds;
    [SerializeField, Range(0f, 1f)] private float startupSoundAlphaThreshold = DefaultStartupSoundAlphaThreshold;

    private bool isSpinnerRotating;

    private IEnumerator Start()
    {
        if (logoGroup == null ||
            statusGroup == null ||
            statusText == null ||
            sceneTransition == null)
        {
            Debug.LogError("Assign all BootLoader UI and transition references in the Inspector.", this);
            enabled = false;
            yield break;
        }

        logoGroup.alpha = EmptyProgress;
        logoGroup.interactable = false;
        logoGroup.blocksRaycasts = false;
        statusGroup.alpha = EmptyProgress;
        statusGroup.interactable = false;
        statusGroup.blocksRaycasts = false;
        statusText.text = GetLoadingStatus(EmptyProgress);
        isSpinnerRotating = false;

        yield return null;
        yield return FadeLogoIn();
        yield return FadeCanvasGroup(
            statusGroup,
            EmptyProgress,
            CompleteProgress,
            DefaultStatusFadeDurationSeconds
        );
        yield return PlayBootSequence();
    }

    private IEnumerator FadeLogoIn()
    {
        float duration = Mathf.Max(0f, logoFadeDurationSeconds);
        float soundThreshold = Mathf.Clamp01(startupSoundAlphaThreshold);

        if (duration <= 0f)
        {
            logoGroup.alpha = CompleteProgress;
            PlayStartupSound();
            yield break;
        }

        float elapsedSeconds = 0f;
        bool startupSoundPlayed = false;
        logoGroup.alpha = EmptyProgress;

        while (elapsedSeconds < duration)
        {
            elapsedSeconds += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsedSeconds / duration);
            logoGroup.alpha = Mathf.SmoothStep(EmptyProgress, CompleteProgress, progress);

            if (!startupSoundPlayed && logoGroup.alpha >= soundThreshold)
            {
                PlayStartupSound();
                startupSoundPlayed = true;
            }

            yield return null;
        }

        logoGroup.alpha = CompleteProgress;
        if (!startupSoundPlayed)
        {
            PlayStartupSound();
        }
    }

    private void PlayStartupSound()
    {
        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
        {
            audioManager.PlayBootStartupSound();
            return;
        }

        if (startupAudioSource != null && startupSound != null)
        {
            startupAudioSource.PlayOneShot(startupSound);
        }
    }

    private static IEnumerator FadeCanvasGroup(
        CanvasGroup group,
        float startAlpha,
        float targetAlpha,
        float durationSeconds)
    {
        float duration = Mathf.Max(0f, durationSeconds);
        if (duration <= 0f)
        {
            group.alpha = targetAlpha;
            yield break;
        }

        float elapsedSeconds = 0f;
        group.alpha = startAlpha;

        while (elapsedSeconds < duration)
        {
            elapsedSeconds += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsedSeconds / duration);
            group.alpha = Mathf.SmoothStep(startAlpha, targetAlpha, progress);
            yield return null;
        }

        group.alpha = targetAlpha;
    }

    private IEnumerator PlayBootSequence()
    {
        float elapsedSeconds = EmptyProgress;

        while (elapsedSeconds < BootDurationSeconds)
        {
            elapsedSeconds += Time.deltaTime;

            float progress = Mathf.Clamp01(
                elapsedSeconds / BootDurationSeconds
            );

            statusText.text = GetLoadingStatus(progress);

            yield return null;
        }

        isSpinnerRotating = false;
        statusText.text = "Workstation ready!";

        yield return new WaitForSeconds(ReadyPauseSeconds);
        yield return sceneTransition.FadeToScene("Assets/Scenes/LoginScene.unity");
    }

    private static string GetLoadingStatus(float progress)
    {
        if (progress < 0.20f)
        {
            return "Starting Windows OS...";
        }

        if (progress < 0.40f)
        {
            return "Checking system files...";
        }

        if (progress < 0.60f)
        {
            return "Loading user profile...";
        }

        if (progress < 0.80f)
        {
            return "Preparing desktop...";
        }

        return "Getting things ready...";
    }
}

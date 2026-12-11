using System.Collections;
using UnityEngine;

public sealed class SplashSceneController : MonoBehaviour
{
    private const float DefaultLogoPopDurationSeconds = 0.22f;
    private const float DefaultLogoHoldSeconds = 3f;
    private const float DefaultLogoFadeOutSeconds = 1.2f;
    private const float LogoStartScaleMultiplier = 0.72f;
    private const float LogoPopScaleMultiplier = 1.08f;
    private const float LogoPopPeakProgress = 0.82f;
    private const float HiddenAlpha = 0f;
    private const float VisibleAlpha = 1f;
    private const string DefaultTargetScenePath = "Assets/Scenes/MainMenuScene.unity";

    [SerializeField] private CanvasGroup logoCanvasGroup;
    [SerializeField] private float logoPopDurationSeconds = DefaultLogoPopDurationSeconds;
    [SerializeField] private float logoHoldSeconds = DefaultLogoHoldSeconds;
    [SerializeField] private float logoFadeOutSeconds = DefaultLogoFadeOutSeconds;
    [SerializeField] private SceneFadeTransition fadeTransition;
    [SerializeField] private string targetScenePath = DefaultTargetScenePath;

    private Vector3 logoBaseScale;

    private void Awake()
    {
        if (logoCanvasGroup == null)
        {
            return;
        }

        Transform logoTransform = logoCanvasGroup.transform;
        logoBaseScale = logoTransform.localScale;
        logoCanvasGroup.alpha = HiddenAlpha;
        logoCanvasGroup.interactable = false;
        logoCanvasGroup.blocksRaycasts = false;
        logoTransform.localScale = logoBaseScale * LogoStartScaleMultiplier;
    }

    private IEnumerator Start()
    {
        if (logoCanvasGroup == null)
        {
            Debug.LogError("Assign the Logo Canvas Group.", this);
            yield break;
        }

        if (fadeTransition == null)
        {
            Debug.LogError("Assign the Splash SceneFadeTransition component.", this);
            yield break;
        }

        if (string.IsNullOrWhiteSpace(targetScenePath))
        {
            Debug.LogError("Assign a target scene path for the splash screen.", this);
            yield break;
        }

        yield return fadeTransition.WaitForSceneStartFadeIn();
        yield return PopLogoIn();
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, logoHoldSeconds));
        yield return FadeLogo(HiddenAlpha, logoFadeOutSeconds);
        fadeTransition.BeginFadeToScene(targetScenePath);
    }

    private IEnumerator PopLogoIn()
    {
        float duration = Mathf.Max(0f, logoPopDurationSeconds);
        Transform logoTransform = logoCanvasGroup.transform;
        Vector3 startScale = logoBaseScale * LogoStartScaleMultiplier;
        Vector3 peakScale = logoBaseScale * LogoPopScaleMultiplier;

        logoCanvasGroup.alpha = HiddenAlpha;
        logoTransform.localScale = startScale;

        if (duration <= 0f)
        {
            logoCanvasGroup.alpha = VisibleAlpha;
            logoTransform.localScale = logoBaseScale;
            AudioManager.Instance?.PlaySplashCue();
            yield break;
        }

        float elapsedSeconds = 0f;
        bool hasPlayedSplashCue = false;

        while (elapsedSeconds < duration)
        {
            elapsedSeconds += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsedSeconds / duration);
            logoCanvasGroup.alpha = Mathf.SmoothStep(HiddenAlpha, VisibleAlpha, progress);

            if (progress <= LogoPopPeakProgress)
            {
                float popProgress = Mathf.Clamp01(progress / LogoPopPeakProgress);
                float easedPopProgress = Mathf.SmoothStep(0f, 1f, popProgress);
                logoTransform.localScale = Vector3.LerpUnclamped(
                    startScale,
                    peakScale,
                    easedPopProgress);
            }
            else
            {
                float settleProgress = Mathf.Clamp01(
                    (progress - LogoPopPeakProgress) / (1f - LogoPopPeakProgress));
                float easedSettleProgress = Mathf.SmoothStep(0f, 1f, settleProgress);
                logoTransform.localScale = Vector3.LerpUnclamped(
                    peakScale,
                    logoBaseScale,
                    easedSettleProgress);
            }

            if (!hasPlayedSplashCue && progress >= LogoPopPeakProgress)
            {
                AudioManager.Instance?.PlaySplashCue();
                hasPlayedSplashCue = true;
            }

            yield return null;
        }

        logoCanvasGroup.alpha = VisibleAlpha;
        logoTransform.localScale = logoBaseScale;
    }

    private IEnumerator FadeLogo(float targetAlpha, float durationSeconds)
    {
        float duration = Mathf.Max(0f, durationSeconds);
        if (duration <= 0f)
        {
            logoCanvasGroup.alpha = targetAlpha;
            yield break;
        }

        float startAlpha = logoCanvasGroup.alpha;
        float elapsedSeconds = 0f;

        while (elapsedSeconds < duration)
        {
            elapsedSeconds += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsedSeconds / duration);
            logoCanvasGroup.alpha = Mathf.SmoothStep(startAlpha, targetAlpha, progress);
            yield return null;
        }

        logoCanvasGroup.alpha = targetAlpha;
    }
}

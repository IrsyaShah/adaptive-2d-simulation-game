using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SceneFadeTransition : MonoBehaviour
{
    private const float TransparentAlpha = 0f;
    private const float OpaqueAlpha = 1f;
    private const float MinimumFadeDurationSeconds = 0.01f;

    [SerializeField] private CanvasGroup fadeGroup;
    [SerializeField] private float fadeDurationSeconds = 1f;
    [SerializeField] private bool fadeInOnSceneStart;

    private Graphic fadeGraphic;
    private float fadeGraphicBaseAlpha = OpaqueAlpha;
    private bool isTransitioning;
    private bool hasCompletedSceneStartFadeIn;

    private void Awake()
    {
        if (fadeGroup == null)
        {
            Debug.LogError("Assign the TransitionFade Canvas Group.", this);
            enabled = false;
            return;
        }

        fadeGraphic = fadeGroup.GetComponent<Graphic>();
        if (fadeGraphic != null)
        {
            fadeGraphicBaseAlpha = fadeGraphic.color.a;
        }

        fadeGroup.interactable = false;
        SetFadeAlpha(fadeInOnSceneStart ? OpaqueAlpha : TransparentAlpha);
        fadeGroup.blocksRaycasts = fadeInOnSceneStart;
        hasCompletedSceneStartFadeIn = !fadeInOnSceneStart;
    }

    private IEnumerator Start()
    {
        if (!fadeInOnSceneStart)
        {
            yield break;
        }

        yield return Fade(OpaqueAlpha, TransparentAlpha);
        fadeGroup.blocksRaycasts = false;
        hasCompletedSceneStartFadeIn = true;
    }

    /// <summary>Waits until this scene's configured fade-in has completed.</summary>
    public IEnumerator WaitForSceneStartFadeIn()
    {
        while (enabled && !hasCompletedSceneStartFadeIn)
        {
            yield return null;
        }
    }

    /// <summary>Starts a transition coroutine owned by this persistent component.</summary>
    public void BeginFadeToScene(string targetScenePath)
    {
        if (!enabled || isTransitioning)
        {
            return;
        }

        StartCoroutine(FadeToSceneRoutine(targetScenePath));
    }
    /// <summary>Starts a transition and waits while this component runs it.</summary>
    public IEnumerator FadeToScene(string targetScenePath)
    {
        BeginFadeToScene(targetScenePath);
        while (isTransitioning)
        {
            yield return null;
        }
    }


    private IEnumerator FadeToSceneRoutine(string targetScenePath)
    {
        if (!enabled || isTransitioning)
        {
            yield break;
        }

        if (string.IsNullOrWhiteSpace(targetScenePath))
        {
            Debug.LogError("A target scene path is required.", this);
            yield break;
        }

        int sceneBuildIndex = SceneUtility.GetBuildIndexByScenePath(targetScenePath);
        if (sceneBuildIndex < 0)
        {
            Debug.LogError(
                $"Scene '{targetScenePath}' is not in the active Build Profile scene list.",
                this);
            yield break;
        }

        isTransitioning = true;
        fadeGroup.blocksRaycasts = true;
        yield return Fade(fadeGroup.alpha, OpaqueAlpha);

        GameObject transitionRoot = transform.root.gameObject;
        SetSceneContentBehindFadeActive(false);
        DontDestroyOnLoad(transitionRoot);

        AsyncOperation loadOperation = SceneManager.LoadSceneAsync(
            sceneBuildIndex,
            LoadSceneMode.Single);

        if (loadOperation == null)
        {
            SceneManager.MoveGameObjectToScene(transitionRoot, SceneManager.GetActiveScene());
            SetSceneContentBehindFadeActive(true);
            yield return Fade(OpaqueAlpha, TransparentAlpha);
            fadeGroup.blocksRaycasts = false;
            isTransitioning = false;
            yield break;
        }

        while (!loadOperation.isDone)
        {
            yield return null;
        }

        yield return Fade(OpaqueAlpha, TransparentAlpha);
        fadeGroup.blocksRaycasts = false;
        Destroy(transitionRoot);
    }

    private void SetSceneContentBehindFadeActive(bool isActive)
    {
        foreach (Transform child in transform)
        {
            if (child != fadeGroup.transform)
            {
                child.gameObject.SetActive(isActive);
            }
        }
    }

    private void SetFadeAlpha(float alpha)
    {
        fadeGroup.alpha = alpha;

        if (fadeGraphic != null && fadeGraphic.transform == fadeGroup.transform)
        {
            Color graphicColor = fadeGraphic.color;
            graphicColor.a = fadeGraphicBaseAlpha * alpha;
            fadeGraphic.color = graphicColor;
        }
    }

    private IEnumerator Fade(float startAlpha, float targetAlpha)
    {
        float duration = Mathf.Max(
            fadeDurationSeconds,
            MinimumFadeDurationSeconds);
        float elapsedSeconds = 0f;

        SetFadeAlpha(startAlpha);

        while (elapsedSeconds < duration)
        {
            elapsedSeconds += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(elapsedSeconds / duration);
            SetFadeAlpha(Mathf.SmoothStep(
                startAlpha,
                targetAlpha,
                progress));

            yield return null;
        }

        SetFadeAlpha(targetAlpha);
    }
}

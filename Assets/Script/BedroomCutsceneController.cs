using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Plays the profile's bedroom cutscene and routes completion through the Boot scene.
/// </summary>
public sealed class BedroomCutsceneController : MonoBehaviour
{
    private const double StoppedCompletionToleranceSeconds = 0.25d;
    private const double UpdateCompletionToleranceSeconds = 0.02d;
    private const float DefaultSavingGuideHoldSeconds = 6f;
    private const float DefaultSavingGuideFadeSeconds = 1f;
    private const float DefaultCutsceneUiDelaySeconds = 1f;
    private const float DefaultCutsceneUiFadeInSeconds = 1f;
    private const float DefaultSkipHoldDurationSeconds = 3f;
    private const float DefaultSkipReleaseDrainDurationSeconds = 0.25f;
    private const float MinimumSkipDurationSeconds = 0.01f;
    private const string DefaultBootScenePath = "Assets/Scenes/BootScene.unity";
    private const string LoginScenePath = "Assets/Scenes/LoginScene.unity";

    [Header("Cutscene")]
    [Tooltip("PlayableDirector that plays the bedroom intro Timeline.")]
    [SerializeField] private PlayableDirector playableDirector;

    [Header("Saving Guide")]
    [Tooltip("Canvas shown before the bedroom intro Timeline starts.")]
    [SerializeField] private GameObject savingGuide;

    [Tooltip("CanvasGroup controlling the saving guide's black fade overlay.")]
    [SerializeField] private CanvasGroup savingGuideFade;

    [Tooltip("Cutscene UI canvas to enable once the saving guide has finished.")]
    [SerializeField] private GameObject cutsceneUi;

    [Tooltip("CanvasGroup on the cutscene UI root, kept fully opaque during the transition.")]
    [SerializeField] private CanvasGroup cutsceneUiFade;

    [Tooltip("Delay after the saving guide fades to black before the cutscene begins.")]
    [SerializeField] private float cutsceneUiDelaySeconds = DefaultCutsceneUiDelaySeconds;

    [Tooltip("Duration of the black-cover fade that reveals the cutscene.")]
    [SerializeField] private float cutsceneUiFadeInSeconds = DefaultCutsceneUiFadeInSeconds;

    [Tooltip("How long the saving guide remains fully visible before fading.")]
    [SerializeField] private float savingGuideHoldSeconds = DefaultSavingGuideHoldSeconds;

    [Tooltip("How long the saving guide's black overlay takes to fade in.")]
    [SerializeField] private float savingGuideFadeSeconds = DefaultSavingGuideFadeSeconds;

    [Header("Cutscene Visuals")]
    [Tooltip("Bedroom scene root activated immediately before Timeline playback.")]
    [SerializeField] private GameObject bedroomRoot;

    [Tooltip("Student character scene root activated immediately before Timeline playback.")]
    [SerializeField] private GameObject studentCharacterRoot;

    [Header("Scene Routing")]
    [Tooltip("Scene asset path to load if cutscene startup or playback fails.")]
    [SerializeField] private string bootScenePath = DefaultBootScenePath;

    [Header("Hold to Skip")]
    [Tooltip("Skip prompt root shown while the Timeline is playing.")]
    [SerializeField] private GameObject skipPromptRoot;

    [Tooltip("Radial Image used to show Space-hold progress.")]
    [SerializeField] private Image skipProgressImage;

    [Tooltip("Fade transition used to leave the cutscene.")]
    [SerializeField] private SceneFadeTransition sceneFadeTransition;

    [SerializeField] private float skipHoldDurationSeconds = DefaultSkipHoldDurationSeconds;
    [SerializeField] private float skipReleaseDrainDurationSeconds = DefaultSkipReleaseDrainDurationSeconds;

    private DatabaseManager databaseManager;
    private int selectedUserId;
    private bool hasStartedPlayback;
    private bool hasTransitioned;
    private bool isSkipAvailable;
    private float skipHoldProgress;

    private void Awake()
    {
        SetVisualRootActive(bedroomRoot, false, "bedroom");
        SetVisualRootActive(studentCharacterRoot, false, "Student Character");
        if (cutsceneUi != null)
        {
            cutsceneUi.SetActive(false);
        }

        if (skipPromptRoot != null)
        {
            skipPromptRoot.SetActive(false);
        }

        skipHoldDurationSeconds = IsFinite(skipHoldDurationSeconds)
            ? Mathf.Max(MinimumSkipDurationSeconds, skipHoldDurationSeconds)
            : DefaultSkipHoldDurationSeconds;
        skipReleaseDrainDurationSeconds = IsFinite(skipReleaseDrainDurationSeconds)
            ? Mathf.Max(MinimumSkipDurationSeconds, skipReleaseDrainDurationSeconds)
            : DefaultSkipReleaseDrainDurationSeconds;

        isSkipAvailable = skipPromptRoot != null && skipProgressImage != null;
        if (!isSkipAvailable)
        {
            Debug.LogWarning("Bedroom cutscene skip UI is not fully assigned; Space skip is disabled.", this);
            return;
        }

        skipProgressImage.type = Image.Type.Filled;
        skipProgressImage.fillMethod = Image.FillMethod.Radial360;
        skipProgressImage.fillOrigin = (int)Image.Origin360.Top;
        skipProgressImage.fillClockwise = true;
        skipProgressImage.fillAmount = 0f;
        skipHoldProgress = 0f;
    }

    private void OnEnable()
    {
        if (playableDirector != null)
        {
            playableDirector.stopped += OnPlayableDirectorStopped;
        }
    }

    private void Start()
    {
        databaseManager = DatabaseManager.Instance;
        if (databaseManager == null)
        {
            Debug.LogError("Bedroom cutscene cannot start because DatabaseManager was not found.", this);
            LoadBootScene();
            return;
        }

        if (!databaseManager.IsDatabaseReady)
        {
            Debug.LogError("Bedroom cutscene cannot start because the database is not ready.", this);
            LoadBootScene();
            return;
        }

        selectedUserId = databaseManager.CurrentUserId;
        if (selectedUserId <= 0)
        {
            Debug.LogError("Bedroom cutscene cannot start because no player profile is selected.", this);
            LoadBootScene();
            return;
        }

        if (playableDirector == null)
        {
            Debug.LogError("Bedroom cutscene cannot start because its PlayableDirector is not assigned.", this);
            LoadBootScene();
            return;
        }

        if (playableDirector.playableAsset == null)
        {
            Debug.LogError("Bedroom cutscene cannot start because its PlayableDirector has no Timeline assigned.", this);
            LoadBootScene();
            return;
        }

        if (databaseManager.HasCompletedIntroCutscene(selectedUserId))
        {
            LoadBootScene();
            return;
        }

        StartCoroutine(ShowSavingGuideThenPlayCutscene());
    }

    private IEnumerator ShowSavingGuideThenPlayCutscene()
    {
        if (savingGuide == null || savingGuideFade == null)
        {
            Debug.LogWarning("Bedroom cutscene saving guide is not fully assigned; starting the cutscene UI sequence immediately.", this);
            if (savingGuide != null)
            {
                savingGuide.SetActive(false);
            }

            PrepareCutsceneUi();
            StartTimelinePlayback();
            yield break;
        }

        savingGuide.SetActive(true);
        savingGuideFade.alpha = 0f;

        float holdDuration = Mathf.Max(0f, savingGuideHoldSeconds);
        if (holdDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(holdDuration);
        }

        yield return FadeCanvasGroup(savingGuideFade, 0f, 1f, savingGuideFadeSeconds);

        HideSavingGuideContentExceptFade();
        PrepareCutsceneUi();

        float uiDelay = Mathf.Max(0f, cutsceneUiDelaySeconds);
        if (uiDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(uiDelay);
        }

        StartTimelinePlayback();
        if (!hasStartedPlayback)
        {
            yield break;
        }

        yield return FadeCanvasGroup(savingGuideFade, 1f, 0f, cutsceneUiFadeInSeconds);
        savingGuide.SetActive(false);
    }

    private void PrepareCutsceneUi()
    {
        if (cutsceneUi == null)
        {
            Debug.LogWarning("Bedroom cutscene UI is not assigned; Timeline playback will continue without explicitly enabling it.", this);
            return;
        }

        cutsceneUi.SetActive(true);
        if (cutsceneUiFade != null)
        {
            cutsceneUiFade.alpha = 1f;
        }
    }

    private void SetVisualRootActive(GameObject visualRoot, bool isActive, string visualRootName)
    {
        if (visualRoot == null)
        {
            if (isActive)
            {
                Debug.LogWarning("Bedroom cutscene " + visualRootName + " root is not assigned.", this);
            }

            return;
        }

        visualRoot.SetActive(isActive);
    }

    private void HideSavingGuideContentExceptFade()
    {
        Transform guideTransform = savingGuide.transform;
        for (int childIndex = 0; childIndex < guideTransform.childCount; childIndex++)
        {
            Transform child = guideTransform.GetChild(childIndex);
            if (child.gameObject != savingGuideFade.gameObject)
            {
                child.gameObject.SetActive(false);
            }
        }
    }

    private static IEnumerator FadeCanvasGroup(CanvasGroup canvasGroup, float startAlpha, float targetAlpha, float duration)
    {
        float fadeDuration = Mathf.Max(0f, duration);
        if (fadeDuration <= 0f)
        {
            canvasGroup.alpha = targetAlpha;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / fadeDuration);
            float easedTime = normalizedTime * normalizedTime * (3f - 2f * normalizedTime);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, easedTime);
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
    }

    private void StartTimelinePlayback()
    {
        if (hasTransitioned)
        {
            return;
        }

        SetVisualRootActive(bedroomRoot, true, "bedroom");
        SetVisualRootActive(studentCharacterRoot, true, "Student Character");

        try
        {
            playableDirector.Play();
            hasStartedPlayback = true;
            if (isSkipAvailable)
            {
                skipPromptRoot.SetActive(true);
            }
        }
        catch (Exception exception)
        {
            Debug.LogError("Bedroom cutscene playback failed: " + exception, this);
            LoadBootScene();
        }
    }

    private void Update()
    {
        if (hasTransitioned)
        {
            return;
        }

        if (hasStartedPlayback && isSkipAvailable)
        {
            UpdateSkipProgress();
        }

        if (hasTransitioned || !hasStartedPlayback || playableDirector == null)
        {
            return;
        }

        double duration = playableDirector.duration;
        double playbackTime = playableDirector.time;
        if (IsAtNaturalEnd(duration, playbackTime, UpdateCompletionToleranceSeconds))
        {
            CompleteCutscene(false);
        }
    }

    private void UpdateSkipProgress()
    {
        Keyboard currentKeyboard = Keyboard.current;
        bool isSpaceHeld = currentKeyboard != null && currentKeyboard.spaceKey.isPressed;
        float progressDelta = Time.unscaledDeltaTime;

        if (isSpaceHeld)
        {
            skipHoldProgress = Mathf.Min(
                1f,
                skipHoldProgress + progressDelta / skipHoldDurationSeconds);
        }
        else
        {
            skipHoldProgress = Mathf.Max(
                0f,
                skipHoldProgress - progressDelta / skipReleaseDrainDurationSeconds);
        }

        skipProgressImage.fillAmount = skipHoldProgress;
        if (skipHoldProgress < 1f)
        {
            return;
        }

        playableDirector.Pause();
        CompleteCutscene(true);
    }

    private void OnDisable()
    {
        if (playableDirector != null)
        {
            playableDirector.stopped -= OnPlayableDirectorStopped;
        }
    }

    private void OnPlayableDirectorStopped(PlayableDirector source)
    {
        if (hasTransitioned || source != playableDirector || !hasStartedPlayback)
        {
            return;
        }

        if (IsAtNaturalEnd(source.duration, source.time, StoppedCompletionToleranceSeconds))
        {
            CompleteCutscene(false);
        }
    }

    private static bool IsAtNaturalEnd(double duration, double playbackTime, double toleranceSeconds)
    {
        return !double.IsNaN(duration) && !double.IsInfinity(duration) && duration > 0d &&
               !double.IsNaN(playbackTime) && !double.IsInfinity(playbackTime) &&
               playbackTime >= duration - toleranceSeconds;
    }

    private void CompleteCutscene(bool wasSkipped)
    {
        if (hasTransitioned)
        {
            return;
        }

        hasTransitioned = true;
        if (skipPromptRoot != null)
        {
            skipPromptRoot.SetActive(false);
        }

        if (databaseManager == null || !databaseManager.MarkIntroCutsceneCompleted(selectedUserId))
        {
            Debug.LogWarning("Bedroom cutscene finished, but profile completion could not be saved.", this);
        }

        string destinationScenePath = wasSkipped ? LoginScenePath : bootScenePath;
        if (string.IsNullOrWhiteSpace(destinationScenePath))
        {
            string destinationName = wasSkipped ? "Login" : "Boot";
            Debug.LogError("Bedroom cutscene " + (wasSkipped ? "was skipped" : "completed") + ", but its " + destinationName + " scene path is missing.", this);
            return;
        }

        if (sceneFadeTransition == null || !sceneFadeTransition.isActiveAndEnabled)
        {
            Debug.LogWarning("Bedroom cutscene completed without an active fade transition. Loading the target scene directly: " + destinationScenePath, this);
            SceneManager.LoadScene(destinationScenePath);
            return;
        }

        sceneFadeTransition.BeginFadeToScene(destinationScenePath);
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private void LoadBootScene()
    {
        if (hasTransitioned)
        {
            return;
        }

        hasTransitioned = true;
        SceneManager.LoadScene(bootScenePath);
    }
}

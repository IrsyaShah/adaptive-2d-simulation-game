using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>Plays the credits video, holds its final frame, and scrolls the credit roll.</summary>
public sealed class CreditsRollController : MonoBehaviour
{
    private const float DefaultVideoLeadInSeconds = 3f;
    private const float DefaultSilentFallbackDurationSeconds = 25f;
    private const float DefaultFinalThankYouHoldSeconds = 4f;
    private const float MinimumRollDurationSeconds = 0.01f;
    private const float AudioScheduleLeadSeconds = 0.1f;
    private const float AudioLoadTimeoutSeconds = 15f;
    private const float VideoPrepareTimeoutSeconds = 15f;
    private const float DefaultSkipHoldDurationSeconds = 3f;
    private const float DefaultSkipReleaseDrainDurationSeconds = 0.25f;
    private const float MinimumSkipDurationSeconds = 0.01f;
    private const string DefaultMainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
    private const string FinalThankYouHeading = "THANK YOU FOR PLAYING";
    private const string FinalThankYouTagline = "Stay alert. Think before you click.";

    private const string DefaultCreditsText =
        "DEVELOPED BY\n" +
        "[Your Name]\n\n" +
        "POWERED BY\n" +
        "[Unity Logo Placeholder — image to be supplied]\n\n" +
        "CREATED BY\n" +
        "[Company Logo Placeholder — image to be supplied]\n\n" +
        "SPECIAL THANKS\n" +
        "[Supervisor's Name]\n" +
        "[Name 2] · [Name 3] · [Name 4]\n\n" +
        "Thank you to everyone who supported this project.\n\n" +
        "THANK YOU FOR PLAYING\n\n" +
        "Stay alert. Think before you click.";

    [SerializeField] private VideoPlayer creditsVideoPlayer;
    [SerializeField] private AudioSource creditsAudioSource;
    [SerializeField] private RawImage backgroundImage;
    [SerializeField] private RectTransform creditContent;
    [SerializeField] private RectTransform creditViewport;
    [SerializeField] private TMP_Text creditText;
    [SerializeField] private SceneFadeTransition sceneFadeTransition;
    [SerializeField] private string mainMenuScenePath = DefaultMainMenuScenePath;
    [SerializeField] private float videoLeadInSeconds = DefaultVideoLeadInSeconds;
    [SerializeField] private float silentFallbackDurationSeconds = DefaultSilentFallbackDurationSeconds;
    [SerializeField, Min(0f)] private float finalThankYouHoldSeconds = 4f;
    [Header("Skip")]
    [SerializeField] private Image skipProgressImage;
    [SerializeField] private float skipHoldDurationSeconds = DefaultSkipHoldDurationSeconds;
    [SerializeField] private float skipReleaseDrainDurationSeconds = DefaultSkipReleaseDrainDurationSeconds;
    [TextArea]
    [SerializeField] private string creditsText = DefaultCreditsText;

    private readonly Vector3[] contentWorldCorners = new Vector3[4];
    private readonly Vector3[] viewportWorldCorners = new Vector3[4];
    private RenderTexture runtimeStillTexture;
    private Texture originalBackgroundTexture;
    private AudioClip loadedCreditsClip;
    private Vector2 scrollEndOffset;
    private double videoPlaybackStartRealtime;
    private bool hasStartedCreditsRoll;
    private bool isVideoPrepared;
    private bool isVideoPlaybackStarted;
    private bool hasVideoPlaybackEnded;
    private bool hasVideoPlaybackFailed;
    private bool hasAudioLoadFinished;
    private bool isAudioClipReady;
    private bool isAudioScheduled;
    private bool hasRequestedMainMenuTransition;
    private float skipHoldProgress;

    private void Awake()
    {
        bool hasValidRequiredReferences = true;

        if (creditsVideoPlayer == null)
        {
            Debug.LogError("Assign the Credits VideoPlayer. Credits will continue without video.", this);
            hasVideoPlaybackFailed = true;
        }

        if (backgroundImage == null)
        {
            Debug.LogError("Assign the credits background RawImage.", this);
            hasValidRequiredReferences = false;
        }
        else
        {
            originalBackgroundTexture = backgroundImage.texture;
        }

        if (creditContent == null)
        {
            Debug.LogError("Assign the credits content RectTransform.", this);
            hasValidRequiredReferences = false;
        }

        if (creditViewport == null)
        {
            Debug.LogWarning("The credits viewport is not assigned; the root Canvas will be used.", this);
        }

        if (creditText == null)
        {
            Debug.LogError("Assign the current credits TMP text.", this);
            hasValidRequiredReferences = false;
        }

        if (sceneFadeTransition == null)
        {
            Debug.LogError("Assign the Credits SceneFadeTransition.", this);
            hasValidRequiredReferences = false;
        }

        if (string.IsNullOrWhiteSpace(mainMenuScenePath))
        {
            Debug.LogError("Assign the Main Menu scene path.", this);
            hasValidRequiredReferences = false;
        }

        if (!hasValidRequiredReferences)
        {
            enabled = false;
            return;
        }

        videoLeadInSeconds = IsFinite(videoLeadInSeconds)
            ? Mathf.Max(0f, videoLeadInSeconds)
            : DefaultVideoLeadInSeconds;
        silentFallbackDurationSeconds = IsFinite(silentFallbackDurationSeconds)
            ? Mathf.Max(MinimumRollDurationSeconds, silentFallbackDurationSeconds)
            : DefaultSilentFallbackDurationSeconds;
        finalThankYouHoldSeconds = IsFinite(finalThankYouHoldSeconds)
            ? Mathf.Max(0f, finalThankYouHoldSeconds)
            : DefaultFinalThankYouHoldSeconds;
        skipHoldDurationSeconds = IsFinite(skipHoldDurationSeconds)
            ? Mathf.Max(MinimumSkipDurationSeconds, skipHoldDurationSeconds)
            : DefaultSkipHoldDurationSeconds;
        skipReleaseDrainDurationSeconds = IsFinite(skipReleaseDrainDurationSeconds)
            ? Mathf.Max(MinimumSkipDurationSeconds, skipReleaseDrainDurationSeconds)
            : DefaultSkipReleaseDrainDurationSeconds;
        InitializeSkipProgressImage();
        creditText.text = creditsText;

        if (creditsVideoPlayer != null)
        {
            creditsVideoPlayer.isLooping = false;
            creditsVideoPlayer.playOnAwake = false;
            creditsVideoPlayer.prepareCompleted += OnVideoPrepared;
            creditsVideoPlayer.loopPointReached += OnVideoLoopPointReached;
            creditsVideoPlayer.errorReceived += OnVideoError;
        }
    }

    private void Update()
    {
        if (skipProgressImage == null || hasRequestedMainMenuTransition)
        {
            return;
        }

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

        if (skipHoldProgress >= 1f)
        {
            RequestMainMenuTransition();
        }
    }

    private void Start()
    {
        Canvas.ForceUpdateCanvases();
        SetContentBelowViewport();

        StartCoroutine(LoadCreditsAudioData());

        if (creditsVideoPlayer != null)
        {
            try
            {
                creditsVideoPlayer.Prepare();
            }
            catch (System.Exception exception)
            {
                Debug.LogError($"Could not prepare the credits video: {exception.Message}", this);
                hasVideoPlaybackFailed = true;
            }
        }

        StartCoroutine(RunCreditsSequence());
    }

    private void InitializeSkipProgressImage()
    {
        if (skipProgressImage == null)
        {
            Debug.LogWarning(
                "The credits skip progress Image is not assigned; Space skip is disabled.",
                this);
            return;
        }

        skipProgressImage.type = Image.Type.Filled;
        skipProgressImage.fillMethod = Image.FillMethod.Radial360;
        skipProgressImage.fillOrigin = (int)Image.Origin360.Top;
        skipProgressImage.fillClockwise = true;
        skipProgressImage.fillAmount = 0f;
        skipHoldProgress = 0f;
    }

    private void OnDestroy()
    {
        if (creditsVideoPlayer != null)
        {
            creditsVideoPlayer.prepareCompleted -= OnVideoPrepared;
            creditsVideoPlayer.loopPointReached -= OnVideoLoopPointReached;
            creditsVideoPlayer.errorReceived -= OnVideoError;
        }

        if (isAudioScheduled && creditsAudioSource != null)
        {
            creditsAudioSource.Stop();
        }

        if (runtimeStillTexture != null)
        {
            if (backgroundImage != null && backgroundImage.texture == runtimeStillTexture)
            {
                backgroundImage.texture = originalBackgroundTexture;
            }

            runtimeStillTexture.Release();
            Destroy(runtimeStillTexture);
            runtimeStillTexture = null;
        }
    }

    private void OnVideoPrepared(VideoPlayer source)
    {
        if (source == null || source != creditsVideoPlayer || hasStartedCreditsRoll || isVideoPrepared)
        {
            return;
        }

        isVideoPrepared = true;

        try
        {
            source.Play();
            isVideoPlaybackStarted = true;
            videoPlaybackStartRealtime = Time.realtimeSinceStartupAsDouble;
        }
        catch (System.Exception exception)
        {
            Debug.LogError($"Could not start the credits video: {exception.Message}", this);
            hasVideoPlaybackFailed = true;
        }
    }

    private void OnVideoLoopPointReached(VideoPlayer source)
    {
        if (source == creditsVideoPlayer)
        {
            hasVideoPlaybackEnded = true;
        }
    }

    private void OnVideoError(VideoPlayer source, string message)
    {
        if (source != creditsVideoPlayer)
        {
            return;
        }

        Debug.LogError($"Credits video playback error: {message}", this);
        hasVideoPlaybackFailed = true;
    }

    private IEnumerator LoadCreditsAudioData()
    {
        if (creditsAudioSource == null)
        {
            Debug.LogWarning("No credits AudioSource is assigned; using the silent credits duration.", this);
            hasAudioLoadFinished = true;
            yield break;
        }

        loadedCreditsClip = creditsAudioSource.clip;
        if (loadedCreditsClip == null)
        {
            Debug.LogWarning("The credits AudioSource has no clip; using the silent credits duration.", this);
            hasAudioLoadFinished = true;
            yield break;
        }

        if (loadedCreditsClip.loadState != AudioDataLoadState.Loaded &&
            loadedCreditsClip.loadState != AudioDataLoadState.Loading)
        {
            bool loadWasRequested = loadedCreditsClip.LoadAudioData();
            if (!loadWasRequested &&
                loadedCreditsClip.loadState != AudioDataLoadState.Loaded &&
                loadedCreditsClip.loadState != AudioDataLoadState.Loading)
            {
                Debug.LogWarning("Credits audio data could not be loaded; using the silent credits duration.", this);
                hasAudioLoadFinished = true;
                yield break;
            }
        }

        double loadDeadline = Time.realtimeSinceStartupAsDouble + AudioLoadTimeoutSeconds;
        while (loadedCreditsClip.loadState != AudioDataLoadState.Loaded &&
               loadedCreditsClip.loadState != AudioDataLoadState.Failed &&
               Time.realtimeSinceStartupAsDouble < loadDeadline)
        {
            yield return null;
        }

        if (loadedCreditsClip.loadState == AudioDataLoadState.Loaded &&
            IsFinite(loadedCreditsClip.length) &&
            loadedCreditsClip.length > 0f)
        {
            isAudioClipReady = true;
        }
        else if (loadedCreditsClip.loadState == AudioDataLoadState.Failed)
        {
            Debug.LogWarning("Credits audio data failed to load; using the silent credits duration.", this);
        }
        else if (Time.realtimeSinceStartupAsDouble >= loadDeadline)
        {
            Debug.LogWarning("Timed out loading credits audio data; using the silent credits duration.", this);
        }
        else
        {
            Debug.LogWarning("The credits AudioClip has no usable runtime length; using the silent credits duration.", this);
        }

        hasAudioLoadFinished = true;
    }

    private IEnumerator RunCreditsSequence()
    {
        if (creditsVideoPlayer != null && !hasVideoPlaybackFailed)
        {
            double prepareDeadline = Time.realtimeSinceStartupAsDouble + VideoPrepareTimeoutSeconds;
            while (!isVideoPrepared && !hasVideoPlaybackFailed &&
                   Time.realtimeSinceStartupAsDouble < prepareDeadline)
            {
                if (creditsVideoPlayer.isPrepared)
                {
                    OnVideoPrepared(creditsVideoPlayer);
                }

                yield return null;
            }

            if (!isVideoPrepared && !hasVideoPlaybackFailed)
            {
                Debug.LogError("Timed out preparing the credits video; continuing without its lead-in.", this);
                hasVideoPlaybackFailed = true;
            }
        }

        if (isVideoPlaybackStarted && !hasVideoPlaybackFailed && !hasVideoPlaybackEnded)
        {
            float effectiveLeadInSeconds = videoLeadInSeconds;
            double videoLengthSeconds = creditsVideoPlayer.length;
            if (IsFinite(videoLengthSeconds) && videoLengthSeconds > 0d)
            {
                effectiveLeadInSeconds = Mathf.Min(effectiveLeadInSeconds, (float)videoLengthSeconds);
            }

            while (Time.realtimeSinceStartupAsDouble - videoPlaybackStartRealtime < effectiveLeadInSeconds &&
                   !hasVideoPlaybackEnded && !hasVideoPlaybackFailed)
            {
                yield return null;
            }
        }

        PauseVideoForHeldFrame();
        yield return new WaitForEndOfFrame();
        CaptureHeldVideoFrame();

        while (!hasAudioLoadFinished)
        {
            yield return null;
        }

        BeginCreditsRoll();
    }

    private void PauseVideoForHeldFrame()
    {
        if (creditsVideoPlayer == null || !isVideoPrepared)
        {
            return;
        }

        try
        {
            creditsVideoPlayer.Pause();
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"Could not pause the credits video: {exception.Message}", this);
        }
    }

    private void CaptureHeldVideoFrame()
    {
        if (creditsVideoPlayer == null || backgroundImage == null)
        {
            return;
        }

        try
        {
            RenderTexture videoTexture = creditsVideoPlayer.targetTexture;
            if (videoTexture == null || !videoTexture.IsCreated())
            {
                Debug.LogWarning("No available credits video frame could be copied; continuing the roll.", this);
                return;
            }

            runtimeStillTexture = new RenderTexture(videoTexture.descriptor)
            {
                name = "Credits Held Video Frame"
            };

            if (!runtimeStillTexture.Create())
            {
                Debug.LogWarning("Could not create a RenderTexture for the held credits frame.", this);
                ReleaseRuntimeStillTexture();
                return;
            }

            Graphics.Blit(videoTexture, runtimeStillTexture);
            backgroundImage.texture = runtimeStillTexture;
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"Could not copy the held credits video frame: {exception.Message}", this);
            ReleaseRuntimeStillTexture();
        }
    }

    private void BeginCreditsRoll()
    {
        if (hasStartedCreditsRoll)
        {
            return;
        }

        hasStartedCreditsRoll = true;
        bool canPlayAudio = isAudioClipReady &&
                            loadedCreditsClip != null &&
                            creditsAudioSource != null &&
                            creditsAudioSource.isActiveAndEnabled &&
                            creditsAudioSource.clip == loadedCreditsClip;
        float totalDurationSeconds = canPlayAudio
            ? loadedCreditsClip.length
            : silentFallbackDurationSeconds;
        double rollStartDspTime = AudioSettings.dspTime + AudioScheduleLeadSeconds;

        if (canPlayAudio)
        {
            try
            {
                creditsAudioSource.Stop();
                creditsAudioSource.loop = false;
                creditsAudioSource.pitch = 1f;
                creditsAudioSource.PlayScheduled(rollStartDspTime);
                isAudioScheduled = true;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"Could not schedule credits audio: {exception.Message}. Using the silent duration.", this);
                creditsAudioSource.Stop();
                isAudioScheduled = false;
                totalDurationSeconds = silentFallbackDurationSeconds;
            }
        }
        else if (isAudioClipReady)
        {
            Debug.LogWarning("The credits AudioSource is unavailable; using the silent credits duration.", this);
        }

        StartCoroutine(ScrollCredits(rollStartDspTime, totalDurationSeconds));
    }

    private IEnumerator ScrollCredits(double rollStartDspTime, float totalDurationSeconds)
    {
        Vector2 startAnchoredPosition = creditContent.anchoredPosition;
        float scrollDurationSeconds = Mathf.Max(0f, totalDurationSeconds - finalThankYouHoldSeconds);

        while (true)
        {
            double elapsedSeconds = AudioSettings.dspTime - rollStartDspTime;
            float progress = scrollDurationSeconds > 0f
                ? Mathf.Clamp01((float)(elapsedSeconds / scrollDurationSeconds))
                : elapsedSeconds >= 0d ? 1f : 0f;
            creditContent.anchoredPosition = startAnchoredPosition + scrollEndOffset * progress;

            if (elapsedSeconds >= totalDurationSeconds)
            {
                break;
            }

            yield return null;
        }

        creditContent.anchoredPosition = startAnchoredPosition + scrollEndOffset;
        RequestMainMenuTransition();
    }

    private void RequestMainMenuTransition()
    {
        if (hasRequestedMainMenuTransition)
        {
            return;
        }

        hasRequestedMainMenuTransition = true;

        if (sceneFadeTransition == null || string.IsNullOrWhiteSpace(mainMenuScenePath))
        {
            Debug.LogError("Cannot return to the Main Menu because the fade transition or scene path is missing.", this);
            return;
        }

        sceneFadeTransition.BeginFadeToScene(mainMenuScenePath);
    }

    private void SetContentBelowViewport()
    {
        RectTransform screenViewport = ResolveScreenViewport();
        if (screenViewport == null)
        {
            Debug.LogWarning(
                "Could not resolve a screen viewport for the credits; the content will keep its current end position.",
                this);
            scrollEndOffset = Vector2.zero;
            return;
        }

        Transform coordinateSpace = creditContent.parent;
        Canvas.ForceUpdateCanvases();
        creditText.ForceMeshUpdate();
        creditContent.GetWorldCorners(contentWorldCorners);
        screenViewport.GetWorldCorners(viewportWorldCorners);

        float contentTop = GetMaximumY(contentWorldCorners, coordinateSpace);
        float viewportBottom = GetMinimumY(viewportWorldCorners, coordinateSpace);
        creditContent.anchoredPosition += new Vector2(0f, viewportBottom - contentTop);

        Canvas.ForceUpdateCanvases();
        creditText.ForceMeshUpdate();
        creditContent.GetWorldCorners(contentWorldCorners);
        screenViewport.GetWorldCorners(viewportWorldCorners);

        float contentBottom = GetMinimumY(contentWorldCorners, coordinateSpace);
        float viewportTop = GetMaximumY(viewportWorldCorners, coordinateSpace);
        scrollEndOffset = Vector2.up * Mathf.Max(0f, viewportTop - contentBottom);

        if (!TryGetFinalThankYouBounds(screenViewport, out Vector2 boundsMinimum, out Vector2 boundsMaximum))
        {
            Debug.LogWarning(
                "Could not find both final credit labels in TMP character info after ForceMeshUpdate; using the prior end-of-content position.",
                this);
            return;
        }

        Vector2 groupCenter = (boundsMinimum + boundsMaximum) * 0.5f;
        Vector2 canvasShift = screenViewport.rect.center - groupCenter;
        Vector3 worldShift = screenViewport.TransformVector(new Vector3(canvasShift.x, canvasShift.y, 0f));
        Vector3 contentParentShift = coordinateSpace != null
            ? coordinateSpace.InverseTransformVector(worldShift)
            : worldShift;
        scrollEndOffset = new Vector2(contentParentShift.x, contentParentShift.y);
    }

    private RectTransform ResolveScreenViewport()
    {
        Canvas textCanvas = creditText != null ? creditText.GetComponentInParent<Canvas>() : null;
        Canvas rootCanvas = textCanvas != null ? textCanvas.rootCanvas : null;
        RectTransform rootCanvasRect = rootCanvas != null ? rootCanvas.transform as RectTransform : null;
        if (rootCanvasRect != null)
        {
            return rootCanvasRect;
        }

        Debug.LogWarning(
            "Could not resolve the root Canvas RectTransform; using the assigned viewport only if it is not the moving content.",
            this);
        if (creditViewport != null && creditViewport != creditContent)
        {
            return creditViewport;
        }

        RectTransform contentParentRect = creditContent != null ? creditContent.parent as RectTransform : null;
        if (contentParentRect != null)
        {
            Debug.LogWarning("Using the credits content parent as a viewport fallback.", this);
            return contentParentRect;
        }

        return null;
    }

    private bool TryGetFinalThankYouBounds(
        RectTransform canvasRect,
        out Vector2 boundsMinimum,
        out Vector2 boundsMaximum)
    {
        boundsMinimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        boundsMaximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

        Canvas textCanvas = creditText != null ? creditText.GetComponentInParent<Canvas>() : null;
        Canvas rootCanvas = textCanvas != null ? textCanvas.rootCanvas : null;
        if (rootCanvas == null)
        {
            return false;
        }

        Camera canvasCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : rootCanvas.worldCamera != null ? rootCanvas.worldCamera : Camera.main;
        if (rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay && canvasCamera == null)
        {
            return false;
        }

        bool foundHeading = TryAccumulateCharacterSequenceBounds(
            FinalThankYouHeading,
            canvasRect,
            canvasCamera,
            ref boundsMinimum,
            ref boundsMaximum);
        bool foundTagline = TryAccumulateCharacterSequenceBounds(
            FinalThankYouTagline,
            canvasRect,
            canvasCamera,
            ref boundsMinimum,
            ref boundsMaximum);
        return foundHeading && foundTagline;
    }

    private bool TryAccumulateCharacterSequenceBounds(
        string sequence,
        RectTransform canvasRect,
        Camera canvasCamera,
        ref Vector2 boundsMinimum,
        ref Vector2 boundsMaximum)
    {
        TMP_TextInfo textInfo = creditText.textInfo;
        int sequenceStartIndex = -1;
        for (int startIndex = 0; startIndex <= textInfo.characterCount - sequence.Length; startIndex++)
        {
            bool matchesSequence = true;
            for (int sequenceIndex = 0; sequenceIndex < sequence.Length; sequenceIndex++)
            {
                if (textInfo.characterInfo[startIndex + sequenceIndex].character != sequence[sequenceIndex])
                {
                    matchesSequence = false;
                    break;
                }
            }

            if (matchesSequence)
            {
                sequenceStartIndex = startIndex;
                break;
            }
        }

        if (sequenceStartIndex < 0)
        {
            return false;
        }

        bool foundVisibleCharacter = false;
        for (int sequenceIndex = 0; sequenceIndex < sequence.Length; sequenceIndex++)
        {
            TMP_CharacterInfo characterInfo = textInfo.characterInfo[sequenceStartIndex + sequenceIndex];
            if (!characterInfo.isVisible)
            {
                continue;
            }

            if (!AccumulateTextCorner(characterInfo.bottomLeft, canvasRect, canvasCamera, ref boundsMinimum, ref boundsMaximum) ||
                !AccumulateTextCorner(characterInfo.topLeft, canvasRect, canvasCamera, ref boundsMinimum, ref boundsMaximum) ||
                !AccumulateTextCorner(characterInfo.topRight, canvasRect, canvasCamera, ref boundsMinimum, ref boundsMaximum) ||
                !AccumulateTextCorner(characterInfo.bottomRight, canvasRect, canvasCamera, ref boundsMinimum, ref boundsMaximum))
            {
                return false;
            }

            foundVisibleCharacter = true;
        }

        return foundVisibleCharacter;
    }

    private bool AccumulateTextCorner(
        Vector3 textLocalPosition,
        RectTransform canvasRect,
        Camera canvasCamera,
        ref Vector2 boundsMinimum,
        ref Vector2 boundsMaximum)
    {
        Vector3 worldPosition = creditText.transform.TransformPoint(textLocalPosition);
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(canvasCamera, worldPosition);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                screenPosition,
                canvasCamera,
                out Vector2 canvasLocalPosition))
        {
            return false;
        }

        boundsMinimum = Vector2.Min(boundsMinimum, canvasLocalPosition);
        boundsMaximum = Vector2.Max(boundsMaximum, canvasLocalPosition);
        return true;
    }


    private void ReleaseRuntimeStillTexture()
    {
        if (runtimeStillTexture == null)
        {
            return;
        }

        runtimeStillTexture.Release();
        Destroy(runtimeStillTexture);
        runtimeStillTexture = null;
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static bool IsFinite(double value)
    {
        return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    private static float GetMinimumY(Vector3[] worldCorners, Transform coordinateSpace)
    {
        float minimumY = float.PositiveInfinity;
        for (int cornerIndex = 0; cornerIndex < worldCorners.Length; cornerIndex++)
        {
            float y = coordinateSpace != null
                ? coordinateSpace.InverseTransformPoint(worldCorners[cornerIndex]).y
                : worldCorners[cornerIndex].y;
            minimumY = Mathf.Min(minimumY, y);
        }

        return minimumY;
    }

    private static float GetMaximumY(Vector3[] worldCorners, Transform coordinateSpace)
    {
        float maximumY = float.NegativeInfinity;
        for (int cornerIndex = 0; cornerIndex < worldCorners.Length; cornerIndex++)
        {
            float y = coordinateSpace != null
                ? coordinateSpace.InverseTransformPoint(worldCorners[cornerIndex]).y
                : worldCorners[cornerIndex].y;
            maximumY = Mathf.Max(maximumY, y);
        }

        return maximumY;
    }
}

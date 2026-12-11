using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Tracks and presents the desktop's score-based scenario hints.</summary>
public enum ScenarioHintContext
{
    None,
    Desktop,
    Email,
    BrowserVerification,
    Message,
    ThisPC,
    PhoneCallSpamCall,
    PhoneCallInCall,
    PhoneCallDetails
}

/// <summary>Manages hint charges, subtitles, and optional audio for the desktop.</summary>
public sealed class ScenarioHintController : MonoBehaviour
{
    private const int MinimumPreTestScore = 0;
    private const int MaximumPreTestScore = 10;
    private const int ThreeHintScoreMaximum = 3;
    private const int TwoHintScoreMaximum = 7;
    private const float SubtitleVisibleDurationSeconds = 3f;
    private const float SubtitleFadeDurationSeconds = 0.75f;
    private const float NarrationMusicDuckMultiplier = 0.5f;
    private const float MinimumAudioPitchMagnitude = 0.01f;
    private const string RemainingHintsPreferencePrefix = "ScenarioHint.Remaining.";
    private const string IncorrectScenarioHintAwardPreferencePrefix = "ScenarioHint.IncorrectScenarioAward.";
    private const string PhoneCallHintRetiredPreferencePrefix = "ScenarioHint.PhoneCallRetired.";
    private const string DesktopSubtitle = "Let me check around the desktop again. I should also check my notifications to see what's next.";
    private const string EmailSubtitle = "Why is this email rushing me to verify my account? I should be careful before taking any action.";
    private const string BrowserVerificationSubtitle = "The website address looks unfamiliar. I should carefully check the URL before proceeding.";
    private const string MessageSubtitle = "Why is my friend asking me to download this file? I should take a closer look at the message.";
    private const string ThisPCSubtitle = "Is this really a PDF file? I should check its file extension and other details before opening it.";
    private const string PhoneCallSpamCallSubtitle = "This number isn't saved in my contacts. I should consider whether it's safe to keep receiving calls from it.";
    private const string PhoneCallInCallSubtitle = "Why is this unknown number asking for my verification code? I should be careful about sharing it.";
    private const string PhoneCallDetailsSubtitle = "This number has contacted me unexpectedly. I should think twice before allowing future calls.";

    [Header("Hint Audio")]
    [SerializeField] private AudioClip desktopHintAudioClip;
    [SerializeField] private AudioClip emailHintAudioClip;
    [SerializeField] private AudioClip browserHintAudioClip;
    [SerializeField] private AudioClip messageHintAudioClip;
    [SerializeField] private AudioClip thisPCHintAudioClip;
    [SerializeField] private AudioClip phoneCallSpamCallHintAudioClip;
    [SerializeField] private AudioClip phoneCallInCallHintAudioClip;
    [SerializeField] private AudioClip phoneCallDetailsHintAudioClip;

    private GameObject speakerOnObject;
    private GameObject speakerOffObject;
    private GameObject hintCountObject;
    private GameObject soundIconMask;
    private TMP_Text hintCountText;
    private Button soundButton;
    private GameObject subtitlePanel;
    private TMP_Text subtitleText;
    private CanvasGroup subtitleCanvasGroup;
    private AudioSource audioSource;
    private ChecklistController checklistController;
    private ScenarioHintContext activeHintContext;
    private int remainingHintCount;
    private bool hasSavedPreTestScore;
    private bool hasHandledPreTestCompletion;
    private bool hintAccessEnabled;
    private bool hintControlVisible;
    private string remainingHintsPreferenceKey;
    private bool isPhoneCallSavePending;
    private bool hintControlVisibleBeforePhoneCallSave;
    private bool hintAccessEnabledBeforePhoneCallSave;
    private int phoneCallSaveUserId;

    private Coroutine subtitleFadeCoroutine;

    private void Awake()
    {
        ResolveUiReferences();
        ConfigureAudioSource();
        InitializeDisplay();
    }

    private void OnEnable()
    {
        ResolveUiReferences();
        BindUiEvents();
        SubscribeToPreTestCompletion();
    }

    private void Start()
    {
        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
        {
            audioManager.RouteAudioSourceToSfx(audioSource);
        }

        if (!hasHandledPreTestCompletion)
        {
            RestoreSavedHintState();
        }
    }

    private void OnDisable()
    {
        UnsubscribeFromPreTestCompletion();
        UnbindUiEvents();
        StopAllCoroutines();
        subtitleFadeCoroutine = null;
        StopNarrationAndRestoreMusic();
        HideSubtitle();
    }

    /// <summary>Sets the scenario context used by the next hint-button click.</summary>
    /// <param name="context">The currently active hint context.</param>
    public void SetHintContext(ScenarioHintContext context)
    {
        switch (context)
        {
            case ScenarioHintContext.Desktop:
            case ScenarioHintContext.Email:
            case ScenarioHintContext.BrowserVerification:
            case ScenarioHintContext.Message:
            case ScenarioHintContext.ThisPC:
            case ScenarioHintContext.PhoneCallSpamCall:
            case ScenarioHintContext.PhoneCallInCall:
            case ScenarioHintContext.PhoneCallDetails:
                activeHintContext = context;
                break;
            default:
                activeHintContext = ScenarioHintContext.None;
                break;
        }
    }

    /// <summary>Enables or disables hint use after the player completes the hint introduction.</summary>
    /// <param name="enabled">Whether the current profile may spend its saved hint charges.</param>
    public void SetHintAccessEnabled(bool enabled)
    {
        hintAccessEnabled = enabled && !IsPhoneCallHintRetiredForCurrentProfile();
        UpdateHintDisplay();
    }

    /// <summary>Shows or hides the Sound hint control's visual children without disabling its root/controller.</summary>
    /// <param name="visible">Whether the On, Off, and count visuals should be visible.</param>
    public void SetHintControlVisible(bool visible)
    {
        hintControlVisible = visible && !IsPhoneCallHintRetiredForCurrentProfile();
        UpdateHintDisplay();
    }

    /// <summary>Temporarily hides and disables hints while the Phone Call result save is in progress.</summary>
    public void BeginPhoneCallCompletionSave()
    {
        if (isPhoneCallSavePending || IsPhoneCallHintRetiredForCurrentProfile())
        {
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        phoneCallSaveUserId = databaseManager != null ? databaseManager.CurrentUserId : 0;
        hintControlVisibleBeforePhoneCallSave = hintControlVisible;
        hintAccessEnabledBeforePhoneCallSave = hintAccessEnabled;
        isPhoneCallSavePending = true;
        hintControlVisible = false;
        hintAccessEnabled = false;
        UpdateHintDisplay();
    }

    /// <summary>Restores the previous hint state after a failed Phone Call save so the player can retry.</summary>
    public void CancelPhoneCallCompletionSave()
    {
        if (!isPhoneCallSavePending)
        {
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        bool sameProfile = databaseManager != null &&
                           databaseManager.CurrentUserId == phoneCallSaveUserId;
        isPhoneCallSavePending = false;
        if (sameProfile && !IsPhoneCallHintRetiredForCurrentProfile())
        {
            hintControlVisible = hintControlVisibleBeforePhoneCallSave;
            hintAccessEnabled = hintAccessEnabledBeforePhoneCallSave;
        }

        phoneCallSaveUserId = 0;
        UpdateHintDisplay();
    }

    /// <summary>Permanently retires this profile's Sound hint control after successful Phone Call completion.</summary>
    /// <returns>True when the profile retirement flag is stored and verified.</returns>
    public bool RetireHintControlAfterPhoneCallCompletion()
    {
        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady || databaseManager.CurrentUserId <= 0)
        {
            Debug.LogWarning("The Phone Call hint control could not be retired without an active profile.", this);
            return false;
        }

        int userId = databaseManager.CurrentUserId;
        string preferenceKey = CreatePhoneCallHintRetiredPreferenceKey(userId);
        PlayerPrefs.SetInt(preferenceKey, 1);
        PlayerPrefs.Save();
        bool preferenceSaved = PlayerPrefs.GetInt(preferenceKey, 0) == 1;

        isPhoneCallSavePending = false;
        phoneCallSaveUserId = 0;
        hintControlVisible = false;
        hintAccessEnabled = false;
        UpdateHintDisplay();
        if (!preferenceSaved)
        {
            Debug.LogWarning("The Phone Call hint retirement flag could not be verified for profile " + userId + ".", this);
        }

        return preferenceSaved;
    }

    private bool IsPhoneCallHintRetiredForCurrentProfile()
    {
        DatabaseManager databaseManager = DatabaseManager.Instance;
        return databaseManager != null && databaseManager.CurrentUserId > 0 &&
               PlayerPrefs.GetInt(CreatePhoneCallHintRetiredPreferenceKey(databaseManager.CurrentUserId), 0) == 1;
    }

    private static string CreatePhoneCallHintRetiredPreferenceKey(int userId)
    {
        return PhoneCallHintRetiredPreferencePrefix + userId;
    }

    /// <summary>Initializes hint charges from the newly saved pre-test score.</summary>
    public void HandlePreTestCompleted()
    {
        if (IsPhoneCallHintRetiredForCurrentProfile())
        {
            hintAccessEnabled = false;
            hintControlVisible = false;
            UpdateHintDisplay();
            return;
        }

        hasHandledPreTestCompletion = true;
        hasSavedPreTestScore = false;
        hintAccessEnabled = false;
        remainingHintCount = 0;
        remainingHintsPreferenceKey = null;
        UpdateHintDisplay();

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (!HasActiveDatabaseSession(databaseManager) ||
            !databaseManager.TryGetPreTestScore(databaseManager.CurrentUserId, out int score))
        {
            return;
        }

        remainingHintsPreferenceKey = CreateRemainingHintsPreferenceKey(databaseManager);
        remainingHintCount = GetHintAllowance(score);
        hasSavedPreTestScore = true;
        SaveRemainingHintCount();
        UpdateHintDisplay();
    }

    /// <summary>Awards one additional hint the first time this profile completes an incorrect scenario.</summary>
    /// <param name="scenarioId">A stable identifier for the incorrect scenario.</param>
    /// <returns>True when a valid first-time award was saved; otherwise, false.</returns>
    public bool AwardHintForIncorrectScenario(string scenarioId)
    {
        if (string.IsNullOrWhiteSpace(scenarioId))
        {
            return false;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (!HasActiveDatabaseSession(databaseManager) ||
            !databaseManager.TryGetPreTestScore(databaseManager.CurrentUserId, out int score))
        {
            hasSavedPreTestScore = false;
            remainingHintCount = 0;
            remainingHintsPreferenceKey = null;
            UpdateHintDisplay();
            return false;
        }

        int userId = databaseManager.CurrentUserId;
        string profileRemainingHintsKey = CreateRemainingHintsPreferenceKey(userId);
        string awardMarkerKey = CreateIncorrectScenarioHintAwardPreferenceKey(userId, scenarioId.Trim());
        remainingHintsPreferenceKey = profileRemainingHintsKey;

        int savedHintCount = PlayerPrefs.HasKey(profileRemainingHintsKey)
            ? PlayerPrefs.GetInt(profileRemainingHintsKey)
            : GetHintAllowance(score);
        savedHintCount = Mathf.Max(savedHintCount, 0);
        remainingHintCount = savedHintCount;
        hasSavedPreTestScore = true;

        if (PlayerPrefs.GetInt(awardMarkerKey, 0) == 1 || savedHintCount == int.MaxValue)
        {
            UpdateHintDisplay();
            return false;
        }

        int awardedHintCount = savedHintCount + 1;
        PlayerPrefs.SetInt(profileRemainingHintsKey, awardedHintCount);
        PlayerPrefs.SetInt(awardMarkerKey, 1);
        PlayerPrefs.Save();

        bool awardSaved = PlayerPrefs.GetInt(profileRemainingHintsKey, -1) == awardedHintCount &&
                          PlayerPrefs.GetInt(awardMarkerKey, 0) == 1;
        if (awardSaved)
        {
            remainingHintCount = awardedHintCount;
        }

        UpdateHintDisplay();
        return awardSaved;
    }

    private void ResolveUiReferences()
    {
        Transform sceneRoot = transform.root;
        Transform soundRoot = sceneRoot.Find("Canvas/Taskbar/Sound");
        if (soundRoot == null && sceneRoot.name == "Canvas")
        {
            soundRoot = sceneRoot.Find("Taskbar/Sound");
        }

        if (soundRoot != null)
        {
            speakerOnObject = soundRoot.Find("On")?.gameObject;
            speakerOffObject = soundRoot.Find("Off")?.gameObject;
            Transform hintCountTransform = soundRoot.Find("Bullet");
            hintCountObject = hintCountTransform == null ? null : hintCountTransform.gameObject;
            Transform hintCountTextTransform = hintCountTransform == null ? null : hintCountTransform.Find("Text");
            hintCountText = GetTextComponent(hintCountTextTransform == null ? null : hintCountTextTransform.gameObject);
            soundIconMask = soundRoot.Find("VisibilityMask")?.gameObject;
            soundButton = soundRoot.GetComponent<Button>();
        }

        Transform subtitleTransform = sceneRoot.Find("Canvas/ScenarioHintSubtitle");
        if (subtitleTransform == null && sceneRoot.name == "Canvas")
        {
            subtitleTransform = sceneRoot.Find("ScenarioHintSubtitle");
        }

        if (subtitleTransform != null)
        {
            subtitlePanel = subtitleTransform.gameObject;
            subtitleText = GetTextComponent(subtitleTransform.Find("Text")?.gameObject);
            subtitleCanvasGroup = subtitlePanel.GetComponent<CanvasGroup>();
            if (subtitleCanvasGroup == null)
            {
                subtitleCanvasGroup = subtitlePanel.AddComponent<CanvasGroup>();
            }

            subtitleCanvasGroup.interactable = false;
            subtitleCanvasGroup.blocksRaycasts = false;

            Canvas subtitleCanvas = subtitlePanel.GetComponent<Canvas>();
            if (subtitleCanvas == null)
            {
                subtitleCanvas = subtitlePanel.AddComponent<Canvas>();
            }

            subtitleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            subtitleCanvas.overrideSorting = true;
            subtitleCanvas.sortingOrder = 120;
        }

        Transform checklistTransform = sceneRoot.Find("Software/Checklist");
        checklistController = checklistTransform != null
            ? checklistTransform.GetComponent<ChecklistController>()
            : null;
    }

    private static TMP_Text GetTextComponent(GameObject target)
    {
        if (target == null)
        {
            return null;
        }

        TMP_Text text = target.GetComponent<TMP_Text>();
        return text != null ? text : target.GetComponentInChildren<TMP_Text>(true);
    }

    private void ConfigureAudioSource()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
        {
            audioManager.RouteAudioSourceToSfx(audioSource);
        }
    }

    private void InitializeDisplay()
    {
        activeHintContext = ScenarioHintContext.None;
        remainingHintCount = 0;
        hasSavedPreTestScore = false;
        hintControlVisible = false;
        UpdateHintDisplay();
        HideSubtitle();
    }

    private void BindUiEvents()
    {
        if (soundButton == null)
        {
            return;
        }

        soundButton.onClick.RemoveListener(HandleHintButtonClicked);
        soundButton.onClick.AddListener(HandleHintButtonClicked);
    }

    private void UnbindUiEvents()
    {
        if (soundButton != null)
        {
            soundButton.onClick.RemoveListener(HandleHintButtonClicked);
        }
    }

    private void SubscribeToPreTestCompletion()
    {
        if (checklistController == null)
        {
            return;
        }

        checklistController.PreTestCompleted -= HandlePreTestCompleted;
        checklistController.PreTestCompleted += HandlePreTestCompleted;
    }

    private void UnsubscribeFromPreTestCompletion()
    {
        if (checklistController != null)
        {
            checklistController.PreTestCompleted -= HandlePreTestCompleted;
        }

        checklistController = null;
    }

    /// <summary>Restores the saved pre-test score and remaining hint count for the active profile.</summary>
    public void RestoreSavedHintState()
    {
        LoadSavedPreTestState();
    }

    private void LoadSavedPreTestState()
    {
        if (IsPhoneCallHintRetiredForCurrentProfile())
        {
            hintControlVisible = false;
            hintAccessEnabled = false;
            UpdateHintDisplay();
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (!HasActiveDatabaseSession(databaseManager) ||
            !databaseManager.TryGetPreTestScore(databaseManager.CurrentUserId, out int score))
        {
            hasSavedPreTestScore = false;
            remainingHintCount = 0;
            remainingHintsPreferenceKey = null;
            UpdateHintDisplay();
            return;
        }

        remainingHintsPreferenceKey = CreateRemainingHintsPreferenceKey(databaseManager);
        int hintAllowance = GetHintAllowance(score);
        if (PlayerPrefs.HasKey(remainingHintsPreferenceKey))
        {
            int savedHintCount = PlayerPrefs.GetInt(remainingHintsPreferenceKey);
            remainingHintCount = Mathf.Max(savedHintCount, 0);
            if (remainingHintCount != savedHintCount)
            {
                SaveRemainingHintCount();
            }
        }
        else
        {
            remainingHintCount = hintAllowance;
            SaveRemainingHintCount();
        }

        hasSavedPreTestScore = true;
        UpdateHintDisplay();
    }

    private static bool HasActiveDatabaseSession(DatabaseManager databaseManager)
    {
        return databaseManager != null &&
               databaseManager.IsDatabaseReady &&
               databaseManager.CurrentUserId > 0 &&
               databaseManager.CurrentRunId > 0;
    }

    /// <summary>Migrates a legacy session-scoped hint count to durable profile-scoped storage without replacing an existing profile count.</summary>
    /// <param name="userId">The database ID of the selected profile.</param>
    /// <param name="previousSessionId">The prior session associated with the profile's saved progress.</param>
    internal static void MigrateRemainingHintCountToProfile(int userId, int previousSessionId)
    {
        if (userId <= 0 || previousSessionId <= 0)
        {
            return;
        }

        try
        {
            string profilePreferenceKey = CreateRemainingHintsPreferenceKey(userId);
            if (PlayerPrefs.HasKey(profilePreferenceKey))
            {
                return;
            }

            string legacyPreferenceKey = CreateLegacyRemainingHintsPreferenceKey(userId, previousSessionId);
            if (!PlayerPrefs.HasKey(legacyPreferenceKey))
            {
                return;
            }

            PlayerPrefs.SetInt(profilePreferenceKey, PlayerPrefs.GetInt(legacyPreferenceKey));
            PlayerPrefs.Save();
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("The saved Sound hint count could not be migrated to profile storage: " + exception.Message);
        }
    }

    private static string CreateRemainingHintsPreferenceKey(DatabaseManager databaseManager)
    {
        return CreateRemainingHintsPreferenceKey(databaseManager.CurrentUserId);
    }

    private static string CreateRemainingHintsPreferenceKey(int userId)
    {
        return RemainingHintsPreferencePrefix + userId;
    }

    private static string CreateIncorrectScenarioHintAwardPreferenceKey(int userId, string scenarioId)
    {
        return IncorrectScenarioHintAwardPreferencePrefix + userId + "." + scenarioId;
    }

    private static string CreateLegacyRemainingHintsPreferenceKey(int userId, int sessionId)
    {
        return RemainingHintsPreferencePrefix + userId + "." + sessionId;
    }

    private static int GetHintAllowance(int score)
    {
        int clampedScore = Mathf.Clamp(score, MinimumPreTestScore, MaximumPreTestScore);
        if (clampedScore <= ThreeHintScoreMaximum)
        {
            return 3;
        }

        return clampedScore <= TwoHintScoreMaximum ? 2 : 1;
    }

    private void SaveRemainingHintCount()
    {
        if (string.IsNullOrEmpty(remainingHintsPreferenceKey))
        {
            return;
        }

        PlayerPrefs.SetInt(remainingHintsPreferenceKey, remainingHintCount);
        PlayerPrefs.Save();
    }

    private void UpdateHintDisplay()
    {
        bool isPhoneCallControlSuppressed = isPhoneCallSavePending || IsPhoneCallHintRetiredForCurrentProfile();
        if (isPhoneCallControlSuppressed)
        {
            if (speakerOnObject != null) speakerOnObject.SetActive(false);
            if (speakerOffObject != null) speakerOffObject.SetActive(false);
            if (hintCountObject != null) hintCountObject.SetActive(false);
            if (soundIconMask != null) soundIconMask.SetActive(false);
            if (soundButton != null) soundButton.interactable = false;
            return;
        }

        bool hasVisualHintAvailable = hasSavedPreTestScore && remainingHintCount > 0;
        bool canUseHint = hintAccessEnabled && hasVisualHintAvailable;
        if (speakerOnObject != null)
        {
            speakerOnObject.SetActive(hintControlVisible && hasVisualHintAvailable);
        }

        if (speakerOffObject != null)
        {
            speakerOffObject.SetActive(hintControlVisible && !hasVisualHintAvailable);
        }

        if (hintCountObject != null)
        {
            hintCountObject.SetActive(hintControlVisible && hasSavedPreTestScore);
        }

        if (hintCountText != null && hasSavedPreTestScore)
        {
            hintCountText.text = remainingHintCount.ToString();
        }

        if (soundIconMask != null)
        {
            soundIconMask.SetActive(!hintControlVisible);
        }

        if (soundButton != null)
        {
            soundButton.interactable = hintControlVisible && canUseHint;
        }
    }

    private void HandleHintButtonClicked()
    {
        if (!hintAccessEnabled ||
            !hasSavedPreTestScore ||
            remainingHintCount <= 0 ||
            activeHintContext == ScenarioHintContext.None ||
            isPhoneCallSavePending ||
            IsPhoneCallHintRetiredForCurrentProfile())
        {
            return;
        }

        remainingHintCount--;
        SaveRemainingHintCount();
        UpdateHintDisplay();

        switch (activeHintContext)
        {
            case ScenarioHintContext.Desktop:
                ShowSubtitle(DesktopSubtitle, desktopHintAudioClip);
                break;
            case ScenarioHintContext.Email:
                ShowSubtitle(EmailSubtitle, emailHintAudioClip);
                break;
            case ScenarioHintContext.BrowserVerification:
                ShowSubtitle(BrowserVerificationSubtitle, browserHintAudioClip);
                break;
            case ScenarioHintContext.Message:
                ShowSubtitle(MessageSubtitle, messageHintAudioClip);
                break;
            case ScenarioHintContext.ThisPC:
                ShowSubtitle(ThisPCSubtitle, thisPCHintAudioClip);
                break;
            case ScenarioHintContext.PhoneCallSpamCall:
                ShowSubtitle(PhoneCallSpamCallSubtitle, phoneCallSpamCallHintAudioClip);
                break;
            case ScenarioHintContext.PhoneCallInCall:
                ShowSubtitle(PhoneCallInCallSubtitle, phoneCallInCallHintAudioClip);
                break;
            case ScenarioHintContext.PhoneCallDetails:
                ShowSubtitle(PhoneCallDetailsSubtitle, phoneCallDetailsHintAudioClip);
                break;
        }
    }

    private void ShowSubtitle(string subtitle, AudioClip clip)
    {
        StopSubtitlePresentation();

        if (subtitlePanel != null)
        {
            subtitlePanel.SetActive(true);
        }

        if (subtitleText != null)
        {
            subtitleText.text = subtitle;
        }

        if (subtitleCanvasGroup != null)
        {
            subtitleCanvasGroup.alpha = 1f;
        }

        bool narrationStarted = audioSource != null && clip != null;
        if (narrationStarted)
        {
            audioSource.PlayOneShot(clip);
            AudioManager audioManager = AudioManager.Instance;
            if (audioManager != null)
            {
                audioManager.BeginMusicDucking(NarrationMusicDuckMultiplier);
            }
        }

        float visibleDurationSeconds = narrationStarted
            ? GetNarrationDurationSeconds(clip)
            : SubtitleVisibleDurationSeconds;
        subtitleFadeCoroutine = StartCoroutine(
            FadeSubtitleAfterDelay(visibleDurationSeconds, narrationStarted));
    }

    private float GetNarrationDurationSeconds(AudioClip clip)
    {
        float pitchMagnitude = Mathf.Max(Mathf.Abs(audioSource.pitch), MinimumAudioPitchMagnitude);
        return Mathf.Max(0f, clip.length / pitchMagnitude);
    }

    private void StopSubtitlePresentation()
    {
        if (subtitleFadeCoroutine != null)
        {
            StopCoroutine(subtitleFadeCoroutine);
            subtitleFadeCoroutine = null;
        }

        StopNarrationAndRestoreMusic();
    }

    private void StopNarrationAndRestoreMusic()
    {
        if (audioSource != null)
        {
            audioSource.Stop();
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
        {
            audioManager.EndMusicDucking();
        }
    }

    private IEnumerator FadeSubtitleAfterDelay(float visibleDurationSeconds, bool narrationStarted)
    {
        yield return new WaitForSecondsRealtime(visibleDurationSeconds);
        if (narrationStarted)
        {
            AudioManager audioManager = AudioManager.Instance;
            if (audioManager != null)
            {
                audioManager.EndMusicDucking();
            }
        }

        float elapsedSeconds = 0f;
        while (elapsedSeconds < SubtitleFadeDurationSeconds)
        {
            elapsedSeconds += Time.unscaledDeltaTime;
            if (subtitleCanvasGroup != null)
            {
                subtitleCanvasGroup.alpha = Mathf.Lerp(
                    1f,
                    0f,
                    Mathf.Clamp01(elapsedSeconds / SubtitleFadeDurationSeconds)
                );
            }

            yield return null;
        }

        HideSubtitle();
        subtitleFadeCoroutine = null;
    }

    private void HideSubtitle()
    {
        if (subtitleCanvasGroup != null)
        {
            subtitleCanvasGroup.alpha = 0f;
        }

        if (subtitlePanel != null)
        {
            subtitlePanel.SetActive(false);
        }
    }
}

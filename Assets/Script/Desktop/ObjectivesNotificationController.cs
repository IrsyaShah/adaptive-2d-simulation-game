using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Schedules and displays persistent objective notifications on the desktop.
/// </summary>
public sealed class ObjectivesNotificationController : MonoBehaviour
{
    [Header("Objective Notifications")]
    [Tooltip("Ordered objective copy and stable IDs used for desktop notifications.")]
    [SerializeField] private ObjectivesCatalog objectivesCatalog;

    [Tooltip("Unscaled delay before an unseen objective notification is considered.")]
    [SerializeField, Min(0f)] private float notificationDelaySeconds = 2f;

    [Tooltip("Unscaled duration of each banner slide transition.")]
    [SerializeField, Min(0f)] private float bannerTransitionDurationSeconds = 0.4f;

    [Tooltip("Unscaled time the banner remains fully visible before sliding away.")]
    [SerializeField, Min(0f)] private float bannerVisibleDurationSeconds = 3f;

    [Tooltip("Unscaled delay before restoring the final Checklist review notification after desktop entry.")]
    [SerializeField, Min(0f)] private float checklistFinalReviewEntryDelaySeconds = 1.5f;

    private const string NoMessagesTitle = "No New Messages";
    private const string NoMessagesMessage = "You have no messages at the moment.";
    private const string ChecklistTaskObjectiveId = "checklist-review";
    private const string PreviousChecklistTaskObjectiveId = "email-introduction";
    private const string LegacyChecklistTaskObjectiveId = "explore-workspace";
    private const string ScenarioObjectiveId = "email-task-started";
    private const string PreviousScenarioObjectiveId = "email-threat-detection";
    private const string LegacyScenarioObjectiveId = "message-safety-mission";
    private const string ScenarioCompletionObjectiveId = "email-task-completed";
    private const string LegacyScenarioCompletionObjectiveId = "message-safety-completed";
    private const string MessageTaskStartedObjectiveId = "message-task-started";
    private const string MessageTaskCompletedObjectiveId = "message-task-completed";
    private const string MessageScenarioCompletionScenarioId = "2";
    private const string PhoneCallTaskCompletedObjectiveId = "phone-call-completed";
    private const string PhoneCallScenarioCompletionScenarioId = "3";
    private const string ChecklistFinalReviewObjectiveId = "checklist-final-review";
    private const string ScenarioCompletionScenarioId = "email-scenario";
    private const string PreviousScenarioCompletionScenarioId = "email-security";
    private const string LegacyScenarioCompletionScenarioId = "message-safety-001";

    private Button notificationButton;
    private GameObject redBullet;
    private GameObject notificationPanel;
    private RectTransform notificationPanelRectTransform;
    private TMP_Text notificationTitle;
    private TMP_Text notificationMessage;
    private GameObject notificationMessageIcon;
    private GameObject notificationSlide;
    private RectTransform notificationSlideRectTransform;
    private TMP_Text notificationSlideTitle;
    private TMP_Text notificationSlideMessage;
    private GameObject notificationSlideMessageIcon;
    private GameObject notificationDismissOverlay;
    private AudioSource notificationAudioSource;
    private DesktopTutorialController tutorialController;
    private ChecklistController checklistController;
    private HintIntroductionController hintIntroductionController;
    private ObjectivesCatalog.ObjectiveEntry pendingObjective;
    private readonly Queue<BannerReminder> bannerReminderQueue = new Queue<BannerReminder>();
    private Coroutine notificationDelayRoutine;
    private Coroutine notificationRoutine;
    private Coroutine bannerReminderRoutine;
    private Coroutine checklistFinalReviewRestoreRoutine;

    private sealed class BannerReminder
    {
        public readonly string Title;
        public readonly string Message;

        public BannerReminder(string title, string message)
        {
            Title = title;
            Message = message;
        }
    }
    private Vector2 notificationSlideAnchoredPosition;
    private Vector2 notificationSlideOffscreenPosition;
    private bool referencesValid;
    private bool isInitialized;
    private bool buttonListenerSubscribed;
    private bool tutorialEventSubscribed;
    private bool checklistEventSubscribed;
    private bool hintIntroductionEventSubscribed;
    private bool isNotificationPanelOpen;
    private string openedObjectiveNotificationPanelId;
    private bool isBannerActive;
    private bool isReminderBannerActive;
    private bool notificationScheduleRequested;
    private bool phoneCallCompletionRequested;
    private bool checklistFinalReviewRequested;
    private bool isObjectiveRedBulletVisible;
    private bool isTutorialNotificationCueVisible;
    private string reminderPreviousTitle;
    private string reminderPreviousMessage;
    private bool reminderPreviousMessageIconVisible;
    private int scenarioReminderRotationUserId;
    private string scenarioReminderRotationEligibilityKey = string.Empty;
    private int nextScenarioReminderIndex;
    private string displayedScenarioReminderId;

    /// <summary>
    /// Raised after an objective's notification presentation is persisted.
    /// </summary>
    public event System.Action ObjectiveNotificationPresented;

    /// <summary>
    /// Raised with the stable ID after an objective is presented or restored as pending.
    /// </summary>
    public event System.Action<string> ObjectivePresentedWithId;

    /// <summary>
    /// Raised with the stable ID after an objective banner has completed its slide-out.
    /// </summary>
    public event System.Action<string> ObjectiveBannerFinished;

    /// <summary>
    /// Displays a transient taskbar reminder without changing pending objective state,
    /// notification persistence, badges, or the notification panel.
    /// </summary>
    /// <param name="title">The title displayed in the reminder banner.</param>
    /// <param name="message">The message displayed in the reminder banner.</param>
    public void ShowScenarioReminder(string title, string message)
    {
        if (!referencesValid || !isActiveAndEnabled || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        bannerReminderQueue.Enqueue(new BannerReminder(title, message));
        if (bannerReminderRoutine == null)
        {
            bannerReminderRoutine = StartCoroutine(ShowQueuedBannerReminders());
        }
    }

    /// <summary>
    /// Announces and presents the completed-scenario objective after its scenario is saved.
    /// Existing unread objectives remain pending and are not replaced.
    /// </summary>
    public void PresentScenarioCompletionNotification()
    {
        if (!referencesValid || !isActiveAndEnabled || !isInitialized || objectivesCatalog == null ||
            !TryGetCurrentDatabase(out DatabaseManager databaseManager) ||
            !HasCompletedCurrentOrLegacyScenario(databaseManager, databaseManager.CurrentUserId))
        {
            return;
        }

        int currentUserId = databaseManager.CurrentUserId;
        ClearDismissedScenarioReminder(databaseManager, currentUserId);
        if (databaseManager.HasSeenObjective(currentUserId, ScenarioCompletionObjectiveId) ||
            databaseManager.HasSeenObjective(currentUserId, LegacyScenarioCompletionObjectiveId))
        {
            return;
        }

        if (!TryGetScenarioCompletionObjective(out ObjectivesCatalog.ObjectiveEntry objective))
        {
            Debug.LogWarning(
                "The objective catalog does not contain the scenario completion task ID '" +
                ScenarioCompletionObjectiveId + "'.",
                this);
            return;
        }

        if (databaseManager.HasSeenObjective(currentUserId, objective.StableId))
        {
            return;
        }

        if (pendingObjective != null)
        {
            return;
        }

        if (isNotificationPanelOpen)
        {
            notificationScheduleRequested = true;
            return;
        }

        if (isBannerActive || notificationRoutine != null)
        {
            return;
        }

        if (notificationDelayRoutine != null)
        {
            StopCoroutine(notificationDelayRoutine);
            notificationDelayRoutine = null;
        }

        bool wasPreviouslyAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            currentUserId,
            objective.StableId);
        if (!wasPreviouslyAnnounced &&
            !databaseManager.MarkObjectiveNotificationAnnounced(currentUserId, objective.StableId))
        {
            Debug.LogWarning("The scenario completion notification announcement could not be persisted.", this);
            return;
        }

        pendingObjective = objective;
        SetNotificationSlideCopy(objective);
        SetRedBulletVisible(true);
        ObjectiveNotificationPresented?.Invoke();
        ObjectivePresentedWithId?.Invoke(objective.StableId);
        if (pendingObjective != null)
        {
            if (!wasPreviouslyAnnounced)
            {
                PlayNotificationSoundIfNeeded(databaseManager, currentUserId, objective);
            }

            notificationRoutine = StartCoroutine(ShowBannerRoutine(objective.StableId));
        }
    }

    /// <summary>Presents the Message completion objective after its committed result is dismissed.</summary>
    public void PresentMessageTaskCompletionNotification()
    {
        if (!referencesValid || !isActiveAndEnabled || !isInitialized || objectivesCatalog == null ||
            !TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return;
        }

        int currentUserId = databaseManager.CurrentUserId;
        if (HasCompletedCurrentOrLegacyScenario(databaseManager, currentUserId) &&
            !databaseManager.HasSeenObjective(currentUserId, ScenarioCompletionObjectiveId) &&
            !databaseManager.HasSeenObjective(currentUserId, LegacyScenarioCompletionObjectiveId))
        {
            PresentScenarioCompletionNotification();
            return;
        }

        if (!databaseManager.HasCompletedScenario(currentUserId, MessageScenarioCompletionScenarioId) ||
            !databaseManager.HasDismissedMessageScenarioFeedback(currentUserId) ||
            databaseManager.HasSeenObjective(currentUserId, MessageTaskCompletedObjectiveId))
        {
            return;
        }

        if (!objectivesCatalog.TryGetObjective(
                MessageTaskCompletedObjectiveId,
                out ObjectivesCatalog.ObjectiveEntry objective))
        {
            Debug.LogWarning(
                "The objectives catalog does not contain Message completion ID '" +
                MessageTaskCompletedObjectiveId + "'.",
                this);
            return;
        }

        PresentObjectiveNotification(databaseManager, currentUserId, objective, false);
    }

    private bool PresentObjectiveNotification(
        DatabaseManager databaseManager,
        int userId,
        ObjectivesCatalog.ObjectiveEntry objective,
        bool replaySoundForPreviouslyAnnouncedObjective)
    {
        if (pendingObjective != null || isBannerActive || notificationRoutine != null || isNotificationPanelOpen)
        {
            notificationScheduleRequested = true;
            return false;
        }

        if (databaseManager.HasSeenObjective(userId, objective.StableId))
        {
            return false;
        }

        if (notificationDelayRoutine != null)
        {
            StopCoroutine(notificationDelayRoutine);
            notificationDelayRoutine = null;
        }

        bool wasPreviouslyAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            userId,
            objective.StableId);
        if (!wasPreviouslyAnnounced &&
            !databaseManager.MarkObjectiveNotificationAnnounced(userId, objective.StableId))
        {
            Debug.LogWarning(
                "The objective notification announcement could not be persisted for " + objective.StableId + ".",
                this);
            return false;
        }

        pendingObjective = objective;
        SetNotificationSlideCopy(objective);
        SetRedBulletVisible(true);
        ObjectiveNotificationPresented?.Invoke();
        ObjectivePresentedWithId?.Invoke(objective.StableId);
        if (pendingObjective != null)
        {
            if (!wasPreviouslyAnnounced || replaySoundForPreviouslyAnnouncedObjective)
            {
                PlayNotificationSoundIfNeeded(databaseManager, userId, objective);
            }

            notificationRoutine = StartCoroutine(ShowBannerRoutine(objective.StableId));
        }

        return true;
    }

    /// <summary>
    /// Retires the Message task reminder after its completed scenario feedback has been dismissed.
    /// </summary>
    public void RetireCompletedMessageTaskReminder()
    {
        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return;
        }

        int currentUserId = databaseManager.CurrentUserId;
        if (!databaseManager.HasCompletedScenario(currentUserId, MessageScenarioCompletionScenarioId) ||
            !databaseManager.HasDismissedMessageScenarioFeedback(currentUserId))
        {
            return;
        }

        if (databaseManager.HasObjectiveNotificationBeenAnnounced(currentUserId, MessageTaskStartedObjectiveId) &&
            !databaseManager.MarkObjectiveSeen(currentUserId, MessageTaskStartedObjectiveId) &&
            !databaseManager.HasSeenObjective(currentUserId, MessageTaskStartedObjectiveId))
        {
            Debug.LogWarning("The completed Message task reminder could not be marked as seen.", this);
        }

        ClearDismissedScenarioReminder(databaseManager, currentUserId);
    }

    /// <summary>Presents the Phone Call completion objective after scenario 3 is committed.</summary>
    public void PresentPhoneCallCompletionNotification()
    {
        phoneCallCompletionRequested = false;
        if (!referencesValid || !isActiveAndEnabled || !isInitialized || objectivesCatalog == null ||
            !TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return;
        }

        int currentUserId = databaseManager.CurrentUserId;
        ClearDismissedScenarioReminder(databaseManager, currentUserId);
        if (currentUserId <= 0 ||
            !databaseManager.HasCompletedScenario(currentUserId, PhoneCallScenarioCompletionScenarioId) ||
            databaseManager.HasSeenObjective(currentUserId, PhoneCallTaskCompletedObjectiveId))
        {
            return;
        }

        if (!objectivesCatalog.TryGetObjective(PhoneCallTaskCompletedObjectiveId, out ObjectivesCatalog.ObjectiveEntry objective))
        {
            Debug.LogWarning(
                "The objectives catalog does not contain Phone Call completion ID '" +
                PhoneCallTaskCompletedObjectiveId + "'.",
                this);
            return;
        }

        if (pendingObjective != null)
        {
            phoneCallCompletionRequested = true;
            notificationScheduleRequested = true;
            return;
        }

        if (isNotificationPanelOpen)
        {
            phoneCallCompletionRequested = true;
            notificationScheduleRequested = true;
            return;
        }

        if (isBannerActive || notificationRoutine != null)
        {
            phoneCallCompletionRequested = true;
            notificationScheduleRequested = true;
            return;
        }

        if (notificationDelayRoutine != null)
        {
            StopCoroutine(notificationDelayRoutine);
            notificationDelayRoutine = null;
        }

        bool wasPreviouslyAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            currentUserId,
            objective.StableId);
        if (!wasPreviouslyAnnounced &&
            !databaseManager.MarkObjectiveNotificationAnnounced(currentUserId, objective.StableId))
        {
            Debug.LogWarning("The Phone Call completion notification announcement could not be persisted.", this);
            return;
        }

        pendingObjective = objective;
        SetNotificationSlideCopy(objective);
        SetRedBulletVisible(true);
        ObjectiveNotificationPresented?.Invoke();
        ObjectivePresentedWithId?.Invoke(objective.StableId);
        if (pendingObjective != null)
        {
            if (!wasPreviouslyAnnounced)
            {
                PlayNotificationSoundIfNeeded(databaseManager, currentUserId, objective);
            }

            notificationRoutine = StartCoroutine(ShowBannerRoutine(objective.StableId));
        }
    }

    /// <summary>Presents the final Checklist objective after the Phone Call completion notification.</summary>
    public void PresentChecklistFinalReviewNotification()
    {
        if (!referencesValid || !isActiveAndEnabled || !isInitialized || objectivesCatalog == null ||
            !TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return;
        }

        int currentUserId = databaseManager.CurrentUserId;
        if (currentUserId <= 0)
        {
            return;
        }

        if (databaseManager.HasCompletedPostTest(currentUserId))
        {
            ClearCompletedChecklistFinalReviewReminder(databaseManager, currentUserId);
            return;
        }

        if (!databaseManager.HasCompletedScenario(currentUserId, PhoneCallScenarioCompletionScenarioId) ||
            (!databaseManager.HasObjectiveNotificationBeenAnnounced(currentUserId, PhoneCallTaskCompletedObjectiveId) &&
             !databaseManager.HasSeenObjective(currentUserId, PhoneCallTaskCompletedObjectiveId)))
        {
            return;
        }

        if (!objectivesCatalog.TryGetObjective(ChecklistFinalReviewObjectiveId, out ObjectivesCatalog.ObjectiveEntry objective))
        {
            Debug.LogWarning("The objectives catalog does not contain final review ID '" + ChecklistFinalReviewObjectiveId + "'.", this);
            return;
        }

        if (pendingObjective != null &&
            AreObjectiveIdsEquivalent(pendingObjective.StableId, ChecklistFinalReviewObjectiveId))
        {
            checklistFinalReviewRequested = false;
            return;
        }

        if (pendingObjective != null &&
            AreObjectiveIdsEquivalent(pendingObjective.StableId, PhoneCallTaskCompletedObjectiveId))
        {
            if (!databaseManager.MarkObjectiveSeen(currentUserId, pendingObjective.StableId) &&
                !databaseManager.HasSeenObjective(currentUserId, pendingObjective.StableId))
            {
                checklistFinalReviewRequested = true;
                return;
            }

            pendingObjective = null;
            SetRedBulletVisible(false);
        }

        if (pendingObjective != null || isNotificationPanelOpen || isBannerActive || notificationRoutine != null)
        {
            checklistFinalReviewRequested = true;
            notificationScheduleRequested = true;
            return;
        }

        if (notificationDelayRoutine != null)
        {
            StopCoroutine(notificationDelayRoutine);
            notificationDelayRoutine = null;
        }

        bool wasPreviouslyAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            currentUserId,
            objective.StableId);
        bool wasPreviouslyRead = databaseManager.HasSeenObjective(currentUserId, objective.StableId);
        if (!wasPreviouslyAnnounced &&
            !databaseManager.MarkObjectiveNotificationAnnounced(currentUserId, objective.StableId))
        {
            Debug.LogWarning("The final review notification announcement could not be persisted.", this);
            return;
        }

        checklistFinalReviewRequested = false;
        notificationScheduleRequested = false;
        pendingObjective = objective;
        SetNotificationSlideCopy(objective);
        SetRedBulletVisible(!wasPreviouslyRead);
        ObjectiveNotificationPresented?.Invoke();
        if (!wasPreviouslyRead)
        {
            ObjectivePresentedWithId?.Invoke(objective.StableId);
        }

        if (pendingObjective != null)
        {
            PlayNotificationSoundIfNeeded(databaseManager, currentUserId, objective);
            notificationRoutine = StartCoroutine(ShowBannerRoutine(objective.StableId));
        }
    }


    /// <summary>
    /// Raised after a pending objective notification is successfully opened and marked seen.
    /// </summary>
    public event System.Action<string> ObjectiveOpened;

    /// <summary>
    /// Raised with the stable ID after an objective notification panel opened from the taskbar is closed.
    /// </summary>
    public event System.Action<string> ObjectiveNotificationPanelClosed;

    /// <summary>
    /// Indicates whether the player has opened the read notification panel.
    /// A temporary banner does not set this state.
    /// </summary>
    public bool IsNotificationPanelOpen => isNotificationPanelOpen;

    /// <summary>
    /// Gets the notification card's RectTransform for outside-click hit testing.
    /// </summary>
    public RectTransform NotificationPanelRectTransform => notificationPanelRectTransform;

    private void Awake()
    {
        referencesValid = InitializeReferences();
        if (notificationSlide != null)
        {
            notificationSlide.SetActive(false);
            if (notificationSlideRectTransform != null)
            {
                notificationSlideRectTransform.anchoredPosition = notificationSlideAnchoredPosition;
            }
        }

        if (!referencesValid)
        {
            return;
        }

        SetRedBulletVisible(false);
        SetNotificationPanelOpen(false);
        openedObjectiveNotificationPanelId = null;
        notificationSlideRectTransform.anchoredPosition = notificationSlideAnchoredPosition;
        notificationSlide.SetActive(false);
    }

    private void OnEnable()
    {
        if (!referencesValid)
        {
            return;
        }

        SubscribeToButton();
        SubscribeToTutorialCompletion();
        SubscribeToChecklistCompletion();
        SubscribeToHintIntroductionCompletion();

        if (isInitialized)
        {
            ScheduleIfTutorialCompleted();
        }
    }

    private void Start()
    {
        if (!referencesValid)
        {
            enabled = false;
            return;
        }

        if (objectivesCatalog == null)
        {
            Debug.LogError("Objectives notification controller requires an objectives catalog.", this);
        }

        isInitialized = true;
        SubscribeToTutorialCompletion();
        SubscribeToChecklistCompletion();
        SubscribeToHintIntroductionCompletion();
        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager) ||
            !databaseManager.ResetUnfinishedObjectiveNotificationsForNewDesktopSession(databaseManager.CurrentUserId))
        {
            Debug.LogWarning("Unfinished objective notifications could not be reset for this desktop session.", this);
        }

        if (TryGetCurrentDatabase(out DatabaseManager restorationDatabaseManager) &&
            restorationDatabaseManager.HasObjectiveNotificationBeenAnnounced(
                restorationDatabaseManager.CurrentUserId,
                ChecklistFinalReviewObjectiveId) &&
            !restorationDatabaseManager.HasCompletedPostTest(restorationDatabaseManager.CurrentUserId))
        {
            ScheduleChecklistFinalReviewRestoreAfterDesktopEntry(
                restorationDatabaseManager.CurrentUserId,
                restorationDatabaseManager.CurrentRunId);
        }

        ScheduleIfTutorialCompleted();
    }

    private void ScheduleChecklistFinalReviewRestoreAfterDesktopEntry(int userId, int runId)
    {
        if (userId <= 0 || runId <= 0)
        {
            return;
        }

        if (checklistFinalReviewRestoreRoutine != null)
        {
            StopCoroutine(checklistFinalReviewRestoreRoutine);
        }

        checklistFinalReviewRestoreRoutine = StartCoroutine(
            RestoreChecklistFinalReviewAfterDesktopEntryDelay(userId, runId));
    }

    private IEnumerator RestoreChecklistFinalReviewAfterDesktopEntryDelay(int userId, int runId)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, checklistFinalReviewEntryDelaySeconds));
        checklistFinalReviewRestoreRoutine = null;

        if (!isActiveAndEnabled ||
            !TryGetCurrentDatabase(out DatabaseManager databaseManager) ||
            databaseManager.CurrentUserId != userId ||
            databaseManager.CurrentRunId != runId ||
            !databaseManager.HasObjectiveNotificationBeenAnnounced(userId, ChecklistFinalReviewObjectiveId) ||
            databaseManager.HasCompletedPostTest(userId))
        {
            yield break;
        }

        PresentChecklistFinalReviewNotification();
    }

    private void OnDisable()
    {
        if (buttonListenerSubscribed && notificationButton != null)
        {
            notificationButton.onClick.RemoveListener(OnNotificationButtonClicked);
            buttonListenerSubscribed = false;
        }

        if (tutorialEventSubscribed && tutorialController != null)
        {
            tutorialController.TutorialCompleted -= OnTutorialCompleted;
            tutorialEventSubscribed = false;
        }

        if (checklistEventSubscribed && checklistController != null)
        {
            checklistController.PreTestCompleted -= OnPreTestCompleted;
            checklistController.PostTestCompletedAndSaved -= OnPostTestCompletedAndSaved;
            checklistEventSubscribed = false;
        }

        if (hintIntroductionEventSubscribed && hintIntroductionController != null)
        {
            hintIntroductionController.IntroductionCompleted -= OnHintIntroductionCompleted;
            hintIntroductionEventSubscribed = false;
        }

        StopNotificationRoutines();
        pendingObjective = null;
        openedObjectiveNotificationPanelId = null;
        notificationScheduleRequested = false;
        phoneCallCompletionRequested = false;
        checklistFinalReviewRequested = false;
        isNotificationPanelOpen = false;
        isBannerActive = false;
        isObjectiveRedBulletVisible = false;
        isTutorialNotificationCueVisible = false;

        if (redBullet != null)
        {
            redBullet.SetActive(false);
        }

        if (notificationPanel != null)
        {
            notificationPanel.SetActive(false);
        }

        if (notificationSlide != null)
        {
            notificationSlide.SetActive(false);
        }

        if (notificationDismissOverlay != null)
        {
            notificationDismissOverlay.SetActive(false);
        }

        if (notificationSlideRectTransform != null)
        {
            notificationSlideRectTransform.anchoredPosition = notificationSlideAnchoredPosition;
        }
    }

    private bool InitializeReferences()
    {
        notificationButton = GetComponent<Button>();
        notificationAudioSource = GetComponent<AudioSource>();

        Transform redBulletTransform = transform.Find("RedBullet");
        if (redBulletTransform != null)
        {
            redBullet = redBulletTransform.gameObject;
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = canvas == null ? null : canvas.rootCanvas;
        Transform rootCanvasTransform = rootCanvas == null ? null : rootCanvas.transform;
        Transform notificationTransform = rootCanvasTransform == null
            ? null
            : rootCanvasTransform.Find("Notification");
        Transform notificationSlideTransform = rootCanvasTransform == null
            ? null
            : rootCanvasTransform.Find("NotificationSlide");

        if (notificationTransform != null)
        {
            notificationPanel = notificationTransform.gameObject;
            notificationPanelRectTransform = notificationTransform.GetComponent<RectTransform>();

            Transform notificationTitleTransform = notificationTransform.Find("Title");
            Transform notificationMessageTransform = notificationTransform.Find("Message");
            Transform notificationMessageIconTransform = notificationTransform.Find("MessageIcon");
            notificationTitle = notificationTitleTransform == null
                ? null
                : notificationTitleTransform.GetComponent<TMP_Text>();
            notificationMessage = notificationMessageTransform == null
                ? null
                : notificationMessageTransform.GetComponent<TMP_Text>();
            notificationMessageIcon = notificationMessageIconTransform == null
                ? null
                : notificationMessageIconTransform.gameObject;
        }

        if (notificationSlideTransform != null)
        {
            notificationSlide = notificationSlideTransform.gameObject;
            notificationSlideRectTransform = notificationSlideTransform.GetComponent<RectTransform>();

            Transform slideTitleTransform = notificationSlideTransform.Find("Title");
            Transform slideMessageTransform = notificationSlideTransform.Find("Message");
            Transform slideMessageIconTransform = notificationSlideTransform.Find("MessageIcon");
            notificationSlideTitle = slideTitleTransform == null
                ? null
                : slideTitleTransform.GetComponent<TMP_Text>();
            notificationSlideMessage = slideMessageTransform == null
                ? null
                : slideMessageTransform.GetComponent<TMP_Text>();
            notificationSlideMessageIcon = slideMessageIconTransform == null
                ? null
                : slideMessageIconTransform.gameObject;
        }

        if (rootCanvasTransform != null)
        {
            notificationDismissOverlay = FindOrCreateNotificationDismissOverlay(rootCanvasTransform);
            Transform hintIntroductionTransform = rootCanvasTransform.Find("HintIntroduction");
            hintIntroductionController = hintIntroductionTransform == null
                ? null
                : hintIntroductionTransform.GetComponent<HintIntroductionController>();
        }

        bool isValid = true;
        if (notificationButton == null)
        {
            Debug.LogError("NotificationButton requires a Button component on the same GameObject.", this);
            isValid = false;
        }

        if (redBullet == null)
        {
            Debug.LogError("NotificationButton requires a RedBullet child GameObject.", this);
            isValid = false;
        }

        if (rootCanvasTransform == null)
        {
            Debug.LogError("Cannot resolve /Canvas notification objects because the root Canvas is missing.", this);
            isValid = false;
        }

        if (notificationPanel == null)
        {
            Debug.LogError("Missing required notification panel at /Canvas/Notification.", this);
            isValid = false;
        }

        if (notificationPanelRectTransform == null)
        {
            Debug.LogError("Missing RectTransform on /Canvas/Notification.", this);
            isValid = false;
        }

        if (notificationTitle == null)
        {
            Debug.LogError("Missing TMP_Text at /Canvas/Notification/Title.", this);
            isValid = false;
        }

        if (notificationMessage == null)
        {
            Debug.LogError("Missing TMP_Text at /Canvas/Notification/Message.", this);
            isValid = false;
        }

        if (notificationMessageIcon == null)
        {
            Debug.LogError("Missing required icon object at /Canvas/Notification/MessageIcon.", this);
            isValid = false;
        }

        if (notificationSlide == null)
        {
            Debug.LogError("Missing required banner root at /Canvas/NotificationSlide.", this);
            isValid = false;
        }

        if (notificationSlideRectTransform == null)
        {
            Debug.LogError("Missing RectTransform on /Canvas/NotificationSlide.", this);
            isValid = false;
        }

        if (notificationSlideTitle == null)
        {
            Debug.LogError("Missing TMP_Text at /Canvas/NotificationSlide/Title.", this);
            isValid = false;
        }

        if (notificationSlideMessage == null)
        {
            Debug.LogError("Missing TMP_Text at /Canvas/NotificationSlide/Message.", this);
            isValid = false;
        }

        if (notificationSlideMessageIcon == null)
        {
            Debug.LogError("Missing required icon object at /Canvas/NotificationSlide/MessageIcon.", this);
            isValid = false;
        }

        if (notificationAudioSource == null)
        {
            Debug.LogError("NotificationButton requires an AudioSource component on the same GameObject.", this);
            isValid = false;
        }

        if (notificationDismissOverlay == null)
        {
            Debug.LogError("The root Canvas requires a NotificationDismissOverlay object.", this);
            isValid = false;
        }

        if (notificationSlideRectTransform != null)
        {
            Canvas.ForceUpdateCanvases();
            notificationSlideAnchoredPosition = notificationSlideRectTransform.anchoredPosition;
            notificationSlideOffscreenPosition = CalculateSlideOffscreenPosition(notificationSlideRectTransform);
        }

        if (notificationDismissOverlay != null)
        {
            notificationDismissOverlay.SetActive(false);
        }

        return isValid;
    }

    private GameObject FindOrCreateNotificationDismissOverlay(Transform rootCanvasTransform)
    {
        Transform overlayTransform = rootCanvasTransform.Find("NotificationDismissOverlay");
        GameObject overlayObject;
        if (overlayTransform == null)
        {
            overlayObject = new GameObject(
                "NotificationDismissOverlay",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image)
            );
            overlayTransform = overlayObject.transform;
            overlayTransform.SetParent(rootCanvasTransform, false);
        }
        else
        {
            overlayObject = overlayTransform.gameObject;
        }

        RectTransform overlayRectTransform = overlayObject.GetComponent<RectTransform>();
        if (overlayRectTransform == null)
        {
            Debug.LogError("NotificationDismissOverlay requires a RectTransform.", this);
            return null;
        }

        overlayRectTransform.anchorMin = Vector2.zero;
        overlayRectTransform.anchorMax = Vector2.one;
        overlayRectTransform.offsetMin = Vector2.zero;
        overlayRectTransform.offsetMax = Vector2.zero;

        Image overlayImage = overlayObject.GetComponent<Image>();
        if (overlayImage == null)
        {
            overlayImage = overlayObject.AddComponent<Image>();
        }

        overlayImage.color = new Color(1f, 1f, 1f, 0f);
        overlayImage.raycastTarget = true;

        if (notificationPanel != null && notificationPanel.transform.parent == rootCanvasTransform)
        {
            overlayTransform.SetSiblingIndex(notificationPanel.transform.GetSiblingIndex());
        }

        return overlayObject;
    }

    private Vector2 CalculateSlideOffscreenPosition(RectTransform slideRectTransform)
    {
        RectTransform parentRectTransform = slideRectTransform.parent as RectTransform;
        float margin = 24f;
        float minimumChildX = float.PositiveInfinity;
        RectTransform[] childRectTransforms = slideRectTransform.GetComponentsInChildren<RectTransform>(true);
        Vector3[] worldCorners = new Vector3[4];

        for (int rectIndex = 0; rectIndex < childRectTransforms.Length; rectIndex++)
        {
            RectTransform childRectTransform = childRectTransforms[rectIndex];
            if (childRectTransform == slideRectTransform)
            {
                continue;
            }

            childRectTransform.GetWorldCorners(worldCorners);
            for (int cornerIndex = 0; cornerIndex < worldCorners.Length; cornerIndex++)
            {
                float parentLocalX = parentRectTransform == null
                    ? worldCorners[cornerIndex].x
                    : parentRectTransform.InverseTransformPoint(worldCorners[cornerIndex]).x;
                minimumChildX = Mathf.Min(minimumChildX, parentLocalX);
            }
        }

        float rightEdge = parentRectTransform == null
            ? Screen.width * 0.5f
            : parentRectTransform.rect.xMax;
        if (float.IsPositiveInfinity(minimumChildX))
        {
            Debug.LogWarning(
                "Could not measure child bounds for /Canvas/NotificationSlide; the banner will use the Canvas edge as its offscreen reference.",
                this
            );
            minimumChildX = slideRectTransform.anchoredPosition.x;
        }

        float horizontalOffset = Mathf.Max(0f, rightEdge + margin - minimumChildX);
        return notificationSlideAnchoredPosition + Vector2.right * horizontalOffset;
    }

    private void SubscribeToButton()
    {
        if (notificationButton == null || buttonListenerSubscribed)
        {
            return;
        }

        notificationButton.onClick.AddListener(OnNotificationButtonClicked);
        buttonListenerSubscribed = true;
    }

    private void SubscribeToTutorialCompletion()
    {
        if (tutorialController == null)
        {
            tutorialController = FindAnyObjectByType<DesktopTutorialController>();
        }

        if (tutorialController == null || tutorialEventSubscribed)
        {
            return;
        }

        tutorialController.TutorialCompleted -= OnTutorialCompleted;
        tutorialController.TutorialCompleted += OnTutorialCompleted;
        tutorialEventSubscribed = true;
    }

    private void SubscribeToChecklistCompletion()
    {
        if (checklistController == null)
        {
            checklistEventSubscribed = false;
            checklistController = FindAnyObjectByType<ChecklistController>(FindObjectsInactive.Include);
        }

        if (checklistController == null || checklistEventSubscribed)
        {
            return;
        }

        checklistController.PreTestCompleted -= OnPreTestCompleted;
        checklistController.PreTestCompleted += OnPreTestCompleted;
        checklistController.PostTestCompletedAndSaved -= OnPostTestCompletedAndSaved;
        checklistController.PostTestCompletedAndSaved += OnPostTestCompletedAndSaved;
        checklistEventSubscribed = true;
    }

    private void SubscribeToHintIntroductionCompletion()
    {
        if (hintIntroductionController == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            Transform rootCanvasTransform = canvas == null ? null : canvas.rootCanvas.transform;
            Transform introductionTransform = rootCanvasTransform == null
                ? null
                : rootCanvasTransform.Find("HintIntroduction");
            hintIntroductionController = introductionTransform == null
                ? null
                : introductionTransform.GetComponent<HintIntroductionController>();
        }

        if (hintIntroductionController == null || hintIntroductionEventSubscribed)
        {
            return;
        }

        hintIntroductionController.IntroductionCompleted -= OnHintIntroductionCompleted;
        hintIntroductionController.IntroductionCompleted += OnHintIntroductionCompleted;
        hintIntroductionEventSubscribed = true;
    }

    private void OnPreTestCompleted()
    {
        if (TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            ClearCompletedChecklistTaskReminder(databaseManager, databaseManager.CurrentUserId);
        }

        ScheduleIfTutorialCompleted();
    }

    // Opening the Checklist app must not mark its taskbar objective notification as seen.

    private void OnPostTestCompletedAndSaved(int userId)
    {
        if (userId <= 0 || !TryGetCurrentDatabase(out DatabaseManager databaseManager) ||
            databaseManager.CurrentUserId != userId || !databaseManager.HasCompletedPostTest(userId))
        {
            return;
        }

        ClearCompletedChecklistFinalReviewReminder(databaseManager, userId);
    }

    private void ClearCompletedChecklistFinalReviewReminder(DatabaseManager databaseManager, int userId)
    {
        if (databaseManager == null || userId <= 0 || !databaseManager.HasCompletedPostTest(userId))
        {
            return;
        }

        bool isPendingFinalReview = pendingObjective != null &&
            AreObjectiveIdsEquivalent(pendingObjective.StableId, ChecklistFinalReviewObjectiveId);
        bool isDisplayedFinalReview = AreObjectiveIdsEquivalent(
            displayedScenarioReminderId,
            ChecklistFinalReviewObjectiveId);
        bool isOpenedFinalReview = AreObjectiveIdsEquivalent(
            openedObjectiveNotificationPanelId,
            ChecklistFinalReviewObjectiveId);
        if (!databaseManager.MarkObjectiveSeen(userId, ChecklistFinalReviewObjectiveId) &&
            !databaseManager.HasSeenObjective(userId, ChecklistFinalReviewObjectiveId))
        {
            Debug.LogWarning("The completed final Checklist objective could not be marked as seen.", this);
        }

        checklistFinalReviewRequested = false;
        if (isPendingFinalReview)
        {
            pendingObjective = null;
            notificationScheduleRequested = false;
            CancelNotificationRoutine();
        }

        if (isPendingFinalReview || isDisplayedFinalReview || isOpenedFinalReview)
        {
            displayedScenarioReminderId = null;
            if (isOpenedFinalReview)
            {
                openedObjectiveNotificationPanelId = null;
            }

            SetNotificationPanelEmptyState();
            ClearNotificationSlideCopy();
            SetRedBulletVisible(false);
        }
    }

    /// <summary>Marks a completed Checklist task seen and removes its reminder from the active notification state.</summary>
    private void ClearCompletedChecklistTaskReminder(DatabaseManager databaseManager, int userId)
    {
        if (databaseManager == null || userId <= 0 || !databaseManager.HasCompletedPreTest(userId))
        {
            return;
        }

        bool isPendingChecklistTask = pendingObjective != null && IsChecklistTask(pendingObjective);
        bool isDisplayedChecklistReminder = AreObjectiveIdsEquivalent(
            displayedScenarioReminderId,
            ChecklistTaskObjectiveId);
        bool checklistTaskWasAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            userId,
            ChecklistTaskObjectiveId);
        if (checklistTaskWasAnnounced || isPendingChecklistTask || isDisplayedChecklistReminder)
        {
            string checklistObjectiveId = isPendingChecklistTask
                ? pendingObjective.StableId
                : isDisplayedChecklistReminder ? displayedScenarioReminderId : ChecklistTaskObjectiveId;
            if (!databaseManager.MarkObjectiveSeen(userId, checklistObjectiveId) &&
                !databaseManager.HasSeenObjective(userId, checklistObjectiveId))
            {
                Debug.LogWarning("The completed Checklist objective could not be marked as seen.", this);
            }
        }

        if (isPendingChecklistTask)
        {
            pendingObjective = null;
            notificationScheduleRequested = false;
            CancelNotificationRoutine();
            SetRedBulletVisible(false);
        }

        if (isDisplayedChecklistReminder)
        {
            displayedScenarioReminderId = null;
            if (isNotificationPanelOpen)
            {
                SetNotificationPanelEmptyState();
            }
        }
    }

    private void OnTutorialCompleted()
    {
        ScheduleIfTutorialCompleted();
    }

    private void OnHintIntroductionCompleted()
    {
        ScheduleIfTutorialCompleted();
    }

    private void ScheduleIfTutorialCompleted()
    {
        if (!isInitialized || !TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return;
        }

        if (!databaseManager.HasCompletedDesktopTutorial(databaseManager.CurrentUserId))
        {
            return;
        }

        if (databaseManager.HasCompletedPreTest(databaseManager.CurrentUserId) &&
            hintIntroductionController != null &&
            !hintIntroductionController.IsCompletedForCurrentProfile)
        {
            hintIntroductionController.BeginIntroduction();
            return;
        }

        ScheduleDelayedNotification();
    }

    private void ScheduleDelayedNotification()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        if (isNotificationPanelOpen)
        {
            notificationScheduleRequested = true;
            return;
        }

        if (pendingObjective != null || isBannerActive || notificationDelayRoutine != null || notificationRoutine != null)
        {
            return;
        }

        notificationDelayRoutine = StartCoroutine(ShowNotificationAfterDelay());
    }

    private IEnumerator ShowNotificationAfterDelay()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, notificationDelaySeconds));
        notificationDelayRoutine = null;
        ShowNextUnseenObjective();
    }

    private void ShowNextUnseenObjective()
    {
        if (pendingObjective != null || isBannerActive || notificationRoutine != null)
        {
            return;
        }

        if (isNotificationPanelOpen)
        {
            notificationScheduleRequested = true;
            return;
        }

        if (!isInitialized || objectivesCatalog == null ||
            !TryGetCurrentDatabase(out DatabaseManager databaseManager) ||
            !databaseManager.HasCompletedDesktopTutorial(databaseManager.CurrentUserId))
        {
            return;
        }

        if (databaseManager.HasCompletedPreTest(databaseManager.CurrentUserId) &&
            hintIntroductionController != null &&
            !hintIntroductionController.IsCompletedForCurrentProfile)
        {
            hintIntroductionController.BeginIntroduction();
            return;
        }

        int currentUserId = databaseManager.CurrentUserId;
        bool emailScenarioCompleted = HasCompletedCurrentOrLegacyScenario(databaseManager, currentUserId);
        if (emailScenarioCompleted)
        {
            bool emailCompletionObjectiveSeen =
                databaseManager.HasSeenObjective(currentUserId, ScenarioCompletionObjectiveId) ||
                databaseManager.HasSeenObjective(currentUserId, LegacyScenarioCompletionObjectiveId);
            if (!emailCompletionObjectiveSeen)
            {
                PresentScenarioCompletionNotification();
                return;
            }

            bool messageScenarioCompleted = databaseManager.HasCompletedScenario(
                currentUserId,
                MessageScenarioCompletionScenarioId);
            if (!messageScenarioCompleted)
            {
                if (!databaseManager.HasSeenObjective(currentUserId, MessageTaskStartedObjectiveId))
                {
                    if (objectivesCatalog.TryGetObjective(
                            MessageTaskStartedObjectiveId,
                            out ObjectivesCatalog.ObjectiveEntry messageObjective))
                    {
                        PresentObjectiveNotification(
                            databaseManager,
                            currentUserId,
                            messageObjective,
                            true);
                    }
                    else
                    {
                        Debug.LogWarning(
                            "The objectives catalog does not contain Message task ID '" +
                            MessageTaskStartedObjectiveId + "'.",
                            this);
                    }
                }

                return;
            }

            if (!databaseManager.HasDismissedMessageScenarioFeedback(currentUserId))
            {
                return;
            }

            if (!databaseManager.HasSeenObjective(currentUserId, MessageTaskCompletedObjectiveId))
            {
                PresentMessageTaskCompletionNotification();
                return;
            }
        }
        else if (databaseManager.HasSeenObjective(currentUserId, ScenarioObjectiveId))
        {
            return;
        }

        bool messageTaskAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            currentUserId, MessageTaskStartedObjectiveId);
        bool messageScenarioIsComplete = databaseManager.HasCompletedScenario(
            currentUserId,
            MessageScenarioCompletionScenarioId);
        bool hasCompletedPreTest = databaseManager.HasCompletedPreTest(currentUserId);
        HashSet<string> catalogObjectiveIds = new HashSet<string>();
        for (int index = 0; index < objectivesCatalog.Count; index++)
        {
            if (!objectivesCatalog.TryGetObjectiveAt(index, out ObjectivesCatalog.ObjectiveEntry objective))
            {
                Debug.LogWarning("Skipping invalid objectives catalog entry at index " + index + ".", this);
                continue;
            }

            string normalizedObjectiveId = NormalizeObjectiveId(objective.StableId);
            if (!catalogObjectiveIds.Add(normalizedObjectiveId))
            {
                Debug.LogWarning(
                    "Skipping duplicate objective ID '" + objective.StableId + "' at catalog index " + index + ".",
                    this);
                continue;
            }

            if (string.Equals(objective.StableId, MessageTaskCompletedObjectiveId, System.StringComparison.Ordinal) ||
                string.Equals(objective.StableId, PhoneCallTaskCompletedObjectiveId, System.StringComparison.Ordinal) ||
                string.Equals(objective.StableId, ChecklistFinalReviewObjectiveId, System.StringComparison.Ordinal))
            {
                continue;
            }

            if (IsMessageTaskStartedObjective(objective) && !emailScenarioCompleted)
            {
                continue;
            }

            if (messageTaskAnnounced && !messageScenarioIsComplete &&
                !IsMessageTaskStartedObjective(objective))
            {
                continue;
            }

            if (IsScenarioCompletionObjectiveId(objective.StableId) &&
                !HasCompletedCurrentOrLegacyScenario(databaseManager, currentUserId))
            {
                continue;
            }

            if (index > 0 && !hasCompletedPreTest)
            {
                continue;
            }

            if (hasCompletedPreTest && IsChecklistTask(objective))
            {
                continue;
            }

            if (databaseManager.HasSeenObjective(currentUserId, objective.StableId))
            {
                continue;
            }

            bool wasPreviouslyAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
                currentUserId,
                objective.StableId
            );
            if (wasPreviouslyAnnounced)
            {
                pendingObjective = objective;
                SetNotificationSlideCopy(objective);
                SetRedBulletVisible(true);
                ObjectiveNotificationPresented?.Invoke();
                ObjectivePresentedWithId?.Invoke(objective.StableId);
                if (pendingObjective != null)
                {
                    PlayNotificationSoundIfNeeded(databaseManager, currentUserId, objective);
                    notificationRoutine = StartCoroutine(ShowBannerRoutine(objective.StableId));
                }

                return;
            }

            if (!databaseManager.MarkObjectiveNotificationAnnounced(currentUserId, objective.StableId))
            {
                Debug.LogWarning("The objective notification announcement could not be persisted.", this);
                return;
            }

            pendingObjective = objective;
            SetNotificationSlideCopy(objective);
            SetRedBulletVisible(true);
            ObjectiveNotificationPresented?.Invoke();
            ObjectivePresentedWithId?.Invoke(objective.StableId);
            if (pendingObjective != null)
            {
                PlayNotificationSoundIfNeeded(databaseManager, currentUserId, objective);
                notificationRoutine = StartCoroutine(ShowBannerRoutine(objective.StableId));
            }

            return;
        }
    }

    private IEnumerator ShowBannerRoutine(string objectiveStableId)
    {
        isBannerActive = true;
        notificationSlideRectTransform.anchoredPosition = notificationSlideOffscreenPosition;
        notificationSlide.SetActive(true);

        yield return AnimateSlidePosition(
            notificationSlideOffscreenPosition,
            notificationSlideAnchoredPosition,
            bannerTransitionDurationSeconds
        );

        yield return new WaitForSecondsRealtime(Mathf.Max(0f, bannerVisibleDurationSeconds));

        yield return AnimateSlidePosition(
            notificationSlideAnchoredPosition,
            notificationSlideOffscreenPosition,
            bannerTransitionDurationSeconds
        );

        notificationSlide.SetActive(false);
        notificationSlideRectTransform.anchoredPosition = notificationSlideAnchoredPosition;
        isBannerActive = false;
        notificationRoutine = null;
        ObjectiveBannerFinished?.Invoke(objectiveStableId);
        if (phoneCallCompletionRequested)
        {
            PresentPhoneCallCompletionNotification();
        }

        if (checklistFinalReviewRequested)
        {
            PresentChecklistFinalReviewNotification();
        }
    }

    private IEnumerator ShowQueuedBannerReminders()
    {
        while (bannerReminderQueue.Count > 0)
        {
            while (notificationRoutine != null || isBannerActive)
            {
                yield return null;
            }

            BannerReminder reminder = bannerReminderQueue.Dequeue();
            reminderPreviousTitle = notificationSlideTitle.text;
            reminderPreviousMessage = notificationSlideMessage.text;
            reminderPreviousMessageIconVisible = notificationSlideMessageIcon.activeSelf;
            notificationSlideTitle.text = reminder.Title;
            notificationSlideMessage.text = reminder.Message;
            notificationSlideMessageIcon.SetActive(true);
            isReminderBannerActive = true;
            isBannerActive = true;
            notificationSlideRectTransform.anchoredPosition = notificationSlideOffscreenPosition;
            notificationSlide.SetActive(true);

            yield return AnimateSlidePosition(
                notificationSlideOffscreenPosition,
                notificationSlideAnchoredPosition,
                bannerTransitionDurationSeconds
            );
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, bannerVisibleDurationSeconds));
            yield return AnimateSlidePosition(
                notificationSlideAnchoredPosition,
                notificationSlideOffscreenPosition,
                bannerTransitionDurationSeconds
            );

            notificationSlide.SetActive(false);
            notificationSlideRectTransform.anchoredPosition = notificationSlideAnchoredPosition;
            RestoreReminderSlideCopy();
            isBannerActive = false;
        }

        bannerReminderRoutine = null;
        if (pendingObjective == null && notificationDelayRoutine == null)
        {
            ScheduleDelayedNotification();
        }
    }

    private void RestoreReminderSlideCopy()
    {
        if (!isReminderBannerActive)
        {
            return;
        }

        notificationSlideTitle.text = reminderPreviousTitle;
        notificationSlideMessage.text = reminderPreviousMessage;
        notificationSlideMessageIcon.SetActive(reminderPreviousMessageIconVisible);
        isReminderBannerActive = false;
    }

    private IEnumerator AnimateSlidePosition(Vector2 from, Vector2 to, float durationSeconds)
    {
        if (durationSeconds <= 0f)
        {
            notificationSlideRectTransform.anchoredPosition = to;
            yield break;
        }

        float elapsedSeconds = 0f;
        while (elapsedSeconds < durationSeconds)
        {
            elapsedSeconds += Time.unscaledDeltaTime;
            float normalizedTime = Mathf.Clamp01(elapsedSeconds / durationSeconds);
            notificationSlideRectTransform.anchoredPosition = Vector2.Lerp(from, to, normalizedTime);
            yield return null;
        }

        notificationSlideRectTransform.anchoredPosition = to;
    }

    private void PlayNotificationSoundIfNeeded(
        DatabaseManager databaseManager,
        int userId,
        ObjectivesCatalog.ObjectiveEntry objective)
    {
        if (notificationAudioSource == null || notificationAudioSource.clip == null ||
            databaseManager.HasPlayedObjectiveNotificationSound(userId, objective.StableId))
        {
            return;
        }

        if (databaseManager.MarkObjectiveNotificationSoundPlayed(userId, objective.StableId))
        {
            notificationAudioSource.Play();
        }
    }

    private void OnNotificationButtonClicked()
    {
        if (notificationPanel == null)
        {
            return;
        }

        if (isNotificationPanelOpen)
        {
            CloseNotificationPanel(true);
            return;
        }

        openedObjectiveNotificationPanelId = null;
        if (TryGetCurrentDatabase(out DatabaseManager currentDatabaseManager))
        {
            ClearDismissedScenarioReminder(currentDatabaseManager, currentDatabaseManager.CurrentUserId);
        }

        if (pendingObjective != null)
        {
            ObjectivesCatalog.ObjectiveEntry objective = pendingObjective;
            if (IsChecklistObjective(objective))
            {
                if (!TryGetCurrentDatabase(out DatabaseManager checklistDatabaseManager) ||
                    !checklistDatabaseManager.MarkObjectiveSeen(
                        checklistDatabaseManager.CurrentUserId,
                        objective.StableId))
                {
                    SetRedBulletVisible(true);
                    Debug.LogWarning(
                        "The Checklist notification could not be marked as seen from the taskbar.",
                        this);
                    return;
                }

                displayedScenarioReminderId = objective.StableId;
                SetNotificationPanelCopy(objective);
                CancelNotificationRoutine();
                notificationScheduleRequested = false;
                SetRedBulletVisible(false);
                SetNotificationPanelOpen(true);
                openedObjectiveNotificationPanelId = objective.StableId;
                notificationDismissOverlay.transform.SetAsLastSibling();
                notificationPanel.transform.SetAsLastSibling();
                return;
            }

            if (!TryGetCurrentDatabase(out DatabaseManager databaseManager))
            {
                return;
            }

            int currentUserId = databaseManager.CurrentUserId;
            if (!databaseManager.MarkObjectiveSeen(currentUserId, objective.StableId))
            {
                SetRedBulletVisible(true);
                Debug.LogWarning("The opened objective notification could not be marked as seen.", this);
                return;
            }

            SetNotificationPanelCopy(objective);
            CancelNotificationRoutine();
            pendingObjective = null;
            SetRedBulletVisible(false);
            notificationScheduleRequested = false;
            if (IsScenarioTaskStartedObjective(objective))
            {
                displayedScenarioReminderId = objective.StableId;
                List<ObjectivesCatalog.ObjectiveEntry> eligibleReminders =
                    GetEligibleScenarioReminders(databaseManager, currentUserId);
                AdvanceScenarioReminderRotation(currentUserId, eligibleReminders, objective.StableId);
            }
            else
            {
                displayedScenarioReminderId = null;
            }

            SetNotificationPanelOpen(true);
            openedObjectiveNotificationPanelId = objective.StableId;
            notificationDismissOverlay.transform.SetAsLastSibling();
            notificationPanel.transform.SetAsLastSibling();

            ObjectiveOpened?.Invoke(objective.StableId);
            ScheduleIfTutorialCompleted();
            return;
        }

        if (TryGetCurrentDatabase(out DatabaseManager reminderDatabaseManager))
        {
            int currentUserId = reminderDatabaseManager.CurrentUserId;
            List<ObjectivesCatalog.ObjectiveEntry> eligibleReminders =
                GetEligibleScenarioReminders(reminderDatabaseManager, currentUserId);
            SynchronizeScenarioReminderRotation(currentUserId, eligibleReminders);
            if (eligibleReminders.Count > 0)
            {
                int reminderIndex = nextScenarioReminderIndex % eligibleReminders.Count;
                ObjectivesCatalog.ObjectiveEntry reminder = eligibleReminders[reminderIndex];
                if (!reminderDatabaseManager.MarkObjectiveSeen(currentUserId, reminder.StableId))
                {
                    SetRedBulletVisible(true);
                    Debug.LogWarning("The scenario task reminder could not be marked as seen from the taskbar.", this);
                    return;
                }

                SetNotificationPanelCopy(reminder);
                CancelNotificationRoutine();
                SetRedBulletVisible(false);
                notificationScheduleRequested = false;
                displayedScenarioReminderId = reminder.StableId;
                AdvanceScenarioReminderRotation(
                    currentUserId,
                    eligibleReminders,
                    reminder.StableId);
                SetNotificationPanelOpen(true);
                notificationDismissOverlay.transform.SetAsLastSibling();
                notificationPanel.transform.SetAsLastSibling();
                ScheduleIfTutorialCompleted();
                return;
            }
        }

        displayedScenarioReminderId = null;
        SetNotificationPanelEmptyState();
        SetNotificationPanelOpen(true);
        notificationDismissOverlay.transform.SetAsLastSibling();
        notificationPanel.transform.SetAsLastSibling();
    }

    /// <summary>
    /// Consumes the matching pending objective for the current desktop session.
    /// </summary>
    /// <param name="stableObjectiveId">The exact stable ID of the pending objective to consume.</param>
    public void ConsumePendingObjectiveForCurrentDesktopSession(string stableObjectiveId)
    {
        if (string.IsNullOrWhiteSpace(stableObjectiveId) || pendingObjective == null ||
            !AreObjectiveIdsEquivalent(pendingObjective.StableId, stableObjectiveId))
        {
            return;
        }

        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return;
        }

        int currentUserId = databaseManager.CurrentUserId;
        string pendingStableObjectiveId = pendingObjective.StableId;
        if (!databaseManager.MarkObjectiveSeen(currentUserId, pendingStableObjectiveId) &&
            !databaseManager.HasSeenObjective(currentUserId, pendingStableObjectiveId))
        {
            Debug.LogWarning("The pending objective could not be marked as seen.", this);
            return;
        }

        pendingObjective = null;
        notificationScheduleRequested = false;
        SetRedBulletVisible(false);
        CancelNotificationRoutine();
        if (isNotificationPanelOpen)
        {
            CloseNotificationPanel(false);
        }
        ScheduleIfTutorialCompleted();
    }

    // Checklist task reminders remain active until a successful pre-test completion.

    /// <summary>
    /// Closes the opened notification panel without changing unread state or queueing another objective.
    /// </summary>
    public void CloseNotificationPanelFromOutsideClick()
    {
        CloseNotificationPanel(true);
    }

    private void CloseNotificationPanel(bool scheduleNextObjective)
    {
        if (!isNotificationPanelOpen)
        {
            return;
        }

        CancelNotificationRoutine();
        isNotificationPanelOpen = false;
        notificationPanel.SetActive(false);
        SetNotificationDismissOverlayVisible(false);

        string closedObjectiveId = openedObjectiveNotificationPanelId;
        openedObjectiveNotificationPanelId = null;
        if (!string.IsNullOrWhiteSpace(closedObjectiveId))
        {
            ObjectiveNotificationPanelClosed?.Invoke(closedObjectiveId);
        }

        if (phoneCallCompletionRequested)
        {
            PresentPhoneCallCompletionNotification();
            if (phoneCallCompletionRequested)
            {
                return;
            }
        }

        if (checklistFinalReviewRequested)
        {
            PresentChecklistFinalReviewNotification();
            if (checklistFinalReviewRequested)
            {
                return;
            }
        }

        bool shouldScheduleNextObjective = scheduleNextObjective && notificationScheduleRequested;
        notificationScheduleRequested = false;
        if (shouldScheduleNextObjective)
        {
            ScheduleIfTutorialCompleted();
        }
    }

    private void CancelNotificationRoutine()
    {
        if (notificationRoutine != null)
        {
            StopCoroutine(notificationRoutine);
            notificationRoutine = null;
        }

        if (!isReminderBannerActive)
        {
            if (notificationSlide != null)
            {
                notificationSlide.SetActive(false);
            }

            if (notificationSlideRectTransform != null)
            {
                notificationSlideRectTransform.anchoredPosition = notificationSlideAnchoredPosition;
            }
        }

        isBannerActive = isReminderBannerActive;
    }

    private void StopNotificationRoutines()
    {
        if (checklistFinalReviewRestoreRoutine != null)
        {
            StopCoroutine(checklistFinalReviewRestoreRoutine);
            checklistFinalReviewRestoreRoutine = null;
        }

        if (notificationDelayRoutine != null)
        {
            StopCoroutine(notificationDelayRoutine);
            notificationDelayRoutine = null;
        }

        CancelNotificationRoutine();
        if (bannerReminderRoutine != null)
        {
            StopCoroutine(bannerReminderRoutine);
            bannerReminderRoutine = null;
        }

        bannerReminderQueue.Clear();
        RestoreReminderSlideCopy();
        isBannerActive = false;
    }

    private List<ObjectivesCatalog.ObjectiveEntry> GetEligibleScenarioReminders(
        DatabaseManager databaseManager,
        int userId)
    {
        List<ObjectivesCatalog.ObjectiveEntry> eligibleReminders =
            new List<ObjectivesCatalog.ObjectiveEntry>(3);
        if (databaseManager == null || objectivesCatalog == null || userId <= 0)
        {
            return eligibleReminders;
        }

        bool checklistReminderAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            userId,
            ChecklistTaskObjectiveId);
        if (checklistReminderAnnounced && !databaseManager.HasCompletedPreTest(userId) &&
            objectivesCatalog.TryGetObjective(
                ChecklistTaskObjectiveId,
                out ObjectivesCatalog.ObjectiveEntry checklistObjective))
        {
            eligibleReminders.Add(checklistObjective);
        }

        bool emailReminderAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            userId,
            ScenarioObjectiveId);
        bool emailScenarioCompletedAndDismissed =
            HasCompletedCurrentOrLegacyScenario(databaseManager, userId) &&
            databaseManager.HasDismissedEmailScenarioFeedback(userId);
        if (emailReminderAnnounced && !emailScenarioCompletedAndDismissed &&
            objectivesCatalog.TryGetObjective(ScenarioObjectiveId, out ObjectivesCatalog.ObjectiveEntry emailObjective))
        {
            eligibleReminders.Add(emailObjective);
        }

        bool messageReminderAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            userId,
            MessageTaskStartedObjectiveId);
        bool messageScenarioCompletedAndDismissed =
            databaseManager.HasCompletedScenario(userId, MessageScenarioCompletionScenarioId) &&
            databaseManager.HasDismissedMessageScenarioFeedback(userId);
        if (messageReminderAnnounced && !messageScenarioCompletedAndDismissed &&
            objectivesCatalog.TryGetObjective(
                MessageTaskStartedObjectiveId,
                out ObjectivesCatalog.ObjectiveEntry messageObjective))
        {
            eligibleReminders.Add(messageObjective);
        }

        return eligibleReminders;
    }

    private bool ClearDismissedScenarioReminder(DatabaseManager databaseManager, int userId)
    {
        if (databaseManager == null || userId <= 0)
        {
            return false;
        }

        bool checklistReminderCompleted =
            databaseManager.HasObjectiveNotificationBeenAnnounced(userId, ChecklistTaskObjectiveId) &&
            databaseManager.HasCompletedPreTest(userId);
        bool emailReminderDismissed =
            databaseManager.HasObjectiveNotificationBeenAnnounced(userId, ScenarioObjectiveId) &&
            HasCompletedCurrentOrLegacyScenario(databaseManager, userId) &&
            databaseManager.HasDismissedEmailScenarioFeedback(userId);
        bool messageReminderDismissed =
            databaseManager.HasObjectiveNotificationBeenAnnounced(userId, MessageTaskStartedObjectiveId) &&
            databaseManager.HasCompletedScenario(userId, MessageScenarioCompletionScenarioId) &&
            databaseManager.HasDismissedMessageScenarioFeedback(userId);
        if (messageReminderDismissed &&
            !databaseManager.HasSeenObjective(userId, MessageTaskStartedObjectiveId) &&
            !databaseManager.MarkObjectiveSeen(userId, MessageTaskStartedObjectiveId) &&
            !databaseManager.HasSeenObjective(userId, MessageTaskStartedObjectiveId))
        {
            Debug.LogWarning("The completed Message task reminder could not be marked as seen.", this);
        }

        bool clearedPendingMessageReminder = messageReminderDismissed && pendingObjective != null &&
            IsMessageTaskStartedObjective(pendingObjective);
        bool clearedPendingReminder = pendingObjective != null &&
            ((checklistReminderCompleted && IsChecklistTask(pendingObjective)) ||
             (emailReminderDismissed && IsEmailTaskStartedObjective(pendingObjective)) ||
             clearedPendingMessageReminder);
        if (clearedPendingReminder)
        {
            string dismissedObjectiveId = pendingObjective.StableId;
            if (!databaseManager.MarkObjectiveSeen(userId, dismissedObjectiveId) &&
                !databaseManager.HasSeenObjective(userId, dismissedObjectiveId))
            {
                Debug.LogWarning("The completed task reminder could not be marked as seen.", this);
            }

            pendingObjective = null;
            notificationScheduleRequested = false;
            CancelNotificationRoutine();
            SetRedBulletVisible(false);
        }

        bool clearedDisplayedMessageReminder = messageReminderDismissed &&
            (IsMessageTaskStartedObjectiveId(displayedScenarioReminderId) ||
             IsMessageTaskStartedObjectiveId(openedObjectiveNotificationPanelId));
        bool clearedDisplayedReminder =
            (checklistReminderCompleted && AreObjectiveIdsEquivalent(
                displayedScenarioReminderId,
                ChecklistTaskObjectiveId)) ||
            (emailReminderDismissed && IsEmailTaskStartedObjectiveId(displayedScenarioReminderId)) ||
            clearedDisplayedMessageReminder;
        if (clearedDisplayedReminder)
        {
            displayedScenarioReminderId = null;
            if (clearedDisplayedMessageReminder &&
                IsMessageTaskStartedObjectiveId(openedObjectiveNotificationPanelId))
            {
                openedObjectiveNotificationPanelId = null;
            }

            if (isNotificationPanelOpen || clearedDisplayedMessageReminder)
            {
                SetNotificationPanelEmptyState();
            }

            if (clearedDisplayedMessageReminder)
            {
                SetRedBulletVisible(false);
            }
        }

        if (clearedPendingMessageReminder || clearedDisplayedMessageReminder)
        {
            if (isNotificationPanelOpen && !clearedDisplayedMessageReminder)
            {
                SetNotificationPanelEmptyState();
            }

            ClearNotificationSlideCopy();
        }

        return clearedPendingReminder || clearedDisplayedReminder;
    }

    private void SynchronizeScenarioReminderRotation(
        int userId,
        List<ObjectivesCatalog.ObjectiveEntry> eligibleReminders)
    {
        string eligibilityKey = string.Empty;
        if (eligibleReminders != null)
        {
            for (int index = 0; index < eligibleReminders.Count; index++)
            {
                if (index > 0)
                {
                    eligibilityKey += "|";
                }

                eligibilityKey += eligibleReminders[index].StableId;
            }
        }

        if (scenarioReminderRotationUserId != userId ||
            !string.Equals(
                scenarioReminderRotationEligibilityKey,
                eligibilityKey,
                System.StringComparison.Ordinal))
        {
            scenarioReminderRotationUserId = userId;
            scenarioReminderRotationEligibilityKey = eligibilityKey;
            nextScenarioReminderIndex = 0;
            displayedScenarioReminderId = null;
        }
    }

    private void AdvanceScenarioReminderRotation(
        int userId,
        List<ObjectivesCatalog.ObjectiveEntry> eligibleReminders,
        string selectedObjectiveId)
    {
        SynchronizeScenarioReminderRotation(userId, eligibleReminders);
        if (eligibleReminders == null || eligibleReminders.Count == 0)
        {
            nextScenarioReminderIndex = 0;
            return;
        }

        for (int index = 0; index < eligibleReminders.Count; index++)
        {
            if (!AreObjectiveIdsEquivalent(eligibleReminders[index].StableId, selectedObjectiveId))
            {
                continue;
            }

            nextScenarioReminderIndex = (index + 1) % eligibleReminders.Count;
            return;
        }

        nextScenarioReminderIndex %= eligibleReminders.Count;
    }

    private static bool IsScenarioTaskStartedObjective(ObjectivesCatalog.ObjectiveEntry objective)
    {
        return objective != null &&
               (IsEmailTaskStartedObjectiveId(objective.StableId) ||
                IsMessageTaskStartedObjectiveId(objective.StableId));
    }

    private static bool IsEmailTaskStartedObjective(ObjectivesCatalog.ObjectiveEntry objective)
    {
        return objective != null && IsEmailTaskStartedObjectiveId(objective.StableId);
    }

    private static bool IsMessageTaskStartedObjective(ObjectivesCatalog.ObjectiveEntry objective)
    {
        return objective != null && IsMessageTaskStartedObjectiveId(objective.StableId);
    }

    private static bool IsEmailTaskStartedObjectiveId(string objectiveId)
    {
        return string.Equals(
            NormalizeObjectiveId(objectiveId),
            ScenarioObjectiveId,
            System.StringComparison.Ordinal);
    }

    private static bool IsMessageTaskStartedObjectiveId(string objectiveId)
    {
        return string.Equals(
            NormalizeObjectiveId(objectiveId),
            MessageTaskStartedObjectiveId,
            System.StringComparison.Ordinal);
    }


    private static bool HasCompletedCurrentOrLegacyScenario(DatabaseManager databaseManager, int userId)
    {
        return databaseManager.HasCompletedScenario(userId, ScenarioCompletionScenarioId) ||
               databaseManager.HasCompletedScenario(userId, PreviousScenarioCompletionScenarioId) ||
               databaseManager.HasCompletedScenario(userId, LegacyScenarioCompletionScenarioId);
    }

    private bool TryGetScenarioCompletionObjective(out ObjectivesCatalog.ObjectiveEntry objective)
    {
        if (objectivesCatalog.TryGetObjective(ScenarioCompletionObjectiveId, out objective))
        {
            return true;
        }

        return objectivesCatalog.TryGetObjective(LegacyScenarioCompletionObjectiveId, out objective);
    }

    private static string NormalizeObjectiveId(string objectiveId)
    {
        string normalizedId = string.IsNullOrWhiteSpace(objectiveId) ? string.Empty : objectiveId.Trim();
        if (string.Equals(normalizedId, LegacyChecklistTaskObjectiveId, System.StringComparison.Ordinal) ||
            string.Equals(normalizedId, PreviousChecklistTaskObjectiveId, System.StringComparison.Ordinal))
        {
            return ChecklistTaskObjectiveId;
        }

        if (string.Equals(normalizedId, LegacyScenarioObjectiveId, System.StringComparison.Ordinal) ||
            string.Equals(normalizedId, PreviousScenarioObjectiveId, System.StringComparison.Ordinal))
        {
            return ScenarioObjectiveId;
        }

        if (string.Equals(normalizedId, LegacyScenarioCompletionObjectiveId, System.StringComparison.Ordinal))
        {
            return ScenarioCompletionObjectiveId;
        }

        return normalizedId;
    }

    private static bool IsScenarioCompletionObjectiveId(string objectiveId)
    {
        return string.Equals(
            NormalizeObjectiveId(objectiveId),
            ScenarioCompletionObjectiveId,
            System.StringComparison.Ordinal);
    }

    private static bool AreObjectiveIdsEquivalent(string firstId, string secondId)
    {
        return string.Equals(
            NormalizeObjectiveId(firstId),
            NormalizeObjectiveId(secondId),
            System.StringComparison.Ordinal);
    }

    private static bool IsChecklistObjective(ObjectivesCatalog.ObjectiveEntry objective)
    {
        return objective != null &&
               (AreObjectiveIdsEquivalent(objective.StableId, ChecklistTaskObjectiveId) ||
                AreObjectiveIdsEquivalent(objective.StableId, ChecklistFinalReviewObjectiveId));
    }

    private static bool IsChecklistTask(ObjectivesCatalog.ObjectiveEntry objective)
    {
        return objective != null &&
               string.Equals(
                   NormalizeObjectiveId(objective.StableId),
                   ChecklistTaskObjectiveId,
                   System.StringComparison.Ordinal
               );
    }

    private void SetNotificationPanelCopy(ObjectivesCatalog.ObjectiveEntry objective)
    {
        notificationTitle.text = objective.Title;
        notificationMessage.text = objective.Message;
        notificationMessageIcon.SetActive(true);
    }

    private void SetNotificationSlideCopy(ObjectivesCatalog.ObjectiveEntry objective)
    {
        notificationSlideTitle.text = objective.Title;
        notificationSlideMessage.text = objective.Message;
        notificationSlideMessageIcon.SetActive(true);
    }

    private void ClearNotificationSlideCopy()
    {
        if (isReminderBannerActive)
        {
            reminderPreviousTitle = NoMessagesTitle;
            reminderPreviousMessage = NoMessagesMessage;
            reminderPreviousMessageIconVisible = true;
            return;
        }

        notificationSlideTitle.text = NoMessagesTitle;
        notificationSlideMessage.text = NoMessagesMessage;
        notificationSlideMessageIcon.SetActive(true);
    }

    private void SetNotificationPanelEmptyState()
    {
        notificationTitle.text = NoMessagesTitle;
        notificationMessage.text = NoMessagesMessage;
        notificationMessageIcon.SetActive(true);
    }

    /// <summary>
    /// Shows or hides the temporary taskbar notification cue used by the desktop tutorial.
    /// </summary>
    /// <param name="isVisible">Whether the tutorial cue should be visible.</param>
    public void SetTutorialNotificationCueVisible(bool isVisible)
    {
        if (!referencesValid)
        {
            return;
        }

        isTutorialNotificationCueVisible = isVisible;
        RefreshRedBulletVisibility();
    }

    private void SetRedBulletVisible(bool isVisible)
    {
        isObjectiveRedBulletVisible = isVisible;
        RefreshRedBulletVisibility();
    }

    private void RefreshRedBulletVisibility()
    {
        if (redBullet != null)
        {
            redBullet.SetActive(isObjectiveRedBulletVisible || isTutorialNotificationCueVisible);
        }
    }

    private void SetNotificationPanelOpen(bool isOpen)
    {
        isNotificationPanelOpen = isOpen;
        if (notificationPanel != null)
        {
            notificationPanel.SetActive(isOpen);
        }

        SetNotificationDismissOverlayVisible(isOpen);
    }

    private void SetNotificationDismissOverlayVisible(bool isVisible)
    {
        if (notificationDismissOverlay != null)
        {
            notificationDismissOverlay.SetActive(isVisible);
        }
    }

    private static bool TryGetCurrentDatabase(out DatabaseManager databaseManager)
    {
        databaseManager = DatabaseManager.Instance;
        return databaseManager != null && databaseManager.IsDatabaseReady && databaseManager.CurrentUserId > 0;
    }
}

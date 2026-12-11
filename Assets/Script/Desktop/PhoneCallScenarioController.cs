using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls the Phone Call scenario, its dialogs, and profile-scoped result persistence.
/// </summary>
public sealed class PhoneCallScenarioController : MonoBehaviour
{
    private const string MessageScenarioId = "2";
    private const string MessageTaskCompletedObjectiveId = "message-task-completed";
    private const string PhoneCallScenarioId = "3";
    private const string PhoneCallScenarioCheckpointId = "phone-scenario";
    private const string PhoneCallCompletedObjectiveId = "phone-call-completed";
    private const string ChecklistFinalReviewObjectiveId = "checklist-final-review";
    private const float ChecklistFinalReviewDelaySeconds = 2f;
    private const float NarrationMusicDuckMultiplier = 0.5f;
    private const int CorrectDecisionScore = 10;
    private const float ScenarioProgressPercent = 75f;
    private const int NoOutcome = 0;
    private const int BlockNumberOutcome = 1;
    private const int DoNotBlockOutcome = 2;
    private const int GiveCodeOutcome = 3;
    private const string AskingCodePlayedPreferenceKeyPrefix = "PhoneCallScenario.AskingCodePlayed.";

    [SerializeField, Min(0f)] private float repeatCallDelaySeconds = 2f;
    [SerializeField, Min(0f)] private float wrongOtpDelaySeconds = 2f;
    [SerializeField] private AudioClip incomingCallAudioClip;
    [SerializeField] private AudioClip askingCodeAudioClip;
    [SerializeField] private AudioClip giveCodeAudioClip;
    [SerializeField] private AudioSource phoneCallNarrationAudioSource;

    private GameObject phoneRoot;
    private GameObject spamCall;
    private GameObject incall;
    private GameObject beforeCall;
    private GameObject afterCall;
    private GameObject dialogRoot;
    private GameObject inspectDialog;
    private GameObject detailsDialog;
    private GameObject correctDialog;
    private GameObject wrongOtpDialog;
    private GameObject wrongNotBlockDialog;


    private Button spamCallHangupButton;
    private Button spamCallAnswerButton;
    private Button giveCodeButton;
    private Button inCallHangupButton;
    private Button inspectContinueButton;
    private Button blockButton;
    private Button notBlockButton;
    private Button correctContinueButton;
    private Button wrongOtpContinueButton;
    private Button wrongNotBlockContinueButton;

    private ObjectivesNotificationController objectivesNotificationController;
    private SaveStatusToastController saveStatusToastController;
    private ScenarioHintController scenarioHintController;
    private DecisionFeedbackAudioController decisionFeedbackAudioController;
    private DatabaseManager databaseManager;

    private Coroutine phoneCallStartRoutine;
    private Coroutine repeatedCallRoutine;
    private Coroutine wrongOtpRoutine;
    private Coroutine checklistFinalReviewRoutine;
    private Action<bool> saveCompletionCallback;
    private int currentUserId;
    private int currentRunId;
    private int spamCallHangupCount;
    private bool referencesValid;
    private bool objectiveEventSubscribed;
    private bool isScenarioCommitInProgress;
    private bool isIncomingCallRingtonePlaying;
    private bool isNarrationMusicDucked;
    private int narrationPlaybackId;
    private Coroutine narrationMusicDuckRoutine;

    private void Awake()
    {
        referencesValid = InitializeReferences();
        if (!referencesValid)
        {
            enabled = false;
            return;
        }

        SetInitialPhoneState();
    }

    private void OnEnable()
    {
        if (!referencesValid)
        {
            return;
        }

        SubscribeToObjectiveEvents();
        SubscribeToButtons();
        RefreshPhoneScenarioState();
    }

    private void Start()
    {
        if (referencesValid)
        {
            RefreshPhoneScenarioState();
        }
    }

    private void OnDisable()
    {
        StopIncomingCallRingtone();
        UnsubscribeFromObjectiveEvents();
        UnsubscribeFromButtons();
        StopActiveRoutines();
    }

    /// <summary>Gets the hint context for the visible Phone Call panel, when one is active.</summary>
    /// <param name="context">The active Phone Call hint context, or None when no call panel is active.</param>
    /// <returns>Whether a Phone Call panel currently provides a hint context.</returns>
    public bool TryGetActiveHintContext(out ScenarioHintContext context)
    {
        if (detailsDialog != null && detailsDialog.activeInHierarchy)
        {
            context = ScenarioHintContext.PhoneCallDetails;
            return true;
        }

        if (spamCall != null && spamCall.activeInHierarchy)
        {
            context = ScenarioHintContext.PhoneCallSpamCall;
            return true;
        }

        if (incall != null && incall.activeInHierarchy)
        {
            context = ScenarioHintContext.PhoneCallInCall;
            return true;
        }

        context = ScenarioHintContext.None;
        return false;
    }

    private bool InitializeReferences()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        Transform canvasTransform = canvas == null ? transform.root : canvas.rootCanvas.transform;
        RectTransform desktopBounds = canvasTransform.GetComponent<RectTransform>();
        RectTransform borderTop = FindRectTransform(canvasTransform, "Border/BorderTop");
        RectTransform borderBottom = FindRectTransform(canvasTransform, "Border/BorderBottom");
        RectTransform borderLeft = FindRectTransform(canvasTransform, "Border/BorderLeft");
        RectTransform borderRight = FindRectTransform(canvasTransform, "Border/BorderRight");
        DesktopApplicationsController windowManager =
            canvasTransform.GetComponentInChildren<DesktopApplicationsController>(true);

        phoneRoot = FindGameObject(canvasTransform, "Software/Phone");
        spamCall = FindGameObject(canvasTransform, "Software/Phone/SpamCall");
        incall = FindGameObject(canvasTransform, "Software/Phone/Incall");
        Transform spamCallHandleTransform = canvasTransform.Find("Software/Phone/SpamCall/Handle");
        Transform inCallHandleTransform = canvasTransform.Find("Software/Phone/Incall/Handle");
        ConfigurePhoneCallDragHandle(
            spamCallHandleTransform, spamCall, desktopBounds, borderTop, borderBottom, borderLeft, borderRight, windowManager);
        ConfigurePhoneCallDragHandle(
            inCallHandleTransform, incall, desktopBounds, borderTop, borderBottom, borderLeft, borderRight, windowManager);
        beforeCall = FindGameObject(canvasTransform, "Software/Phone/Incall/Card/Before");
        afterCall = FindGameObject(canvasTransform, "Software/Phone/Incall/Card/After");
        dialogRoot = FindGameObject(canvasTransform, "Software/Phone/Dialog");
        inspectDialog = FindGameObject(canvasTransform, "Software/Phone/Dialog/Inspect");
        detailsDialog = FindGameObject(canvasTransform, "Software/Phone/Dialog/Details");
        correctDialog = FindGameObject(canvasTransform, "Software/Phone/Dialog/Correct");
        wrongOtpDialog = FindGameObject(canvasTransform, "Software/Phone/Dialog/WrongOTP");
        wrongNotBlockDialog = FindGameObject(canvasTransform, "Software/Phone/Dialog/WrongNotBlock");

        spamCallHangupButton = FindButton(canvasTransform, "Software/Phone/SpamCall/Card/ButtonHangup");
        spamCallAnswerButton = FindButton(canvasTransform, "Software/Phone/SpamCall/Card/ButtonAnswer");
        giveCodeButton = FindButton(canvasTransform, "Software/Phone/Incall/Card/Before/ButtonGive");
        inCallHangupButton = FindButton(canvasTransform, "Software/Phone/Incall/Card/Before/ButtonHang");
        inspectContinueButton = FindButton(canvasTransform, "Software/Phone/Dialog/Inspect/Background/ContinueButton");
        blockButton = FindButton(canvasTransform, "Software/Phone/Dialog/Details/Background/ButtonBlock");
        notBlockButton = FindButton(canvasTransform, "Software/Phone/Dialog/Details/Background/ButtonNotBlock");
        correctContinueButton = FindButton(canvasTransform, "Software/Phone/Dialog/Correct/Background/ContinueButton");
        wrongOtpContinueButton = FindButton(canvasTransform, "Software/Phone/Dialog/WrongOTP/Background/ContinueButton");
        wrongNotBlockContinueButton = FindButton(canvasTransform, "Software/Phone/Dialog/WrongNotBlock/Background/ContinueButton");

        Transform notificationTransform = canvasTransform.Find("Taskbar/Notification");
        objectivesNotificationController = notificationTransform == null
            ? null
            : notificationTransform.GetComponent<ObjectivesNotificationController>();
        saveStatusToastController = canvasTransform.GetComponent<SaveStatusToastController>();
        Transform soundHintTransform = canvasTransform.Find("Taskbar/Sound");
        scenarioHintController = soundHintTransform == null
            ? null
            : soundHintTransform.GetComponent<ScenarioHintController>();
        decisionFeedbackAudioController = canvasTransform.GetComponentInChildren<DecisionFeedbackAudioController>(true);
        databaseManager = DatabaseManager.Instance;

        if (phoneRoot == null || spamCall == null || incall == null || beforeCall == null || afterCall == null ||
            dialogRoot == null || inspectDialog == null || detailsDialog == null || correctDialog == null ||
            wrongOtpDialog == null || wrongNotBlockDialog == null || spamCallHangupButton == null ||
            spamCallAnswerButton == null || giveCodeButton == null || inCallHangupButton == null ||
            inspectContinueButton == null || blockButton == null || notBlockButton == null ||
            correctContinueButton == null || wrongOtpContinueButton == null || wrongNotBlockContinueButton == null ||
            objectivesNotificationController == null || saveStatusToastController == null)
        {
            Debug.LogError(
                "PhoneCallScenarioController requires the Phone UI, notification/save controllers, and all call/result buttons under the expected Canvas paths.",
                this);
            return false;
        }

        if (scenarioHintController == null)
        {
            Debug.LogWarning("PhoneCallScenarioController could not find the Sound hint controller.", this);
        }

        if (decisionFeedbackAudioController == null)
        {
            Debug.LogWarning("PhoneCallScenarioController could not find the shared decision feedback audio controller.", this);
        }

        return true;
    }

    private PhoneCallCardDragHandle ConfigurePhoneCallDragHandle(
        Transform handleTransform,
        GameObject panelObject,
        RectTransform desktopBounds,
        RectTransform borderTop,
        RectTransform borderBottom,
        RectTransform borderLeft,
        RectTransform borderRight,
        DesktopApplicationsController windowManager)
    {
        if (handleTransform == null || panelObject == null)
        {
            Debug.LogWarning("Phone Call drag handle or panel is missing; that call panel will not be draggable.", this);
            return null;
        }

        Image dragSurface = handleTransform.GetComponent<Image>();
        if (dragSurface == null)
        {
            dragSurface = handleTransform.gameObject.AddComponent<Image>();
        }

        dragSurface.color = new Color(1f, 1f, 1f, 0f);
        dragSurface.raycastTarget = true;
        PhoneCallCardDragHandle dragHandle = handleTransform.GetComponent<PhoneCallCardDragHandle>();
        if (dragHandle == null)
        {
            dragHandle = handleTransform.gameObject.AddComponent<PhoneCallCardDragHandle>();
        }

        dragHandle.Configure(
            panelObject.transform as RectTransform,
            desktopBounds,
            borderTop,
            borderBottom,
            borderLeft,
            borderRight,
            windowManager,
            true);
        handleTransform.SetAsLastSibling();
        return dragHandle;
    }

    private void SetInitialPhoneState()
    {
        spamCallHangupCount = 0;
        phoneRoot.SetActive(false);
        SetSpamCallVisible(false);
        incall.SetActive(false);
        beforeCall.SetActive(true);
        afterCall.SetActive(false);
        HideAllDialogs();
        SetContinueButtonsInteractable(true);
    }

    private void SetSpamCallVisible(bool isVisible)
    {
        if (spamCall == null)
        {
            return;
        }

        if (!isVisible)
        {
            StopIncomingCallRingtone();
            spamCall.SetActive(false);
            return;
        }

        spamCall.SetActive(true);
        PlayIncomingCallRingtone();
    }

    private void PlayIncomingCallRingtone()
    {
        if (phoneCallNarrationAudioSource == null || incomingCallAudioClip == null)
        {
            Debug.LogWarning(
                "PhoneCallScenarioController cannot play the incoming-call ringtone because its AudioSource or AudioClip is missing.",
                this);
            return;
        }

        phoneCallNarrationAudioSource.Stop();
        phoneCallNarrationAudioSource.clip = incomingCallAudioClip;
        phoneCallNarrationAudioSource.loop = true;
        phoneCallNarrationAudioSource.Play();
        isIncomingCallRingtonePlaying = true;
    }

    private void StopIncomingCallRingtone()
    {
        if (!isIncomingCallRingtonePlaying)
        {
            return;
        }

        isIncomingCallRingtonePlaying = false;
        if (phoneCallNarrationAudioSource == null)
        {
            return;
        }

        phoneCallNarrationAudioSource.Stop();
        phoneCallNarrationAudioSource.loop = false;
    }

    private void SubscribeToObjectiveEvents()
    {
        if (objectiveEventSubscribed || objectivesNotificationController == null)
        {
            return;
        }

        objectivesNotificationController.ObjectiveNotificationPanelClosed -= OnObjectiveNotificationPanelClosed;
        objectivesNotificationController.ObjectiveNotificationPanelClosed += OnObjectiveNotificationPanelClosed;
        objectivesNotificationController.ObjectiveOpened -= OnObjectiveOpened;
        objectivesNotificationController.ObjectiveOpened += OnObjectiveOpened;
        objectiveEventSubscribed = true;
    }

    private void UnsubscribeFromObjectiveEvents()
    {
        if (!objectiveEventSubscribed || objectivesNotificationController == null)
        {
            return;
        }

        objectivesNotificationController.ObjectiveNotificationPanelClosed -= OnObjectiveNotificationPanelClosed;
        objectivesNotificationController.ObjectiveOpened -= OnObjectiveOpened;
        objectiveEventSubscribed = false;
    }

    private void SubscribeToButtons()
    {
        AddButtonListener(spamCallHangupButton, OnSpamCallHangupClicked);
        AddButtonListener(spamCallAnswerButton, OnSpamCallAnswerClicked);
        AddButtonListener(giveCodeButton, OnGiveCodeClicked);
        AddButtonListener(inCallHangupButton, OnInCallHangupClicked);
        AddButtonListener(inspectContinueButton, OnInspectContinueClicked);
        AddButtonListener(blockButton, OnBlockClicked);
        AddButtonListener(notBlockButton, OnNotBlockClicked);
        AddButtonListener(correctContinueButton, OnCorrectContinueClicked);
        AddButtonListener(wrongOtpContinueButton, OnWrongOtpContinueClicked);
        AddButtonListener(wrongNotBlockContinueButton, OnWrongNotBlockContinueClicked);
    }

    private void UnsubscribeFromButtons()
    {
        RemoveButtonListener(spamCallHangupButton, OnSpamCallHangupClicked);
        RemoveButtonListener(spamCallAnswerButton, OnSpamCallAnswerClicked);
        RemoveButtonListener(giveCodeButton, OnGiveCodeClicked);
        RemoveButtonListener(inCallHangupButton, OnInCallHangupClicked);
        RemoveButtonListener(inspectContinueButton, OnInspectContinueClicked);
        RemoveButtonListener(blockButton, OnBlockClicked);
        RemoveButtonListener(notBlockButton, OnNotBlockClicked);
        RemoveButtonListener(correctContinueButton, OnCorrectContinueClicked);
        RemoveButtonListener(wrongOtpContinueButton, OnWrongOtpContinueClicked);
        RemoveButtonListener(wrongNotBlockContinueButton, OnWrongNotBlockContinueClicked);
    }

    private void OnObjectiveNotificationPanelClosed(string objectiveId)
    {
        if (!string.Equals(NormalizeId(objectiveId), PhoneCallCompletedObjectiveId, StringComparison.Ordinal) ||
            !RefreshActiveProfile() || !HasCompletedPhoneCallScenario())
        {
            return;
        }

        ScheduleChecklistFinalReview();
    }

    private void OnObjectiveOpened(string objectiveId)
    {
        if (!string.Equals(
                NormalizeId(objectiveId),
                MessageTaskCompletedObjectiveId,
                StringComparison.Ordinal) ||
            !RefreshActiveProfile() ||
            !IsMessageScenarioCompleted() ||
            !databaseManager.HasDismissedMessageScenarioFeedback(currentUserId) ||
            !databaseManager.HasSeenObjective(currentUserId, MessageTaskCompletedObjectiveId))
        {
            return;
        }

        SchedulePhoneCallStart();
    }

    private void RefreshPhoneScenarioState()
    {
        if (!RefreshActiveProfile())
        {
            return;
        }

        if (HasCompletedPhoneCallScenario())
        {
            RestoreCommittedFeedbackIfNeeded();
            return;
        }

        int pendingOutcome = databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId);
        if (IsValidOutcome(pendingOutcome))
        {
            ShowStagedOutcome(pendingOutcome);
            return;
        }

        if (IsMessageScenarioCompleted() &&
            databaseManager.HasDismissedMessageScenarioFeedback(currentUserId) &&
            databaseManager.HasSeenObjective(currentUserId, MessageTaskCompletedObjectiveId))
        {
            SchedulePhoneCallStart();
        }
    }

    private bool RefreshActiveProfile()
    {
        databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady || databaseManager.CurrentUserId <= 0 ||
            databaseManager.CurrentRunId <= 0)
        {
            currentUserId = 0;
            currentRunId = 0;
            return false;
        }

        int activeUserId = databaseManager.CurrentUserId;
        int activeRunId = databaseManager.CurrentRunId;
        if (!databaseManager.IsCurrentProfileRun(activeUserId, activeRunId))
        {
            currentUserId = 0;
            currentRunId = 0;
            return false;
        }

        if (currentUserId != activeUserId || currentRunId != activeRunId)
        {
            StopActiveRoutines();
            SetInitialPhoneState();
            currentUserId = activeUserId;
            currentRunId = activeRunId;
            spamCallHangupCount = 0;
        }

        return true;
    }

    private bool IsMessageScenarioCompleted()
    {
        return databaseManager != null && currentUserId > 0 &&
               databaseManager.HasCompletedScenario(currentUserId, MessageScenarioId);
    }

    private bool HasCompletedPhoneCallScenario()
    {
        return databaseManager != null && currentUserId > 0 &&
               databaseManager.HasCompletedScenario(currentUserId, PhoneCallScenarioId);
    }

    private void SchedulePhoneCallStart()
    {
        if (phoneCallStartRoutine != null || !CanStartPhoneCall())
        {
            return;
        }

        int scheduledUserId = currentUserId;
        int scheduledRunId = currentRunId;
        phoneCallStartRoutine = StartCoroutine(ShowIncomingCallAfterDelay(
            repeatCallDelaySeconds,
            scheduledUserId,
            scheduledRunId));
    }

    private void ScheduleChecklistFinalReview()
    {
        if (checklistFinalReviewRoutine != null || currentUserId <= 0 || currentRunId <= 0 ||
            !HasCompletedPhoneCallScenario() ||
            databaseManager.HasSeenObjective(currentUserId, ChecklistFinalReviewObjectiveId))
        {
            return;
        }

        int scheduledUserId = currentUserId;
        int scheduledRunId = currentRunId;
        checklistFinalReviewRoutine = StartCoroutine(ShowChecklistFinalReviewAfterDelay(
            ChecklistFinalReviewDelaySeconds,
            scheduledUserId,
            scheduledRunId));
    }

    private IEnumerator ShowChecklistFinalReviewAfterDelay(float delaySeconds, int scheduledUserId, int scheduledRunId)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delaySeconds));
        checklistFinalReviewRoutine = null;
        if (!IsSameActiveProfile(scheduledUserId, scheduledRunId) || !HasCompletedPhoneCallScenario())
        {
            yield break;
        }

        objectivesNotificationController.PresentChecklistFinalReviewNotification();
    }

    private bool CanStartPhoneCall()
    {
        return currentUserId > 0 && currentRunId > 0 && IsMessageScenarioCompleted() &&
               databaseManager.HasDismissedMessageScenarioFeedback(currentUserId) &&
               databaseManager.HasSeenObjective(currentUserId, MessageTaskCompletedObjectiveId) &&
               !HasCompletedPhoneCallScenario() &&
               databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId) == NoOutcome;
    }

    private IEnumerator ShowIncomingCallAfterDelay(float delaySeconds, int scheduledUserId, int scheduledRunId)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delaySeconds));
        phoneCallStartRoutine = null;
        if (!RefreshActiveProfile() || currentUserId != scheduledUserId || currentRunId != scheduledRunId ||
            !CanStartPhoneCall())
        {
            yield break;
        }

        if (!EnsurePhoneCallTimerStarted())
        {
            Debug.LogWarning("The Phone Call response timer could not be persisted; the incoming call was not shown.", this);
            yield break;
        }

        spamCallHangupCount = 0;
        phoneRoot.SetActive(true);
        incall.SetActive(false);
        beforeCall.SetActive(true);
        afterCall.SetActive(false);
        HideAllDialogs();
        SetSpamCallVisible(true);
    }

    private void OnSpamCallHangupClicked()
    {
        if (!CanInteractWithCallPanel(spamCall))
        {
            return;
        }

        spamCallHangupCount++;
        if (spamCallHangupCount >= 2)
        {
            ShowInspectDialog();
            return;
        }

        SetSpamCallVisible(false);
        if (repeatedCallRoutine == null)
        {
            repeatedCallRoutine = StartCoroutine(ShowRepeatedIncomingCall(
                repeatCallDelaySeconds,
                currentUserId,
                currentRunId));
        }
    }

    private IEnumerator ShowRepeatedIncomingCall(float delaySeconds, int scheduledUserId, int scheduledRunId)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delaySeconds));
        repeatedCallRoutine = null;
        if (!IsSameActiveProfile(scheduledUserId, scheduledRunId) || !CanStartPhoneCall() || !phoneRoot.activeSelf)
        {
            yield break;
        }

        SetSpamCallVisible(true);
    }

    private void OnSpamCallAnswerClicked()
    {
        if (!CanInteractWithCallPanel(spamCall))
        {
            return;
        }

        SetSpamCallVisible(false);
        incall.SetActive(true);
        beforeCall.SetActive(true);
        afterCall.SetActive(false);
        HideAllDialogs();
        PlayAskingCodeForActiveProfile();
    }

    private void OnInCallHangupClicked()
    {
        if (!CanInteractWithCallPanel(incall) || !beforeCall.activeSelf)
        {
            return;
        }

        StopNarrationIfPlaying(askingCodeAudioClip);
        ShowInspectDialog();
    }

    private void StopNarrationIfPlaying(AudioClip narrationClip)
    {
        if (phoneCallNarrationAudioSource == null || narrationClip == null ||
            phoneCallNarrationAudioSource.clip != narrationClip)
        {
            return;
        }

        if (phoneCallNarrationAudioSource.isPlaying)
        {
            phoneCallNarrationAudioSource.Stop();
        }

        phoneCallNarrationAudioSource.loop = false;
        CancelNarrationMusicDucking();
    }

    private void ShowInspectDialog()
    {
        dialogRoot.SetActive(true);
        inspectDialog.SetActive(true);
        inspectDialog.transform.SetAsLastSibling();
        detailsDialog.SetActive(false);
        correctDialog.SetActive(false);
        wrongOtpDialog.SetActive(false);
        wrongNotBlockDialog.SetActive(false);
    }

    private void OnInspectContinueClicked()
    {
        if (!CanInteractWithPhoneDialog(inspectDialog))
        {
            return;
        }

        SetSpamCallVisible(false);
        incall.SetActive(false);
        HideAllDialogs();
        phoneRoot.SetActive(true);
        dialogRoot.SetActive(true);
        detailsDialog.SetActive(true);
        detailsDialog.transform.SetAsLastSibling();
    }

    private void OnBlockClicked()
    {
        if (!CanInteractWithPhoneDialog(detailsDialog) || !StageScenarioDecision(BlockNumberOutcome))
        {
            return;
        }

        ShowResultDialog(correctDialog, true);
        PlayDecisionFeedbackAudioForOutcome(BlockNumberOutcome, currentUserId, currentRunId);
    }

    private void OnNotBlockClicked()
    {
        if (!CanInteractWithPhoneDialog(detailsDialog) || !StageScenarioDecision(DoNotBlockOutcome))
        {
            return;
        }

        ShowResultDialog(wrongNotBlockDialog, true);
        PlayDecisionFeedbackAudioForOutcome(DoNotBlockOutcome, currentUserId, currentRunId);
    }

    private void OnGiveCodeClicked()
    {
        if (!CanInteractWithCallPanel(incall) || !beforeCall.activeSelf || !StageScenarioDecision(GiveCodeOutcome))
        {
            return;
        }

        StopNarrationIfPlaying(askingCodeAudioClip);
        beforeCall.SetActive(false);
        afterCall.SetActive(true);
        StartGiveCodeNarrationOrFallback(currentUserId, currentRunId);
    }

    private void PlayAskingCodeForActiveProfile()
    {
        if (currentUserId <= 0)
        {
            return;
        }

        string preferenceKey = AskingCodePlayedPreferenceKeyPrefix + currentUserId;
        if (PlayerPrefs.GetInt(preferenceKey, 0) != 0)
        {
            return;
        }

        PlayerPrefs.SetInt(preferenceKey, 1);
        PlayerPrefs.Save();
        if (TryPlayNarration(askingCodeAudioClip, "asking-code"))
        {
            BeginNarrationMusicDucking(askingCodeAudioClip);
        }
    }

    private void StartGiveCodeNarrationOrFallback(int scheduledUserId, int scheduledRunId)
    {
        if (phoneCallNarrationAudioSource == null || giveCodeAudioClip == null)
        {
            Debug.LogWarning(
                "PhoneCallScenarioController cannot play give-code narration because its AudioSource or AudioClip is missing; using the WrongOTP delay.",
                this);
            wrongOtpRoutine = StartCoroutine(ShowWrongOtpAfterDelay(
                wrongOtpDelaySeconds,
                scheduledUserId,
                scheduledRunId));
            return;
        }

        CancelNarrationMusicDucking();
        phoneCallNarrationAudioSource.Stop();
        phoneCallNarrationAudioSource.clip = giveCodeAudioClip;
        phoneCallNarrationAudioSource.Play();
        BeginNarrationMusicDucking(giveCodeAudioClip);
        wrongOtpRoutine = StartCoroutine(ShowWrongOtpAfterNarration(scheduledUserId, scheduledRunId));
    }

    private bool TryPlayNarration(AudioClip clip, string narrationName)
    {
        if (phoneCallNarrationAudioSource == null || clip == null)
        {
            Debug.LogWarning(
                "PhoneCallScenarioController cannot play " + narrationName + " narration because its AudioSource or AudioClip is missing.",
                this);
            return false;
        }

        CancelNarrationMusicDucking();
        phoneCallNarrationAudioSource.Stop();
        phoneCallNarrationAudioSource.clip = clip;
        phoneCallNarrationAudioSource.Play();
        return true;
    }

    private void BeginNarrationMusicDucking(AudioClip narrationClip)
    {
        CancelNarrationMusicDucking();
        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null || narrationClip == null)
        {
            return;
        }

        audioManager.BeginMusicDucking(NarrationMusicDuckMultiplier);
        isNarrationMusicDucked = true;
        int playbackId = ++narrationPlaybackId;
        narrationMusicDuckRoutine = StartCoroutine(RestoreMusicAfterNarration(narrationClip, playbackId));
    }

    private IEnumerator RestoreMusicAfterNarration(AudioClip narrationClip, int playbackId)
    {
        yield return null;
        while (playbackId == narrationPlaybackId &&
               phoneCallNarrationAudioSource != null &&
               phoneCallNarrationAudioSource.clip == narrationClip &&
               phoneCallNarrationAudioSource.isPlaying)
        {
            yield return null;
        }

        if (playbackId != narrationPlaybackId)
        {
            yield break;
        }

        narrationMusicDuckRoutine = null;
        EndNarrationMusicDucking();
    }

    private void CancelNarrationMusicDucking()
    {
        narrationPlaybackId++;
        if (narrationMusicDuckRoutine != null)
        {
            StopCoroutine(narrationMusicDuckRoutine);
            narrationMusicDuckRoutine = null;
        }

        EndNarrationMusicDucking();
    }

    private void EndNarrationMusicDucking()
    {
        if (!isNarrationMusicDucked)
        {
            return;
        }

        isNarrationMusicDucked = false;
        AudioManager.Instance?.EndMusicDucking();
    }

    private IEnumerator ShowWrongOtpAfterNarration(int scheduledUserId, int scheduledRunId)
    {
        yield return null;
        if (!CanShowPendingWrongOtp(scheduledUserId, scheduledRunId))
        {
            wrongOtpRoutine = null;
            yield break;
        }

        bool playbackStarted = phoneCallNarrationAudioSource != null &&
                               phoneCallNarrationAudioSource.clip == giveCodeAudioClip &&
                               phoneCallNarrationAudioSource.isPlaying;
        if (!playbackStarted)
        {
            Debug.LogWarning(
                "PhoneCallScenarioController give-code playback did not start; using the WrongOTP delay.",
                this);
            EndNarrationMusicDucking();
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, wrongOtpDelaySeconds));
        }
        else
        {
            while (phoneCallNarrationAudioSource != null &&
                   phoneCallNarrationAudioSource.clip == giveCodeAudioClip &&
                   phoneCallNarrationAudioSource.isPlaying)
            {
                if (!CanShowPendingWrongOtp(scheduledUserId, scheduledRunId))
                {
                    EndNarrationMusicDucking();
                    wrongOtpRoutine = null;
                    yield break;
                }

                yield return null;
            }
        }

        EndNarrationMusicDucking();
        wrongOtpRoutine = null;
        if (CanShowPendingWrongOtp(scheduledUserId, scheduledRunId))
        {
            ShowResultDialog(wrongOtpDialog, false);
            PlayDecisionFeedbackAudioForOutcome(GiveCodeOutcome, scheduledUserId, scheduledRunId);
        }
    }

    private bool CanShowPendingWrongOtp(int scheduledUserId, int scheduledRunId)
    {
        return IsSameActiveProfile(scheduledUserId, scheduledRunId) &&
               databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId) == GiveCodeOutcome &&
               !HasCompletedPhoneCallScenario();
    }

    private IEnumerator ShowWrongOtpAfterDelay(float delaySeconds, int scheduledUserId, int scheduledRunId)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delaySeconds));
        wrongOtpRoutine = null;
        if (!IsSameActiveProfile(scheduledUserId, scheduledRunId) ||
            databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId) != GiveCodeOutcome ||
            HasCompletedPhoneCallScenario())
        {
            yield break;
        }

        ShowResultDialog(wrongOtpDialog, false);
        PlayDecisionFeedbackAudioForOutcome(GiveCodeOutcome, scheduledUserId, scheduledRunId);
    }

    private bool StageScenarioDecision(int outcome)
    {
        if (!IsValidOutcome(outcome) || !RefreshActiveProfile() || isScenarioCommitInProgress ||
            HasCompletedPhoneCallScenario() || !databaseManager.IsCurrentProfileRun(currentUserId, currentRunId) ||
            databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId) != NoOutcome)
        {
            return false;
        }

        long startTicks = databaseManager.GetPhoneCallScenarioStartUtcTicks(currentUserId);
        if (startTicks <= 0L || startTicks > DateTime.UtcNow.Ticks)
        {
            if (!EnsurePhoneCallTimerStarted())
            {
                return false;
            }

            startTicks = databaseManager.GetPhoneCallScenarioStartUtcTicks(currentUserId);
        }

        long responseMilliseconds = Math.Max(0L, (DateTime.UtcNow.Ticks - startTicks) / TimeSpan.TicksPerMillisecond);
        if (!databaseManager.SetPhoneCallScenarioFeedbackDismissed(currentUserId, false) ||
            !databaseManager.SetPhoneCallScenarioResponseTimeMilliseconds(currentUserId, responseMilliseconds) ||
            !databaseManager.SetPhoneCallScenarioPendingOutcome(currentUserId, outcome))
        {
            Debug.LogWarning("The Phone Call decision could not be staged in profile storage.", this);
            return false;
        }

        return true;
    }

    private void ShowResultDialog(GameObject resultDialog, bool keepDetailsVisible)
    {
        dialogRoot.SetActive(true);
        inspectDialog.SetActive(false);
        if (!keepDetailsVisible)
        {
            detailsDialog.SetActive(false);
        }

        correctDialog.SetActive(resultDialog == correctDialog);
        wrongOtpDialog.SetActive(resultDialog == wrongOtpDialog);
        wrongNotBlockDialog.SetActive(resultDialog == wrongNotBlockDialog);
        resultDialog.transform.SetAsLastSibling();
        SetContinueButtonsInteractable(true);
    }

    private void ShowStagedOutcome(int outcome)
    {
        phoneRoot.SetActive(true);
        HideAllDialogs();
        if (outcome == GiveCodeOutcome)
        {
            SetSpamCallVisible(false);
            incall.SetActive(true);
            beforeCall.SetActive(false);
            afterCall.SetActive(true);
            ShowResultDialog(wrongOtpDialog, false);
        }
        else
        {
            SetSpamCallVisible(false);
            incall.SetActive(false);
            detailsDialog.SetActive(true);
            detailsDialog.transform.SetAsLastSibling();
            ShowResultDialog(outcome == BlockNumberOutcome ? correctDialog : wrongNotBlockDialog, true);
        }

        PlayDecisionFeedbackAudioForOutcome(outcome, currentUserId, currentRunId);
    }

    private void PlayDecisionFeedbackAudioForOutcome(int outcome, int expectedUserId, int expectedRunId)
    {
        if (!IsValidOutcome(outcome) || decisionFeedbackAudioController == null ||
            !IsSameActiveProfile(expectedUserId, expectedRunId) ||
            databaseManager.GetPhoneCallScenarioPendingOutcome(expectedUserId) != outcome)
        {
            return;
        }

        string decisionKey = "user:" + expectedUserId +
                             ":run:" + expectedRunId +
                             ":scenario:" + PhoneCallScenarioId +
                             ":action:" + GetPlayerAction(outcome);
        decisionFeedbackAudioController.PlayDecisionFeedback(decisionKey, outcome == BlockNumberOutcome);
    }

    private void OnCorrectContinueClicked()
    {
        ContinueScenarioFeedback(correctContinueButton);
    }

    private void OnWrongOtpContinueClicked()
    {
        ContinueScenarioFeedback(wrongOtpContinueButton);
    }

    private void OnWrongNotBlockContinueClicked()
    {
        ContinueScenarioFeedback(wrongNotBlockContinueButton);
    }

    private void ContinueScenarioFeedback(Button continueButton)
    {
        if (continueButton == null || isScenarioCommitInProgress)
        {
            return;
        }

        continueButton.interactable = false;
        if (!RefreshActiveProfile())
        {
            continueButton.interactable = true;
            return;
        }

        if (HasCompletedPhoneCallScenario())
        {
            if (!FinishCommittedScenarioFeedback())
            {
                continueButton.interactable = true;
            }

            return;
        }

        int outcome = databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId);
        if (!IsValidOutcome(outcome) || !databaseManager.IsCurrentProfileRun(currentUserId, currentRunId))
        {
            continueButton.interactable = true;
            return;
        }

        string playerAction = GetPlayerAction(outcome);
        bool isCorrect = outcome == BlockNumberOutcome;
        long responseMilliseconds = databaseManager.GetPhoneCallScenarioResponseTimeMilliseconds(currentUserId);
        if (!databaseManager.SetPhoneCallScenarioFeedbackDismissed(currentUserId, false))
        {
            continueButton.interactable = true;
            Debug.LogWarning("The Phone Call feedback state could not be staged for saving.", this);
            return;
        }

        isScenarioCommitInProgress = true;
        int commitUserId = currentUserId;
        int commitRunId = currentRunId;
        scenarioHintController?.BeginPhoneCallCompletionSave();
        saveCompletionCallback = succeeded =>
        {
            if (continueButton != null && !succeeded)
            {
                continueButton.interactable = true;
            }
        };

        saveStatusToastController.RunScenarioSave(
            () => databaseManager.CommitScenarioObjectiveCompletion(
                commitUserId,
                commitRunId,
                PhoneCallScenarioId,
                playerAction,
                isCorrect,
                responseMilliseconds / 1000d,
                isCorrect ? CorrectDecisionScore : 0,
                PhoneCallScenarioCheckpointId,
                ScenarioProgressPercent),
            OnScenarioDecisionSaveCompleted);
    }

    private void OnScenarioDecisionSaveCompleted(bool saveSucceeded)
    {
        isScenarioCommitInProgress = false;
        Action<bool> completionCallback = saveCompletionCallback;
        saveCompletionCallback = null;
        if (!saveSucceeded)
        {
            scenarioHintController?.CancelPhoneCallCompletionSave();
            Debug.LogWarning("The Phone Call result save failed. The staged choice can be retried.", this);
            completionCallback?.Invoke(false);
            return;
        }

        RefreshActiveProfile();
        if (!FinishCommittedScenarioFeedback())
        {
            completionCallback?.Invoke(false);
        }
    }

    private bool FinishCommittedScenarioFeedback()
    {
        if (!RefreshActiveProfile() || !HasCompletedPhoneCallScenario())
        {
            return false;
        }

        if (!databaseManager.SetPhoneCallScenarioFeedbackDismissed(currentUserId, true))
        {
            Debug.LogWarning("The Phone Call feedback dismissal could not be persisted.", this);
            return false;
        }

        if (scenarioHintController != null &&
            !scenarioHintController.RetireHintControlAfterPhoneCallCompletion())
        {
            Debug.LogWarning("The Sound hint control was hidden, but its profile retirement flag could not be saved.", this);
        }

        if (!databaseManager.ClearPhoneCallScenarioTransientPreferences(currentUserId))
        {
            Debug.LogWarning("The Phone Call transient decision data could not be cleared after saving.", this);
        }

        StopActiveRoutines();
        HideAllDialogs();
        phoneRoot.SetActive(false);
        SetSpamCallVisible(false);
        incall.SetActive(false);
        beforeCall.SetActive(true);
        afterCall.SetActive(false);
        objectivesNotificationController.PresentPhoneCallCompletionNotification();

        return true;
    }

    private void RestoreCommittedFeedbackIfNeeded()
    {
        if (scenarioHintController != null)
        {
            scenarioHintController.RetireHintControlAfterPhoneCallCompletion();
        }

        if (databaseManager.HasDismissedPhoneCallScenarioFeedback(currentUserId))
        {
            objectivesNotificationController.PresentPhoneCallCompletionNotification();
            return;
        }

        int pendingOutcome = databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId);
        if (!IsValidOutcome(pendingOutcome))
        {
            pendingOutcome = RestoreCommittedOutcomeFromDatabase();
        }

        if (IsValidOutcome(pendingOutcome) && !databaseManager.HasDismissedPhoneCallScenarioFeedback(currentUserId))
        {
            if (databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId) == NoOutcome)
            {
                databaseManager.SetPhoneCallScenarioPendingOutcome(currentUserId, pendingOutcome);
            }

            ShowStagedOutcome(pendingOutcome);
            return;
        }

        if (!databaseManager.HasDismissedPhoneCallScenarioFeedback(currentUserId))
        {
            databaseManager.SetPhoneCallScenarioFeedbackDismissed(currentUserId, true);
        }

        objectivesNotificationController.PresentPhoneCallCompletionNotification();
    }

    private int RestoreCommittedOutcomeFromDatabase()
    {
        var summaries = databaseManager.GetScenarioResultSummaries(currentUserId);
        for (int index = 0; index < summaries.Count; index++)
        {
            ScenarioResultSummary summary = summaries[index];
            if (summary == null || summary.scenario_id != 3)
            {
                continue;
            }

            int outcome = GetOutcomeForPlayerAction(summary.player_action);
            if (!IsValidOutcome(outcome))
            {
                continue;
            }

            long responseMilliseconds = Math.Max(0L, (long)Math.Round(summary.response_time * 1000d));
            databaseManager.SetPhoneCallScenarioResponseTimeMilliseconds(currentUserId, responseMilliseconds);
            databaseManager.SetPhoneCallScenarioPendingOutcome(currentUserId, outcome);
            return outcome;
        }

        return NoOutcome;
    }

    private bool EnsurePhoneCallTimerStarted()
    {
        if (databaseManager == null || currentUserId <= 0)
        {
            return false;
        }

        long existingTicks = databaseManager.GetPhoneCallScenarioStartUtcTicks(currentUserId);
        long nowTicks = DateTime.UtcNow.Ticks;
        if (existingTicks > 0L && existingTicks <= nowTicks)
        {
            return true;
        }

        return databaseManager.SetPhoneCallScenarioStartUtcTicks(currentUserId, nowTicks);
    }

    private bool CanInteractWithCallPanel(GameObject panel)
    {
        return panel != null && panel.activeInHierarchy && RefreshActiveProfile() &&
               !isScenarioCommitInProgress && !HasCompletedPhoneCallScenario() &&
               databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId) == NoOutcome &&
               databaseManager.IsCurrentProfileRun(currentUserId, currentRunId);
    }

    private bool CanInteractWithPhoneDialog(GameObject dialog)
    {
        return dialog != null && dialog.activeInHierarchy && RefreshActiveProfile() &&
               !isScenarioCommitInProgress && !HasCompletedPhoneCallScenario() &&
               databaseManager.GetPhoneCallScenarioPendingOutcome(currentUserId) == NoOutcome &&
               databaseManager.IsCurrentProfileRun(currentUserId, currentRunId);
    }

    private bool IsSameActiveProfile(int userId, int runId)
    {
        return RefreshActiveProfile() && currentUserId == userId && currentRunId == runId &&
               databaseManager.IsCurrentProfileRun(userId, runId);
    }

    private static string GetPlayerAction(int outcome)
    {
        switch (outcome)
        {
            case BlockNumberOutcome:
                return "block-number";
            case DoNotBlockOutcome:
                return "do-not-block";
            case GiveCodeOutcome:
                return "give-code";
            default:
                return string.Empty;
        }
    }

    private static int GetOutcomeForPlayerAction(string playerAction)
    {
        if (string.Equals(playerAction, "block-number", StringComparison.Ordinal)) return BlockNumberOutcome;
        if (string.Equals(playerAction, "do-not-block", StringComparison.Ordinal)) return DoNotBlockOutcome;
        if (string.Equals(playerAction, "give-code", StringComparison.Ordinal)) return GiveCodeOutcome;
        return NoOutcome;
    }

    private static bool IsValidOutcome(int outcome)
    {
        return outcome >= BlockNumberOutcome && outcome <= GiveCodeOutcome;
    }

    private static string NormalizeId(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }

    private void HideAllDialogs()
    {
        if (inspectDialog != null) inspectDialog.SetActive(false);
        if (detailsDialog != null) detailsDialog.SetActive(false);
        if (correctDialog != null) correctDialog.SetActive(false);
        if (wrongOtpDialog != null) wrongOtpDialog.SetActive(false);
        if (wrongNotBlockDialog != null) wrongNotBlockDialog.SetActive(false);
        if (dialogRoot != null) dialogRoot.SetActive(false);
    }

    private void SetContinueButtonsInteractable(bool interactable)
    {
        if (correctContinueButton != null) correctContinueButton.interactable = interactable;
        if (wrongOtpContinueButton != null) wrongOtpContinueButton.interactable = interactable;
        if (wrongNotBlockContinueButton != null) wrongNotBlockContinueButton.interactable = interactable;
    }

    private void StopActiveRoutines()
    {
        CancelNarrationMusicDucking();
        if (phoneCallNarrationAudioSource != null)
        {
            phoneCallNarrationAudioSource.Stop();
        }

        if (phoneCallStartRoutine != null)
        {
            StopCoroutine(phoneCallStartRoutine);
            phoneCallStartRoutine = null;
        }

        if (repeatedCallRoutine != null)
        {
            StopCoroutine(repeatedCallRoutine);
            repeatedCallRoutine = null;
        }

        if (wrongOtpRoutine != null)
        {
            StopCoroutine(wrongOtpRoutine);
            wrongOtpRoutine = null;
        }

        if (checklistFinalReviewRoutine != null)
        {
            StopCoroutine(checklistFinalReviewRoutine);
            checklistFinalReviewRoutine = null;
        }
    }

    private static void AddButtonListener(Button button, UnityEngine.Events.UnityAction listener)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveListener(listener);
        button.onClick.AddListener(listener);
    }

    private static void RemoveButtonListener(Button button, UnityEngine.Events.UnityAction listener)
    {
        if (button != null)
        {
            button.onClick.RemoveListener(listener);
        }
    }

    private static RectTransform FindRectTransform(Transform root, string relativePath)
    {
        Transform target = root == null ? null : root.Find(relativePath);
        return target == null ? null : target.GetComponent<RectTransform>();
    }

    private static Button FindButton(Transform root, string relativePath)
    {
        Transform target = root == null ? null : root.Find(relativePath);
        return target == null ? null : target.GetComponent<Button>();
    }

    private static GameObject FindGameObject(Transform root, string relativePath)
    {
        Transform target = root == null ? null : root.Find(relativePath);
        return target == null ? null : target.gameObject;
    }
}

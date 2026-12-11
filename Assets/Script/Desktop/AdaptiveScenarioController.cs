using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runs the single-email Report/Verify awareness flow and commits its one staged action.
/// </summary>
public sealed class AdaptiveScenarioController : MonoBehaviour
{
    private const int CorrectActionScore = 10;
    private const int RiskyActionScore = 0;
    private const string ScenarioId = "email-scenario";
    private const string ScenarioObjectiveId = "email-task-started";
    private const string ScenarioMessageId = "account-verification-email";
    private const string CompletionCheckpointId = ScenarioId;
    private const string PreviousScenarioObjectiveId = "email-threat-detection";
    private const string LegacyScenarioObjectiveId = "message-safety-mission";
    private const string PreviousScenarioId = "email-security";
    private const string LegacyScenarioId = "message-safety-001";
    private const float ScenarioProgressPercent = 25f;

    private GameObject emailEmpty;
    private GameObject emailHome;
    private GameObject inboxRoot;
    private GameObject inboxRow;
    private GameObject inboxSummaryContent;
    private GameObject inboxContent;
    private GameObject emailDialogRoot;
    private GameObject inspectDialog;
    private GameObject reportDialog;
    private GameObject correctDialog;
    private GameObject browserHome;
    private GameObject browserEmpty;
    private GameObject browserLoginPanel;
    private GameObject browserWrongDialog;
    private GameObject emailRedBullet;
    private GameObject inboxRedBullet;

    private Button inboxRowButton;
    private Button verifyButton;
    private Button inspectButton;
    private Button inspectCloseButton;
    private Button reportOpenButton;
    private Button reportSubmitButton;
    private Button reportCancelButton;
    private Button reportCloseButton;
    private Button correctContinueButton;
    private Button signButton;
    private Button browserContinueButton;
    private DesktopApplicationsController desktopApplicationsController;
    private ObjectivesNotificationController objectivesNotificationController;
    private SaveStatusToastController saveStatusToast;
    private ScenarioHintController scenarioHintController;
    private DecisionFeedbackAudioController decisionFeedbackAudioController;

    private string currentMessageId;
    private string pendingPlayerAction;
    private bool pendingActionIsCorrect;
    private int pendingResponseTimeMs;
    private int pendingScoreDelta;

    private bool referencesValid;
    private bool uiListenersSubscribed;
    private bool objectiveEventSubscribed;
    private bool scenarioRunning;
    private bool isCompletionSavePending;
    private bool isCompletionCommitted;
    private bool hasStagedOutcome;
    private bool currentActionWasReport;
    private bool emailContinueRequested;
    private bool browserContinueRequested;
    private bool scenarioEmailAvailable;
    private int scenarioEmailUserId;
    private int currentUserId;
    private int currentRunId;
    private float selectedMessageStartedAt;

    /// <summary>Gets whether the available Email scenario Home view is currently visible.</summary>
    public bool IsScenarioEmailHomeViewActive => referencesValid &&
        scenarioEmailAvailable && emailHome != null && emailHome.activeInHierarchy;

    private void Awake()
    {
        referencesValid = InitializeReferences();
        if (!referencesValid)
        {
            enabled = false;
            return;
        }

        SetInitialUiState();
    }

    private void OnEnable()
    {
        if (!referencesValid)
        {
            return;
        }

        BindUiEvents();
        SubscribeToObjectiveEvents();
    }

    private void OnDisable()
    {
        UnsubscribeFromObjectiveEvents();
        UnbindUiEvents();
    }

    private bool InitializeReferences()
    {
        Transform canvasTransform = GetComponentInParent<Canvas>()?.transform;
        if (canvasTransform == null)
        {
            canvasTransform = transform.root;
        }

        Transform emailEmptyTransform = canvasTransform.Find("Software/Email/Empty");
        Transform emailHomeTransform = canvasTransform.Find("Software/Email/Home");
        Transform inboxRootTransform = emailHomeTransform == null ? null : emailHomeTransform.Find("Inbox");
        Transform inboxRowTransform = inboxRootTransform == null ? null : inboxRootTransform.Find("CampusEmail");
        Transform rowContentTransform = inboxRowTransform == null ? null : inboxRowTransform.Find("Content");
        Transform rowRedBulletTransform = rowContentTransform == null ? null : rowContentTransform.Find("RedBullet");
        Transform messageTransform = inboxRowTransform == null ? null : inboxRowTransform.Find("Message");
        Transform emailDialogRootTransform = inboxRowTransform == null ? null : inboxRowTransform.Find("Dialog");
        Transform inspectDialogTransform = emailDialogRootTransform == null ? null : emailDialogRootTransform.Find("Inspect");
        Transform reportDialogTransform = emailDialogRootTransform == null ? null : emailDialogRootTransform.Find("Report");
        Transform correctDialogTransform = emailDialogRootTransform == null ? null : emailDialogRootTransform.Find("Correct");

        Transform browserHomeTransform = canvasTransform.Find("Software/Browser/Home");
        Transform browserEmptyTransform = canvasTransform.Find("Software/Browser/Empty");
        Transform browserBackgroundTransform = browserHomeTransform == null ? null : browserHomeTransform.Find("Background");
        Transform loginPanelTransform = browserBackgroundTransform == null ? null : browserBackgroundTransform.Find("LoginPanel");
        Transform browserWrongDialogTransform = browserHomeTransform == null ? null : browserHomeTransform.Find("Dialog/Wrong");
        Transform emailBulletTransform = canvasTransform.Find("Icons/Email/EmailButton/RedBullet");

        emailEmpty = emailEmptyTransform == null ? null : emailEmptyTransform.gameObject;
        emailHome = emailHomeTransform == null ? null : emailHomeTransform.gameObject;
        inboxRoot = inboxRootTransform == null ? null : inboxRootTransform.gameObject;
        inboxRow = inboxRowTransform == null ? null : inboxRowTransform.gameObject;
        inboxSummaryContent = rowContentTransform == null ? null : rowContentTransform.gameObject;
        inboxContent = messageTransform == null ? null : messageTransform.gameObject;
        emailDialogRoot = emailDialogRootTransform == null ? null : emailDialogRootTransform.gameObject;
        inspectDialog = inspectDialogTransform == null ? null : inspectDialogTransform.gameObject;
        reportDialog = reportDialogTransform == null ? null : reportDialogTransform.gameObject;
        correctDialog = correctDialogTransform == null ? null : correctDialogTransform.gameObject;
        browserHome = browserHomeTransform == null ? null : browserHomeTransform.gameObject;
        browserEmpty = browserEmptyTransform == null ? null : browserEmptyTransform.gameObject;
        browserLoginPanel = loginPanelTransform == null ? null : loginPanelTransform.gameObject;
        browserWrongDialog = browserWrongDialogTransform == null ? null : browserWrongDialogTransform.gameObject;
        emailRedBullet = emailBulletTransform == null ? null : emailBulletTransform.gameObject;
        inboxRedBullet = rowRedBulletTransform == null ? null : rowRedBulletTransform.gameObject;

        inboxRowButton = rowContentTransform == null ? null : rowContentTransform.GetComponent<Button>();
        verifyButton = FindButton(messageTransform, "Verify");
        inspectButton = FindButton(messageTransform, "Inspect");
        reportOpenButton = FindButton(messageTransform, "Report");
        inspectCloseButton = FindButton(inspectDialogTransform, "CloseButton");
        reportSubmitButton = FindButton(reportDialogTransform, "Background/ReportButton");
        reportCancelButton = FindButton(reportDialogTransform, "Background/CancelButton");
        reportCloseButton = FindButton(reportDialogTransform, "CloseButton");
        correctContinueButton = FindButton(correctDialogTransform, "Background/ContinueButton");
        signButton = FindButton(loginPanelTransform, "SignButton");
        browserContinueButton = FindButton(browserWrongDialogTransform, "Background/ContinueButton");

        desktopApplicationsController = canvasTransform.GetComponent<DesktopApplicationsController>();
        objectivesNotificationController = FindAnyObjectByType<ObjectivesNotificationController>();
        saveStatusToast = canvasTransform.GetComponent<SaveStatusToastController>();
        Transform soundHintTransform = canvasTransform.Find("Taskbar/Sound");
        scenarioHintController = soundHintTransform == null
            ? null
            : soundHintTransform.GetComponent<ScenarioHintController>();
        decisionFeedbackAudioController = canvasTransform.GetComponent<DecisionFeedbackAudioController>();

        if (emailEmpty == null || emailHome == null || inboxRoot == null || inboxRow == null ||
            inboxSummaryContent == null || inboxContent == null ||
            emailDialogRoot == null || inspectDialog == null || reportDialog == null || correctDialog == null ||
            browserHome == null || browserEmpty == null || browserLoginPanel == null || browserWrongDialog == null ||
            inboxRowButton == null || verifyButton == null || inspectButton == null || inspectCloseButton == null ||
            reportOpenButton == null || reportSubmitButton == null || reportCancelButton == null || reportCloseButton == null ||
            correctContinueButton == null || signButton == null || browserContinueButton == null ||
            desktopApplicationsController == null || saveStatusToast == null)
        {
            Debug.LogError("AdaptiveScenarioController is missing one or more required Report/Verify scene references.", this);
            return false;
        }

        if (inboxRedBullet == null)
        {
            Debug.LogWarning(
                "Email inbox preview has no red-bullet indicator at " +
                "/Canvas/Software/Email/Home/Inbox/CampusEmail/Content/RedBullet.",
                this
            );
        }


        return true;
    }

    private void BindUiEvents()
    {
        if (uiListenersSubscribed)
        {
            return;
        }

        inboxRowButton.onClick.AddListener(OnInboxRowClicked);
        verifyButton.onClick.AddListener(OnVerifyClicked);
        inspectButton.onClick.AddListener(OnInspectClicked);
        inspectCloseButton.onClick.AddListener(OnInspectCloseClicked);
        reportOpenButton.onClick.AddListener(OnReportOpenClicked);
        reportSubmitButton.onClick.AddListener(OnReportSubmitClicked);
        reportCancelButton.onClick.AddListener(OnReportCancelClicked);
        reportCloseButton.onClick.AddListener(OnReportCancelClicked);
        correctContinueButton.onClick.AddListener(OnSuccessContinueClicked);
        signButton.onClick.AddListener(OnSignClicked);
        browserContinueButton.onClick.AddListener(OnBrowserContinueClicked);
        uiListenersSubscribed = true;
    }

    private void UnbindUiEvents()
    {
        if (!uiListenersSubscribed)
        {
            return;
        }

        inboxRowButton.onClick.RemoveListener(OnInboxRowClicked);
        verifyButton.onClick.RemoveListener(OnVerifyClicked);
        inspectButton.onClick.RemoveListener(OnInspectClicked);
        inspectCloseButton.onClick.RemoveListener(OnInspectCloseClicked);
        reportOpenButton.onClick.RemoveListener(OnReportOpenClicked);
        reportSubmitButton.onClick.RemoveListener(OnReportSubmitClicked);
        reportCancelButton.onClick.RemoveListener(OnReportCancelClicked);
        reportCloseButton.onClick.RemoveListener(OnReportCancelClicked);
        correctContinueButton.onClick.RemoveListener(OnSuccessContinueClicked);
        signButton.onClick.RemoveListener(OnSignClicked);
        browserContinueButton.onClick.RemoveListener(OnBrowserContinueClicked);
        uiListenersSubscribed = false;
    }

    private void SubscribeToObjectiveEvents()
    {
        if (objectiveEventSubscribed)
        {
            return;
        }

        objectivesNotificationController = FindAnyObjectByType<ObjectivesNotificationController>();
        if (objectivesNotificationController == null)
        {
            return;
        }

        objectivesNotificationController.ObjectivePresentedWithId -= OnObjectivePresentedWithId;
        objectivesNotificationController.ObjectivePresentedWithId += OnObjectivePresentedWithId;
        objectiveEventSubscribed = true;
    }

    private void UnsubscribeFromObjectiveEvents()
    {
        if (!objectiveEventSubscribed || objectivesNotificationController == null)
        {
            return;
        }

        objectivesNotificationController.ObjectivePresentedWithId -= OnObjectivePresentedWithId;
        objectiveEventSubscribed = false;
    }

    private void OnObjectivePresentedWithId(string objectiveId)
    {
        if (!AreScenarioObjectiveIdsEquivalent(objectiveId, ScenarioObjectiveId))
        {
            return;
        }

        scenarioEmailAvailable = true;
        DatabaseManager databaseManager = DatabaseManager.Instance;
        scenarioEmailUserId = databaseManager == null ? 0 : databaseManager.CurrentUserId;
        SetEmailHomeState();
        RefreshEmailReadIndicator();
    }

    private static bool AreScenarioObjectiveIdsEquivalent(string firstId, string secondId)
    {
        string normalizedFirstId = NormalizeScenarioObjectiveId(firstId);
        string normalizedSecondId = NormalizeScenarioObjectiveId(secondId);
        return string.Equals(normalizedFirstId, normalizedSecondId, StringComparison.Ordinal);
    }

    private static string NormalizeScenarioObjectiveId(string objectiveId)
    {
        string normalizedId = string.IsNullOrWhiteSpace(objectiveId) ? string.Empty : objectiveId.Trim();
        return string.Equals(normalizedId, PreviousScenarioObjectiveId, StringComparison.Ordinal) ||
               string.Equals(normalizedId, LegacyScenarioObjectiveId, StringComparison.Ordinal)
            ? ScenarioObjectiveId
            : normalizedId;
    }

    /// <summary>Checks whether the active profile completed the current or a supported legacy Email scenario.</summary>
    /// <param name="databaseManager">The ready database manager for the active profile.</param>
    /// <param name="userId">The profile ID to check.</param>
    /// <returns>True when the profile completed the current or a supported legacy scenario.</returns>
    public bool HasCompletedCurrentOrLegacyScenario(DatabaseManager databaseManager, int userId)
    {
        if (databaseManager.HasCompletedScenario(userId, ScenarioId) ||
            databaseManager.HasCompletedScenario(userId, PreviousScenarioId) ||
            databaseManager.HasCompletedScenario(userId, LegacyScenarioId))
        {
            return true;
        }

        return false;
    }

    /// <summary>Retained for compatibility; opening Email no longer consumes its task objective.</summary>
    public void ConsumeEmailTaskStartedNotification()
    {
    }


    /// <summary>Opens the Email view available to the active profile and resumes its single-message flow.</summary>
    public void HandleEmailWindowOpened(bool isBrowserVerificationActive)
    {
        if (!referencesValid)
        {
            return;
        }

        UpdateScenarioEmailAvailability();
        RefreshEmailReadIndicator();
        if (!isBrowserVerificationActive)
        {
            bool isScenarioCompleted =
                TryGetCurrentDatabase(out DatabaseManager databaseManager) &&
                HasCompletedCurrentOrLegacyScenario(databaseManager, databaseManager.CurrentUserId);

            if (scenarioEmailAvailable && !isScenarioCompleted)
            {
                SetEmailHomeState();
            }
            else
            {
                SetEmailEmptyState();
            }
        }

        RefreshScenarioState();
        if (hasStagedOutcome && !isCompletionCommitted)
        {
            if (isCompletionSavePending)
            {
                if (currentActionWasReport)
                {
                    ShowCorrectDecisionFeedback();
                    correctContinueButton.interactable = false;
                }
                else
                {
                    ShowWrongDecisionFeedback();
                    browserContinueButton.interactable = false;
                }
            }
            else
            {
                SetRetrySurface();
            }
        }
    }

    /// <summary>Restores the Email inbox after another desktop app routes back to Email.</summary>
    public void HandleReturnFromSimulatedBrowser()
    {
        HandleEmailWindowOpened(isBrowserVerificationActive: true);
    }

    private void SetInitialUiState()
    {
        emailEmpty.SetActive(true);
        emailHome.SetActive(false);
        inboxRoot.SetActive(true);
        inboxRow.SetActive(true);
        inboxSummaryContent.SetActive(true);
        inboxContent.SetActive(false);
        emailDialogRoot.SetActive(false);
        inspectDialog.SetActive(false);
        reportDialog.SetActive(false);
        correctDialog.SetActive(false);
        browserLoginPanel.SetActive(true);
        browserWrongDialog.SetActive(false);
        browserContinueButton.interactable = false;
        correctContinueButton.interactable = false;
    }

    private void SetEmailHomeState()
    {
        emailEmpty.SetActive(false);
        emailHome.SetActive(true);
        inboxRoot.SetActive(true);
        inboxRow.SetActive(true);
        inboxSummaryContent.SetActive(true);
        inboxContent.SetActive(false);
        emailDialogRoot.SetActive(false);
        inspectDialog.SetActive(false);
        reportDialog.SetActive(false);
        correctDialog.SetActive(false);
    }

    private void SetEmailEmptyState()
    {
        emailEmpty.SetActive(true);
        emailHome.SetActive(false);
        inboxRoot.SetActive(true);
        inboxRow.SetActive(true);
        inboxSummaryContent.SetActive(true);
        inboxContent.SetActive(false);
        emailDialogRoot.SetActive(false);
        inspectDialog.SetActive(false);
        reportDialog.SetActive(false);
        correctDialog.SetActive(false);
    }

    private void SetEmailMessageState()
    {
        inboxSummaryContent.SetActive(true);
        inboxContent.SetActive(true);
        emailDialogRoot.SetActive(false);
        inspectDialog.SetActive(false);
        reportDialog.SetActive(false);
        correctDialog.SetActive(false);
    }

    private void SetEmailDialogState(GameObject activeDialog)
    {
        inboxSummaryContent.SetActive(true);
        inboxContent.SetActive(true);
        emailDialogRoot.SetActive(true);
        inspectDialog.SetActive(activeDialog == inspectDialog);
        reportDialog.SetActive(activeDialog == reportDialog);
        correctDialog.SetActive(activeDialog == correctDialog);
    }

    private void UpdateScenarioEmailAvailability()
    {
        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return;
        }

        if (scenarioEmailUserId != databaseManager.CurrentUserId)
        {
            scenarioEmailUserId = databaseManager.CurrentUserId;
            scenarioEmailAvailable = databaseManager.HasObjectiveNotificationBeenAnnounced(
                databaseManager.CurrentUserId, ScenarioObjectiveId);
        }
        else if (!scenarioEmailAvailable)
        {
            scenarioEmailAvailable = databaseManager.HasObjectiveNotificationBeenAnnounced(
                databaseManager.CurrentUserId, ScenarioObjectiveId);
        }

        RefreshEmailReadIndicator(databaseManager);
    }

    private void RefreshEmailReadIndicator()
    {
        if (TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            RefreshEmailReadIndicator(databaseManager);
            return;
        }

        SetEmailUnreadIndicatorsVisible(false);
    }

    private void RefreshEmailReadIndicator(DatabaseManager databaseManager)
    {
        if (databaseManager == null || !databaseManager.IsDatabaseReady ||
            databaseManager.CurrentUserId <= 0)
        {
            SetEmailUnreadIndicatorsVisible(false);
            return;
        }

        bool scenarioCompleted = HasCompletedCurrentOrLegacyScenario(
            databaseManager, databaseManager.CurrentUserId);
        bool emailRead = databaseManager.HasReadScenarioEmail(
            databaseManager.CurrentUserId, ScenarioId);
        bool isUnread = scenarioEmailAvailable && !emailRead && !scenarioCompleted;
        SetEmailUnreadIndicatorsVisible(isUnread);
    }

    private void SetEmailUnreadIndicatorsVisible(bool isVisible)
    {
        if (emailRedBullet != null)
        {
            emailRedBullet.SetActive(isVisible);
        }

        if (inboxRedBullet != null)
        {
            inboxRedBullet.SetActive(isVisible);
        }
    }

    private void MarkCurrentScenarioEmailRead(DatabaseManager databaseManager)
    {
        if (databaseManager == null || !databaseManager.IsDatabaseReady ||
            databaseManager.CurrentUserId <= 0)
        {
            return;
        }

        bool emailRead = databaseManager.HasReadScenarioEmail(
            databaseManager.CurrentUserId, ScenarioId);
        if (!emailRead)
        {
            databaseManager.MarkScenarioEmailRead(
                databaseManager.CurrentUserId, ScenarioId);
            emailRead = databaseManager.HasReadScenarioEmail(
                databaseManager.CurrentUserId, ScenarioId);
        }

        RefreshEmailReadIndicator(databaseManager);

        if (!emailRead)
        {
            Debug.LogWarning("Email read state could not be saved; the unread indicator will remain visible.", this);
        }
    }

    private void RefreshScenarioState()
    {
        if (!referencesValid)
        {
            return;
        }

        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager) || databaseManager.CurrentRunId <= 0)
        {
            return;
        }

        if (scenarioRunning && !databaseManager.IsCurrentProfileRun(currentUserId, currentRunId))
        {
            if (hasStagedOutcome)
            {
                return;
            }

            ResetScenarioState();
        }

        currentUserId = databaseManager.CurrentUserId;
        currentRunId = databaseManager.CurrentRunId;

        if (HasCompletedCurrentOrLegacyScenario(databaseManager, currentUserId))
        {
            scenarioRunning = false;
            SetEmailUnreadIndicatorsVisible(false);
            return;
        }

        if (!databaseManager.HasObjectiveNotificationBeenAnnounced(currentUserId, ScenarioObjectiveId))
        {
            return;
        }

        if (scenarioRunning)
        {
            return;
        }

        BeginScenario();
    }

    private void BeginScenario()
    {
        currentMessageId = ScenarioMessageId;

        pendingPlayerAction = string.Empty;
        pendingActionIsCorrect = false;
        pendingResponseTimeMs = 0;
        pendingScoreDelta = 0;
        hasStagedOutcome = false;
        isCompletionCommitted = false;
        currentActionWasReport = false;
        emailContinueRequested = false;
        browserContinueRequested = false;
        scenarioRunning = true;
        selectedMessageStartedAt = Time.unscaledTime;
        SetActionButtonsEnabled(true);
    }


    private void OnInboxRowClicked()
    {
        UpdateScenarioEmailAvailability();
        if (!scenarioEmailAvailable)
        {
            RefreshScenarioState();
            return;
        }

        if (TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            MarkCurrentScenarioEmailRead(databaseManager);
        }

        RefreshScenarioState();
        if (hasStagedOutcome)
        {
            if (currentActionWasReport)
            {
                ShowCorrectDecisionFeedback();
                correctContinueButton.interactable = !isCompletionSavePending;
            }
            else
            {
                OnVerifyClicked();
            }

            return;
        }

        if (!CanHandleCurrentEmail())
        {
            return;
        }

        SetEmailMessageState();
        SetActionButtonsEnabled(!isCompletionSavePending);
    }

    private void OnInspectClicked()
    {
        if (!CanHandleCurrentEmail() || hasStagedOutcome)
        {
            return;
        }

        SetEmailDialogState(inspectDialog);
    }

    private void OnInspectCloseClicked()
    {
        SetEmailMessageState();
    }

    private void OnReportOpenClicked()
    {
        if (hasStagedOutcome && currentActionWasReport)
        {
            ShowCorrectDecisionFeedback();
            correctContinueButton.interactable = !isCompletionSavePending;
            return;
        }

        if (!CanHandleCurrentEmail())
        {
            return;
        }

        SetEmailDialogState(reportDialog);
        reportSubmitButton.interactable = !isCompletionSavePending;
    }

    private void OnReportSubmitClicked()
    {
        if (hasStagedOutcome || !CanHandleCurrentEmail())
        {
            return;
        }

        StageAction("report", true, CorrectActionScore);
        if (!hasStagedOutcome)
        {
            return;
        }

        ShowCorrectDecisionFeedback();
        correctContinueButton.interactable = true;
    }

    private void OnReportCancelClicked()
    {
        if (hasStagedOutcome || isCompletionSavePending)
        {
            return;
        }

        SetEmailMessageState();
    }

    private void OnVerifyClicked()
    {
        if (hasStagedOutcome && currentActionWasReport)
        {
            return;
        }

        if (!hasStagedOutcome && !CanHandleCurrentEmail())
        {
            return;
        }

        desktopApplicationsController.OpenBrowserForVerification();
        if (hasStagedOutcome)
        {
            ShowWrongDecisionFeedback();
            browserContinueButton.interactable = !isCompletionSavePending;
        }

        signButton.interactable = !hasStagedOutcome && !isCompletionSavePending;
    }

    private void OnSignClicked()
    {
        if (hasStagedOutcome || !CanHandleCurrentEmail())
        {
            return;
        }

        StageAction("verify", false, RiskyActionScore);
        if (!hasStagedOutcome || currentActionWasReport)
        {
            return;
        }

        ShowWrongDecisionFeedback();
        signButton.interactable = false;
        browserContinueButton.interactable = true;
    }

    private void OnBrowserContinueClicked()
    {
        if (currentActionWasReport || (!hasStagedOutcome && !isCompletionCommitted))
        {
            return;
        }

        if (isCompletionCommitted)
        {
            FinishBrowserCompletion();
            return;
        }

        if (isCompletionSavePending)
        {
            return;
        }

        browserContinueRequested = true;
        browserContinueButton.interactable = false;
        TryCommitPendingOutcome();
    }

    private void OnSuccessContinueClicked()
    {
        if (!currentActionWasReport || (!hasStagedOutcome && !isCompletionCommitted))
        {
            return;
        }

        if (!isCompletionCommitted)
        {
            if (isCompletionSavePending)
            {
                return;
            }

            emailContinueRequested = true;
            correctContinueButton.interactable = false;
            TryCommitPendingOutcome();
            return;
        }

        FinishEmailCompletion();
    }

    private void FinishEmailCompletion()
    {
        if (!isCompletionCommitted)
        {
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.MarkEmailScenarioFeedbackDismissed(currentUserId))
        {
            Debug.LogWarning("The Email scenario feedback dismissal could not be saved.", this);
            return;
        }

        emailContinueRequested = false;
        desktopApplicationsController.CompleteBrowserVerification();
        SetEmailEmptyState();
        desktopApplicationsController.CloseOpenSoftwareWindows();
        RefreshScenarioState();
        objectivesNotificationController?.PresentScenarioCompletionNotification();
    }

    private void FinishBrowserCompletion()
    {
        if (!isCompletionCommitted)
        {
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.MarkEmailScenarioFeedbackDismissed(currentUserId))
        {
            Debug.LogWarning("The Email scenario feedback dismissal could not be saved.", this);
            return;
        }

        browserContinueRequested = false;
        desktopApplicationsController.CompleteBrowserVerification();
        SetEmailHomeState();
        desktopApplicationsController.CloseOpenSoftwareWindows();
        RefreshScenarioState();
        objectivesNotificationController?.PresentScenarioCompletionNotification();
    }

    private void StageAction(string actionId, bool isCorrect, int scoreDelta)
    {
        if (string.IsNullOrWhiteSpace(currentMessageId) || hasStagedOutcome || !TryGetValidRun())
        {
            return;
        }

        pendingResponseTimeMs = Mathf.Max(
            0,
            Mathf.RoundToInt((Time.unscaledTime - selectedMessageStartedAt) * 1000f));
        pendingPlayerAction = actionId;
        pendingActionIsCorrect = isCorrect;
        pendingScoreDelta = scoreDelta;
        hasStagedOutcome = true;
        currentActionWasReport = string.Equals(actionId, "report", StringComparison.Ordinal);
        SetActionButtonsEnabled(false);
    }

    private void TryCommitPendingOutcome()
    {
        if (!hasStagedOutcome || isCompletionSavePending || isCompletionCommitted)
        {
            return;
        }

        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager) ||
            !databaseManager.IsCurrentProfileRun(currentUserId, currentRunId) || currentRunId <= 0)
        {
            SetRetrySurface();
            return;
        }

        isCompletionSavePending = true;
        reportSubmitButton.interactable = false;
        signButton.interactable = false;
        correctContinueButton.interactable = false;
        browserContinueButton.interactable = false;
        int committingUserId = currentUserId;
        int committingRunId = currentRunId;
        string committingPlayerAction = pendingPlayerAction;
        bool committingIsCorrect = pendingActionIsCorrect;
        int committingResponseTimeMs = pendingResponseTimeMs;
        int committingScoreDelta = pendingScoreDelta;
        saveStatusToast.RunScenarioSave(
            () => databaseManager.CommitScenarioObjectiveCompletion(
                committingUserId,
                committingRunId,
                ScenarioId,
                committingPlayerAction,
                committingIsCorrect,
                committingResponseTimeMs / 1000d,
                committingScoreDelta,
                CompletionCheckpointId,
                ScenarioProgressPercent),
            committed => OnScenarioCompletionSaveFinished(committed, committingIsCorrect));
    }

    private void OnScenarioCompletionSaveFinished(bool committed, bool committingIsCorrect)
    {
        isCompletionSavePending = false;
        if (!committed)
        {
            emailContinueRequested = false;
            browserContinueRequested = false;
            SetRetrySurface(playAudioFeedback: false);
            return;
        }

        if (!committingIsCorrect)
        {
            scenarioHintController?.AwardHintForIncorrectScenario(ScenarioId);
        }

        pendingPlayerAction = string.Empty;
        pendingActionIsCorrect = false;
        pendingResponseTimeMs = 0;
        pendingScoreDelta = 0;
        hasStagedOutcome = false;
        isCompletionCommitted = true;
        scenarioRunning = false;
        SetEmailUnreadIndicatorsVisible(false);

        reportDialog.SetActive(false);
        correctContinueButton.interactable = true;
        browserContinueButton.interactable = true;

        if (currentActionWasReport && emailContinueRequested)
        {
            FinishEmailCompletion();
        }
        else if (!currentActionWasReport && browserContinueRequested)
        {
            FinishBrowserCompletion();
        }
    }

    private void SetRetrySurface(bool playAudioFeedback = true)
    {
        isCompletionSavePending = false;
        emailContinueRequested = false;
        browserContinueRequested = false;
        if (currentActionWasReport)
        {
            if (playAudioFeedback)
            {
                ShowCorrectDecisionFeedback();
            }
            else
            {
                SetEmailDialogState(correctDialog);
            }

            correctContinueButton.interactable = true;
        }
        else
        {
            if (playAudioFeedback)
            {
                ShowWrongDecisionFeedback();
            }
            else
            {
                desktopApplicationsController.ShowBrowserVerificationDialog();
            }

            browserContinueButton.interactable = true;
            signButton.interactable = false;
        }
    }

    private void ShowCorrectDecisionFeedback()
    {
        SetEmailDialogState(correctDialog);
        PlayDecisionFeedback("report", isCorrect: true);
    }

    private void ShowWrongDecisionFeedback()
    {
        desktopApplicationsController.ShowBrowserVerificationDialog();
        PlayDecisionFeedback("verify", isCorrect: false);
    }

    private void PlayDecisionFeedback(string actionId, bool isCorrect)
    {
        if (!TryGetValidRun())
        {
            return;
        }

        if (decisionFeedbackAudioController == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            Canvas rootCanvas = canvas == null ? null : canvas.rootCanvas;
            Transform canvasTransform = rootCanvas == null ? (canvas == null ? null : canvas.transform) : rootCanvas.transform;
            decisionFeedbackAudioController = canvasTransform == null
                ? null
                : canvasTransform.GetComponent<DecisionFeedbackAudioController>();
        }

        if (decisionFeedbackAudioController == null)
        {
            return;
        }

        string decisionKey = $"profile:{currentUserId}:run:{currentRunId}:scenario:{ScenarioId}:action:{actionId}";
        decisionFeedbackAudioController.PlayDecisionFeedback(decisionKey, isCorrect);
    }

    /// <summary>Retries the already-staged action without collecting or retaining any additional input.</summary>
    public void RetryPendingCompletion()
    {
        TryCommitPendingOutcome();
    }

    private bool CanHandleCurrentEmail()
    {
        return scenarioRunning && !isCompletionSavePending && !isCompletionCommitted &&
               !hasStagedOutcome && !string.IsNullOrWhiteSpace(currentMessageId) && TryGetValidRun();
    }

    private bool TryGetValidRun()
    {
        return TryGetCurrentDatabase(out DatabaseManager databaseManager) &&
               databaseManager.IsCurrentProfileRun(currentUserId, currentRunId) &&
               currentUserId > 0 && currentRunId > 0;
    }

    private void SetActionButtonsEnabled(bool isEnabled)
    {
        if (verifyButton != null)
        {
            verifyButton.interactable = isEnabled;
        }

        if (inspectButton != null)
        {
            inspectButton.interactable = isEnabled;
        }

        if (reportOpenButton != null)
        {
            reportOpenButton.interactable = isEnabled || (hasStagedOutcome && currentActionWasReport);
        }
    }



    private void ResetScenarioState()
    {
        scenarioRunning = false;
        isCompletionCommitted = false;
        hasStagedOutcome = false;
        currentActionWasReport = false;
        emailContinueRequested = false;
        browserContinueRequested = false;
        isCompletionSavePending = false;
        currentUserId = 0;
        currentRunId = 0;
        currentMessageId = string.Empty;
        pendingPlayerAction = string.Empty;
        pendingActionIsCorrect = false;
        pendingResponseTimeMs = 0;
        pendingScoreDelta = 0;
    }

    private static Button FindButton(Transform root, string childName)
    {
        Transform target = root == null ? null : root.Find(childName);
        return target == null ? null : target.GetComponent<Button>();
    }

    private static bool TryGetCurrentDatabase(out DatabaseManager databaseManager)
    {
        databaseManager = DatabaseManager.Instance;
        return databaseManager != null && databaseManager.IsDatabaseReady && databaseManager.CurrentUserId > 0;
    }
}

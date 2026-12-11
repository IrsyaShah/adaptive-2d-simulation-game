using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls the Message scenario, its profile-scoped state, and terminal decisions.
/// </summary>
public sealed class MessageScenarioController : MonoBehaviour
{
    private const string MessageTaskStartedObjectiveId = "message-task-started";
    private const string MessageScenarioId = "2";
    private const string MessageScenarioCheckpointId = "message-scenario";
    private const int CorrectDecisionScore = 10;
    private const float ScenarioProgressPercent = 50f;
    private const int MessageDeleteOutcome = 1;
    private const int ThisPcOpenOutcome = 2;
    private const int ThisPcDeleteOutcome = 3;

    private Button workMessageButton;
    private Button inspectButton;
    private Button inspectCloseButton;
    private Button deleteRequestButton;
    private Button confirmCancelButton;
    private Button confirmDeleteButton;
    private Button downloadButton;
    private Button correctContinueButton;
    private GameObject messageAppRedBullet;
    private GameObject messageAppWindow;
    private GameObject messageEmptyView;
    private GameObject messageHomeView;
    private GameObject workMessageRow;
    private GameObject workMessageSummary;
    private GameObject workMessageRedBullet;
    private GameObject workMessageDetail;
    private GameObject workMessageDialogRoot;
    private GameObject inspectDialog;
    private GameObject confirmDialog;
    private GameObject correctDialog;
    private ObjectivesNotificationController objectivesNotificationController;
    private ThisPCScenarioController thisPCScenarioController;
    private DesktopApplicationsController desktopApplicationsController;
    private SaveStatusToastController saveStatusToastController;
    private ScenarioHintController scenarioHintController;
    private DecisionFeedbackAudioController decisionFeedbackAudioController;
    private DatabaseManager databaseManager;
    private bool referencesValid;
    private bool objectiveEventSubscribed;
    private bool isScenarioCommitInProgress;
    private int currentUserId;
    private int currentRunId;
    private Action<bool> decisionSaveCallback;
    private bool isMessageTaskAvailable;
    private bool isWorkMessageRead;
    private bool isMessageTaskStartedNotificationPresentedThisSession;

    /// <summary>Gets whether the available Message scenario Home view is currently visible.</summary>
    public bool IsScenarioHomeViewActive => referencesValid &&
        isMessageTaskAvailable && messageHomeView != null && messageHomeView.activeInHierarchy;

    /// <summary>Raised after the Message result has been committed and its feedback dismissed.</summary>
    public event Action ScenarioFeedbackDismissed;

    private void Awake()
    {
        referencesValid = InitializeReferences();
        if (!referencesValid)
        {
            enabled = false;
            return;
        }

        downloadButton.interactable = true;
        SetTaskBadgesVisible(false);
        SetMessageAppView(false);
        SetWorkMessageDetailVisible(false);
    }

    private void OnEnable()
    {
        if (!referencesValid)
        {
            return;
        }

        SubscribeToObjectiveEvents();
        SubscribeToButtons();
        RefreshMessageTaskState();
    }

    private void OnDisable()
    {
        UnsubscribeFromObjectiveEvents();
        UnsubscribeFromButtons();
    }

    private bool InitializeReferences()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        Transform canvasTransform = canvas == null ? transform.root : canvas.rootCanvas.transform;
        messageAppRedBullet = FindGameObject(canvasTransform, "Icons/Message/MessageButton/RedBullet");
        messageAppWindow = FindGameObject(canvasTransform, "Software/Message");
        messageEmptyView = FindGameObject(canvasTransform, "Software/Message/Empty");
        messageHomeView = FindGameObject(canvasTransform, "Software/Message/Home");

        Transform workMessageTransform = canvasTransform.Find("Software/Message/Home/Inbox/WorkMessage");
        workMessageRow = workMessageTransform == null ? null : workMessageTransform.gameObject;
        workMessageButton = workMessageTransform == null
            ? null
            : FindButton(workMessageTransform, "Content");
        workMessageSummary = FindGameObject(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Content");
        workMessageRedBullet = FindGameObject(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Content/RedBullet");
        workMessageDetail = FindGameObject(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Message");
        workMessageDialogRoot = FindGameObject(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Dialog");
        inspectDialog = FindGameObject(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Dialog/Inspect");
        confirmDialog = FindGameObject(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Dialog/Confirm");
        correctDialog = FindGameObject(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Dialog/Correct");

        inspectButton = FindButton(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Message/Content/Chat2/Inspect");
        inspectCloseButton = FindButton(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Dialog/Inspect/CloseButton");
        deleteRequestButton = FindButton(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Message/Sender/DeleteButton");
        confirmCancelButton = FindButton(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Dialog/Confirm/Background/CancelButton");
        confirmDeleteButton = FindButton(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Dialog/Confirm/Background/DeleteButton");
        downloadButton = FindButton(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Message/Content/Chat2/Download");
        correctContinueButton = FindButton(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Dialog/Correct/Background/ContinueButton");

        Transform notificationTransform = canvasTransform.Find("Taskbar/Notification");
        objectivesNotificationController = notificationTransform == null
            ? null
            : notificationTransform.GetComponent<ObjectivesNotificationController>();
        thisPCScenarioController = canvasTransform.GetComponent<ThisPCScenarioController>();
        desktopApplicationsController = canvasTransform.GetComponent<DesktopApplicationsController>();
        saveStatusToastController = canvasTransform.GetComponent<SaveStatusToastController>();
        Transform soundHintTransform = canvasTransform.Find("Taskbar/Sound");
        scenarioHintController = soundHintTransform == null
            ? null
            : soundHintTransform.GetComponent<ScenarioHintController>();
        decisionFeedbackAudioController = canvasTransform.GetComponent<DecisionFeedbackAudioController>();
        databaseManager = DatabaseManager.Instance;

        if (messageAppRedBullet == null || messageAppWindow == null || messageEmptyView == null ||
            messageHomeView == null || workMessageRow == null || workMessageButton == null ||
            workMessageSummary == null || workMessageRedBullet == null || workMessageDetail == null ||
            workMessageDialogRoot == null || inspectDialog == null || confirmDialog == null || correctDialog == null || inspectButton == null ||
            inspectCloseButton == null || deleteRequestButton == null || confirmCancelButton == null ||
            confirmDeleteButton == null || downloadButton == null || correctContinueButton == null ||
            objectivesNotificationController == null || thisPCScenarioController == null ||
            desktopApplicationsController == null || saveStatusToastController == null)
        {
            Debug.LogError(
                "MessageScenarioController requires the Message UI, notification/save controllers, " +
                "and WorkMessage dialog/button hierarchy under the expected Canvas paths.", this);
            return false;
        }

        return true;
    }

    private void SubscribeToObjectiveEvents()
    {
        if (objectiveEventSubscribed || objectivesNotificationController == null)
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

    private void SubscribeToButtons()
    {
        workMessageButton.onClick.RemoveListener(OnWorkMessageClicked);
        workMessageButton.onClick.AddListener(OnWorkMessageClicked);
        inspectButton.onClick.RemoveListener(OnInspectClicked);
        inspectButton.onClick.AddListener(OnInspectClicked);
        inspectCloseButton.onClick.RemoveListener(OnInspectCloseClicked);
        inspectCloseButton.onClick.AddListener(OnInspectCloseClicked);
        deleteRequestButton.onClick.RemoveListener(OnDeleteRequestClicked);
        deleteRequestButton.onClick.AddListener(OnDeleteRequestClicked);
        confirmCancelButton.onClick.RemoveListener(OnDeleteCancelled);
        confirmCancelButton.onClick.AddListener(OnDeleteCancelled);
        confirmDeleteButton.onClick.RemoveListener(OnDeleteConfirmed);
        confirmDeleteButton.onClick.AddListener(OnDeleteConfirmed);
        downloadButton.onClick.RemoveListener(OnDownloadClicked);
        downloadButton.onClick.AddListener(OnDownloadClicked);
        correctContinueButton.onClick.RemoveListener(OnCorrectContinueClicked);
        correctContinueButton.onClick.AddListener(OnCorrectContinueClicked);
        downloadButton.interactable = true;
    }

    private void UnsubscribeFromButtons()
    {
        if (workMessageButton != null) workMessageButton.onClick.RemoveListener(OnWorkMessageClicked);
        if (inspectButton != null) inspectButton.onClick.RemoveListener(OnInspectClicked);
        if (inspectCloseButton != null) inspectCloseButton.onClick.RemoveListener(OnInspectCloseClicked);
        if (deleteRequestButton != null) deleteRequestButton.onClick.RemoveListener(OnDeleteRequestClicked);
        if (confirmCancelButton != null) confirmCancelButton.onClick.RemoveListener(OnDeleteCancelled);
        if (confirmDeleteButton != null) confirmDeleteButton.onClick.RemoveListener(OnDeleteConfirmed);
        if (downloadButton != null) downloadButton.onClick.RemoveListener(OnDownloadClicked);
        if (correctContinueButton != null) correctContinueButton.onClick.RemoveListener(OnCorrectContinueClicked);
    }

    private void OnObjectivePresentedWithId(string objectiveId)
    {
        if (!string.Equals(objectiveId == null ? string.Empty : objectiveId.Trim(),
                MessageTaskStartedObjectiveId, StringComparison.Ordinal))
        {
            return;
        }

        RefreshMessageTaskState();
        if (databaseManager == null || currentUserId <= 0 || HasCompletedMessageScenario())
        {
            return;
        }

        isMessageTaskStartedNotificationPresentedThisSession = true;
        RefreshBadges();

        if (!EnsureScenarioTimerStarted())
        {
            Debug.LogWarning("The Message scenario response timer could not be persisted.", this);
        }

        if (thisPCScenarioController != null)
        {
            thisPCScenarioController.RefreshMissionFileAvailability();
        }

        if (messageAppWindow != null && messageAppWindow.activeSelf && isMessageTaskAvailable)
        {
            SetMessageAppView(true);
        }
    }

    /// <summary>Refreshes Message task availability and WorkMessage read state for the active profile.</summary>
    public void RefreshMessageTaskState()
    {
        databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady || databaseManager.CurrentUserId <= 0)
        {
            currentUserId = 0;
            currentRunId = 0;
            isMessageTaskAvailable = false;
            isWorkMessageRead = false;
            isMessageTaskStartedNotificationPresentedThisSession = false;
            RefreshBadges();
            return;
        }

        int activeUserId = databaseManager.CurrentUserId;
        int activeRunId = databaseManager.CurrentRunId;
        if (currentUserId != activeUserId || currentRunId != activeRunId)
        {
            isMessageTaskStartedNotificationPresentedThisSession = false;
        }

        currentUserId = activeUserId;
        currentRunId = activeRunId;
        bool taskAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            currentUserId, MessageTaskStartedObjectiveId);
        bool scenarioCompleted = HasCompletedMessageScenario();
        isMessageTaskAvailable = taskAnnounced && !scenarioCompleted;
        if (!isMessageTaskAvailable)
        {
            isMessageTaskStartedNotificationPresentedThisSession = false;
        }

        isWorkMessageRead = databaseManager.HasReadMessageWorkItem(currentUserId);
        RefreshBadges();

        if (taskAnnounced && !scenarioCompleted &&
            databaseManager.GetMessageScenarioPendingOutcome(currentUserId) == 0)
        {
            EnsureScenarioTimerStarted();
        }

        RestoreCommittedOutcomeIfNeeded();
    }

    /// <summary>Shows Message Home when its task is available, otherwise the authored Empty view.</summary>
    public void HandleMessageWindowOpened()
    {
        RefreshMessageTaskState();
        if (HasCompletedMessageScenario())
        {
            int pendingOutcome = databaseManager.GetMessageScenarioPendingOutcome(currentUserId);
            bool feedbackDismissed = databaseManager.HasDismissedMessageScenarioFeedback(currentUserId);
            if (pendingOutcome == MessageDeleteOutcome && !feedbackDismissed)
            {
                SetMessageAppView(true, true);
                SetWorkMessageDetailVisible(true);
                ShowCorrectDecisionFeedback();
                return;
            }

            SetMessageAppView(false);
            return;
        }

        SetMessageAppView(isMessageTaskAvailable);
        SetWorkMessageDetailVisible(isMessageTaskAvailable && isWorkMessageRead);
        int stagedOutcome = isMessageTaskAvailable && databaseManager != null
            ? databaseManager.GetMessageScenarioPendingOutcome(currentUserId)
            : 0;
        if (stagedOutcome == MessageDeleteOutcome)
        {
            SetMessageAppView(true, true);
            SetWorkMessageDetailVisible(true);
            SetDialogVisible(confirmDialog, false);
            ShowCorrectDecisionFeedback();
            return;
        }

        if ((stagedOutcome == ThisPcOpenOutcome || stagedOutcome == ThisPcDeleteOutcome) &&
            thisPCScenarioController != null)
        {
            thisPCScenarioController.OpenMissionFolder();
        }
    }

    private void OnWorkMessageClicked()
    {
        if (TryMarkWorkMessageRead())
        {
            SetWorkMessageDetailVisible(true);
        }
    }

    private bool TryMarkWorkMessageRead()
    {
        RefreshMessageTaskState();
        if (!isMessageTaskAvailable || currentUserId <= 0 || databaseManager == null || HasCompletedMessageScenario())
        {
            return false;
        }

        if (!isWorkMessageRead && !databaseManager.MarkMessageWorkItemRead(currentUserId))
        {
            Debug.LogWarning("The WorkMessage read state could not be saved; its unread badges remain visible.", this);
            return false;
        }

        isWorkMessageRead = true;
        RefreshBadges();
        return true;
    }

    private void OnInspectClicked()
    {
        if (!CanExploreMessage()) return;
        SetWorkMessageDetailVisible(true);
        SetDialogVisible(inspectDialog, true);
        inspectDialog.transform.SetAsLastSibling();
    }

    private void OnInspectCloseClicked()
    {
        SetDialogVisible(inspectDialog, false);
        SetWorkMessageDetailVisible(true);
    }

    private void OnDeleteRequestClicked()
    {
        if (!TryMarkWorkMessageRead() || !CanExploreMessage()) return;
        SetWorkMessageDetailVisible(true);
        SetDialogVisible(confirmDialog, true);
        confirmDialog.transform.SetAsLastSibling();
    }

    private void OnDeleteCancelled()
    {
        SetDialogVisible(confirmDialog, false);
        SetWorkMessageDetailVisible(true);
    }

    private void OnDeleteConfirmed()
    {
        RefreshMessageTaskState();
        if (!isWorkMessageRead || databaseManager == null || HasCompletedMessageScenario()) return;
        if (!StageScenarioDecision(MessageDeleteOutcome))
        {
            return;
        }

        SetWorkMessageDetailVisible(true);
        SetDialogVisible(confirmDialog, false);
        ShowCorrectDecisionFeedback();
    }

    private void ShowCorrectDecisionFeedback()
    {
        bool shouldPlayFeedback = correctDialog != null && !correctDialog.activeSelf;
        SetDialogVisible(correctDialog, true);
        correctDialog.transform.SetAsLastSibling();
        if (shouldPlayFeedback && decisionFeedbackAudioController != null && currentUserId > 0 && currentRunId > 0)
        {
            string decisionKey = $"profile:{currentUserId}:run:{currentRunId}:scenario:{MessageScenarioId}:action:delete-message:outcome:correct";
            decisionFeedbackAudioController.PlayDecisionFeedback(decisionKey, true);
        }
    }

    private void OnDownloadClicked()
    {
        if (!CanExploreMessage() || thisPCScenarioController == null)
        {
            return;
        }

        thisPCScenarioController.OpenMissionFolder();
    }

    private void OnCorrectContinueClicked()
    {
        correctContinueButton.interactable = false;
        ContinueScenarioFeedback(succeeded =>
        {
            if (!succeeded && correctContinueButton != null)
            {
                correctContinueButton.interactable = true;
            }
        });
    }



    /// <summary>Restores an uncommitted This PC result after its application window is reopened.</summary>
    /// <returns>True when a staged This PC outcome was found and its feedback dialog was restored.</returns>
    public bool TryRestoreStagedFileDecisionFeedback()
    {
        RefreshMessageTaskState();
        if (!isMessageTaskAvailable || databaseManager == null || currentUserId <= 0 ||
            HasCompletedMessageScenario() || thisPCScenarioController == null)
        {
            return false;
        }

        int outcome = databaseManager.GetMessageScenarioPendingOutcome(currentUserId);
        if (outcome != ThisPcOpenOutcome && outcome != ThisPcDeleteOutcome)
        {
            return false;
        }

        thisPCScenarioController.ShowDecisionFeedback(outcome == ThisPcDeleteOutcome);
        return true;
    }

    /// <summary>Stages a downloaded-file choice without committing it until feedback is continued.</summary>
    /// <param name="isCorrect">True for deleting the file, false for opening it.</param>
    /// <returns>True when the outcome and response duration are safely staged for later commit.</returns>
    public bool StageFileDecision(bool isCorrect)
    {
        return StageScenarioDecision(isCorrect ? ThisPcDeleteOutcome : ThisPcOpenOutcome);
    }

    private bool StageScenarioDecision(int outcome)
    {
        RefreshMessageTaskState();
        if (isScenarioCommitInProgress || databaseManager == null || currentUserId <= 0 || currentRunId <= 0 ||
            !databaseManager.IsCurrentProfileRun(currentUserId, currentRunId) || HasCompletedMessageScenario())
        {
            return false;
        }

        int existingOutcome = databaseManager.GetMessageScenarioPendingOutcome(currentUserId);
        if (existingOutcome != 0 && existingOutcome != outcome)
        {
            Debug.LogWarning("A different Message scenario decision is already staged for this profile.", this);
            return false;
        }

        if (!databaseManager.SetMessageScenarioFeedbackDismissed(currentUserId, false))
        {
            Debug.LogWarning("The Message scenario feedback state could not be staged in PlayerPrefs.", this);
            return false;
        }

        if (existingOutcome == 0)
        {
            long startTicks = databaseManager.GetMessageScenarioStartUtcTicks(currentUserId);
            if (startTicks <= 0L || startTicks > DateTime.UtcNow.Ticks)
            {
                if (!EnsureScenarioTimerStarted())
                {
                    return false;
                }

                startTicks = databaseManager.GetMessageScenarioStartUtcTicks(currentUserId);
            }

            long elapsedTicks = DateTime.UtcNow.Ticks - startTicks;
            long responseMilliseconds = Math.Max(0L, elapsedTicks / TimeSpan.TicksPerMillisecond);
            if (!databaseManager.SetMessageScenarioResponseTimeMilliseconds(currentUserId, responseMilliseconds))
            {
                Debug.LogWarning("The Message scenario response time could not be staged in PlayerPrefs.", this);
                return false;
            }
        }

        if (!databaseManager.SetMessageScenarioPendingOutcome(currentUserId, outcome))
        {
            Debug.LogWarning("The Message scenario decision could not be staged in PlayerPrefs.", this);
            return false;
        }

        return true;
    }

    /// <summary>Commits a staged Message outcome after the player confirms its result dialog.</summary>
    /// <param name="completionCallback">Called with true after the database commit succeeds.</param>
    public void ContinueScenarioFeedback(Action<bool> completionCallback)
    {
        RefreshMessageTaskState();
        if (databaseManager == null || currentUserId <= 0)
        {
            completionCallback?.Invoke(false);
            return;
        }

        if (HasCompletedMessageScenario())
        {
            completionCallback?.Invoke(DismissCommittedScenarioFeedback());
            return;
        }

        CommitPendingScenarioDecision(committed =>
        {
            if (!committed)
            {
                completionCallback?.Invoke(false);
                return;
            }

            completionCallback?.Invoke(DismissCommittedScenarioFeedback());
        });
    }

    private void CommitPendingScenarioDecision(Action<bool> completionCallback)
    {
        RefreshMessageTaskState();
        if (isScenarioCommitInProgress || databaseManager == null || currentUserId <= 0 || currentRunId <= 0 ||
            !databaseManager.IsCurrentProfileRun(currentUserId, currentRunId))
        {
            completionCallback?.Invoke(false);
            return;
        }

        int outcome = databaseManager.GetMessageScenarioPendingOutcome(currentUserId);
        string playerAction;
        bool isCorrect;
        switch (outcome)
        {
            case MessageDeleteOutcome:
                playerAction = "delete-message";
                isCorrect = true;
                break;
            case ThisPcOpenOutcome:
                playerAction = "open-file";
                isCorrect = false;
                break;
            case ThisPcDeleteOutcome:
                playerAction = "delete-file";
                isCorrect = true;
                break;
            default:
                Debug.LogWarning("No staged Message scenario decision is available to commit.", this);
                completionCallback?.Invoke(false);
                return;
        }

        long responseMilliseconds = databaseManager.GetMessageScenarioResponseTimeMilliseconds(currentUserId);
        if (!databaseManager.SetMessageScenarioFeedbackDismissed(currentUserId, false))
        {
            Debug.LogWarning("The Message scenario feedback state could not be staged for saving.", this);
            completionCallback?.Invoke(false);
            return;
        }

        decisionSaveCallback = completionCallback;
        isScenarioCommitInProgress = true;
        int commitUserId = currentUserId;
        int commitRunId = currentRunId;
        bool committingIsCorrect = isCorrect;
        double responseSeconds = responseMilliseconds / 1000d;
        saveStatusToastController.RunScenarioSave(
            () => databaseManager.CommitScenarioObjectiveCompletion(
                commitUserId,
                commitRunId,
                MessageScenarioId,
                playerAction,
                committingIsCorrect,
                responseSeconds,
                committingIsCorrect ? CorrectDecisionScore : 0,
                MessageScenarioCheckpointId,
                ScenarioProgressPercent),
            saveSucceeded => OnScenarioDecisionSaveCompleted(saveSucceeded, committingIsCorrect));
    }

    private void OnScenarioDecisionSaveCompleted(bool saveSucceeded, bool committingIsCorrect)
    {
        isScenarioCommitInProgress = false;
        Action<bool> completionCallback = decisionSaveCallback;
        decisionSaveCallback = null;
        if (!saveSucceeded)
        {
            Debug.LogWarning("The Message scenario decision save failed. The staged choice can be retried.", this);
            completionCallback?.Invoke(false);
            return;
        }

        if (!committingIsCorrect)
        {
            scenarioHintController?.AwardHintForIncorrectScenario(MessageScenarioId);
        }

        RefreshMessageTaskState();
        completionCallback?.Invoke(true);
    }

    /// <summary>Completes feedback after a successful scenario commit and closes desktop applications.</summary>
    public void HandleScenarioFeedbackDismissed()
    {
        ContinueScenarioFeedback(null);
    }

    private bool DismissCommittedScenarioFeedback()
    {
        RefreshMessageTaskState();
        if (databaseManager == null || currentUserId <= 0 || !HasCompletedMessageScenario())
        {
            return false;
        }

        if (!databaseManager.MarkMessageScenarioFeedbackDismissed(currentUserId))
        {
            Debug.LogWarning("The Message scenario feedback dismissal could not be saved.", this);
            return false;
        }

        databaseManager.ClearMessageScenarioTransientPreferences(currentUserId);
        if (objectivesNotificationController != null)
        {
            objectivesNotificationController.RetireCompletedMessageTaskReminder();
        }

        isMessageTaskAvailable = false;
        SetTaskBadgesVisible(false);
        SetDialogVisible(inspectDialog, false);
        SetDialogVisible(confirmDialog, false);
        SetDialogVisible(correctDialog, false);
        if (messageAppWindow != null && messageAppWindow.activeSelf)
        {
            SetMessageAppView(false);
        }

        if (thisPCScenarioController != null)
        {
            thisPCScenarioController.RefreshMissionFileAvailability();
        }

        desktopApplicationsController.CloseOpenSoftwareWindows();
        objectivesNotificationController?.PresentMessageTaskCompletionNotification();
        ScenarioFeedbackDismissed?.Invoke();
        return true;
    }

    private void RestoreCommittedOutcomeIfNeeded()
    {
        if (databaseManager == null || currentUserId <= 0 || !HasCompletedMessageScenario() ||
            databaseManager.GetMessageScenarioPendingOutcome(currentUserId) != 0 ||
            databaseManager.HasDismissedMessageScenarioFeedback(currentUserId))
        {
            return;
        }

        List<ScenarioResultSummary> summaries = databaseManager.GetScenarioResultSummaries(currentUserId);
        for (int index = 0; index < summaries.Count; index++)
        {
            ScenarioResultSummary summary = summaries[index];
            if (summary == null || summary.scenario_id != 2)
            {
                continue;
            }

            int outcome = GetOutcomeForPlayerAction(summary.player_action);
            if (outcome == 0)
            {
                break;
            }

            long milliseconds = Math.Max(0L, (long)Math.Round(summary.response_time * 1000d));
            databaseManager.SetMessageScenarioResponseTimeMilliseconds(currentUserId, milliseconds);
            databaseManager.SetMessageScenarioPendingOutcome(currentUserId, outcome);
            return;
        }

        databaseManager.MarkMessageScenarioFeedbackDismissed(currentUserId);
    }

    private static int GetOutcomeForPlayerAction(string playerAction)
    {
        if (string.Equals(playerAction, "delete-message", StringComparison.Ordinal)) return MessageDeleteOutcome;
        if (string.Equals(playerAction, "open-file", StringComparison.Ordinal)) return ThisPcOpenOutcome;
        if (string.Equals(playerAction, "delete-file", StringComparison.Ordinal)) return ThisPcDeleteOutcome;
        return 0;
    }

    private bool EnsureScenarioTimerStarted()
    {
        if (databaseManager == null || currentUserId <= 0)
        {
            return false;
        }

        long currentStartTicks = databaseManager.GetMessageScenarioStartUtcTicks(currentUserId);
        long nowTicks = DateTime.UtcNow.Ticks;
        if (currentStartTicks > 0L && currentStartTicks <= nowTicks)
        {
            return true;
        }

        return databaseManager.SetMessageScenarioStartUtcTicks(currentUserId, nowTicks);
    }

    private bool CanExploreMessage()
    {
        RefreshMessageTaskState();
        return isMessageTaskAvailable && isWorkMessageRead && databaseManager != null &&
               !HasCompletedMessageScenario() && databaseManager.GetMessageScenarioPendingOutcome(currentUserId) == 0;
    }

    private bool HasCompletedMessageScenario()
    {
        return databaseManager != null && currentUserId > 0 &&
               databaseManager.HasCompletedScenario(currentUserId, MessageScenarioId);
    }

    private void SetMessageAppView(bool showHome, bool preserveCompletedItem = false)
    {
        if (messageEmptyView != null) messageEmptyView.SetActive(!showHome);
        if (messageHomeView != null) messageHomeView.SetActive(showHome);
        if (workMessageRow != null) workMessageRow.SetActive(showHome && (isMessageTaskAvailable || preserveCompletedItem));
        if (!showHome)
        {
            SetWorkMessageDetailVisible(false);
        }
    }

    private void SetWorkMessageDetailVisible(bool showDetail)
    {
        if (workMessageSummary != null) workMessageSummary.SetActive(true);
        if (workMessageDetail != null) workMessageDetail.SetActive(showDetail);
        SetDialogVisible(inspectDialog, false);
        SetDialogVisible(confirmDialog, false);
        SetDialogVisible(correctDialog, false);
    }

    private void SetDialogVisible(GameObject dialog, bool isVisible)
    {
        if (dialog == null)
        {
            return;
        }

        dialog.SetActive(isVisible);
        if (workMessageDialogRoot == null)
        {
            return;
        }

        bool anyDialogVisible =
            (inspectDialog != null && inspectDialog.activeSelf) ||
            (confirmDialog != null && confirmDialog.activeSelf) ||
            (correctDialog != null && correctDialog.activeSelf);
        workMessageDialogRoot.SetActive(anyDialogVisible);
    }

    private void RefreshBadges()
    {
        if (messageAppRedBullet != null)
        {
            messageAppRedBullet.SetActive(
                isMessageTaskAvailable &&
                isMessageTaskStartedNotificationPresentedThisSession &&
                !isWorkMessageRead);
        }

        if (workMessageRedBullet != null)
        {
            workMessageRedBullet.SetActive(
                isMessageTaskAvailable &&
                isMessageTaskStartedNotificationPresentedThisSession &&
                !isWorkMessageRead);
        }
    }

    private void SetTaskBadgesVisible(bool isVisible)
    {
        if (messageAppRedBullet != null) messageAppRedBullet.SetActive(isVisible);
        if (workMessageRedBullet != null) workMessageRedBullet.SetActive(isVisible);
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

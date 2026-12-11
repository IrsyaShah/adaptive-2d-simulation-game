using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Controls the This PC desktop app and its Message-scenario download file.
/// </summary>
public sealed class ThisPCScenarioController : MonoBehaviour
{
    private const string MessageTaskStartedObjectiveId = "message-task-started";
    private const string MessageScenarioId = "2";
    private const float PopupHideDelaySeconds = 0.3f;

    private Button openOptionButton;
    private Button deleteOptionButton;
    private Button propertiesOptionButton;
    private Button inspectCloseButton;
    private Button wrongContinueButton;
    private Button correctContinueButton;
    private GameObject thisPCWindow;
    private GameObject emptyView;
    private GameObject homeView;
    private GameObject folderView;
    private GameObject subFolderView;
    private GameObject missionFile;
    private GameObject popup;
    private GameObject openOptionCard;
    private GameObject deleteOptionCard;
    private GameObject propertiesOptionCard;
    private GameObject thisPCDialogRoot;
    private GameObject wrongDialog;
    private GameObject correctDialog;
    private GameObject inspectDialog;
    private GameObject inspectShadow;
    private Image inspectShadowImage;
    private Button inspectShadowButton;
    private RectTransform missionFileRect;
    private RectTransform popupRect;
    private MessageScenarioController messageScenarioController;
    private DecisionFeedbackAudioController decisionFeedbackAudioController;
    private DesktopApplicationsController desktopApplicationsController;
    private DatabaseManager databaseManager;
    private Coroutine popupHideRoutine;
    private bool referencesValid;
    private bool pointerInsideMissionFile;
    private bool pointerInsidePopup;
    private bool ignoreMissionFileHoverUntilExit;
    private bool isMissionTaskAvailable;
    private bool isMissionFileDownloaded;
    private bool isMissionFolderOpen;
    private int currentUserId;
    private int currentRunId;

    /// <summary>Gets whether the downloaded mission file is currently visible inside its open folder.</summary>
    public bool IsDownloadedMissionFileViewActive => referencesValid &&
        isMissionTaskAvailable && isMissionFileDownloaded && isMissionFolderOpen &&
        thisPCWindow != null && thisPCWindow.activeInHierarchy &&
        folderView != null && folderView.activeInHierarchy &&
        subFolderView != null && subFolderView.activeInHierarchy &&
        missionFile != null && missionFile.activeInHierarchy;

    private void Awake()
    {
        referencesValid = InitializeReferences();
        if (!referencesValid)
        {
            enabled = false;
            return;
        }

        ConfigurePointerEvents();
        SetPopupVisible(false);
        SetDialogVisible(wrongDialog, false);
        SetDialogVisible(correctDialog, false);
        SetDialogVisible(inspectDialog, false);
        SetThisPCView(false, false);
    }

    private void OnEnable()
    {
        if (!referencesValid)
        {
            return;
        }

        SubscribeToButtons();
        RefreshMissionFileAvailability();
    }

    private void OnDisable()
    {
        UnsubscribeFromButtons();
        CancelPopupHide();
    }

    private bool InitializeReferences()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        Transform canvasTransform = canvas == null ? transform.root : canvas.rootCanvas.transform;
        thisPCWindow = FindGameObject(canvasTransform, "Software/ThisPC");
        emptyView = FindGameObject(canvasTransform, "Software/ThisPC/Empty");
        homeView = FindGameObject(canvasTransform, "Software/ThisPC/Home");
        folderView = FindGameObject(canvasTransform, "Software/ThisPC/Home/Folder");
        subFolderView = FindGameObject(canvasTransform, "Software/ThisPC/Home/SubFolder");
        missionFile = FindGameObject(canvasTransform, "Software/ThisPC/Home/SubFolder/File");
        popup = FindGameObject(canvasTransform, "Software/ThisPC/Home/Popup");
        openOptionCard = FindGameObject(canvasTransform, "Software/ThisPC/Home/Popup/Open/Card");
        deleteOptionCard = FindGameObject(canvasTransform, "Software/ThisPC/Home/Popup/Delete/Card");
        propertiesOptionCard = FindGameObject(canvasTransform, "Software/ThisPC/Home/Popup/Properties/Card");
        thisPCDialogRoot = FindGameObject(canvasTransform, "Software/ThisPC/Home/Dialog");
        wrongDialog = FindGameObject(canvasTransform, "Software/ThisPC/Home/Dialog/Wrong");
        correctDialog = FindGameObject(canvasTransform, "Software/ThisPC/Home/Dialog/Correct");
        inspectDialog = FindGameObject(canvasTransform, "Software/ThisPC/Home/Dialog/Inspect");
        inspectShadow = FindGameObject(canvasTransform, "Software/ThisPC/Home/Dialog/Inspect/Shadow");
        inspectShadowImage = inspectShadow == null ? null : inspectShadow.GetComponent<Image>();
        inspectShadowButton = inspectShadow == null ? null : inspectShadow.GetComponent<Button>();
        if (inspectShadowButton == null && inspectShadowImage != null)
        {
            inspectShadowButton = inspectShadow.AddComponent<Button>();
        }

        if (inspectShadowButton != null && inspectShadowImage != null)
        {
            inspectShadowButton.targetGraphic = inspectShadowImage;
            inspectShadowButton.transition = Selectable.Transition.None;
            inspectShadowButton.interactable = true;
        }

        missionFileRect = missionFile == null ? null : missionFile.GetComponent<RectTransform>();
        popupRect = popup == null ? null : popup.GetComponent<RectTransform>();

        openOptionButton = FindButton(canvasTransform, "Software/ThisPC/Home/Popup/Open");
        deleteOptionButton = FindButton(canvasTransform, "Software/ThisPC/Home/Popup/Delete");
        propertiesOptionButton = FindButton(canvasTransform, "Software/ThisPC/Home/Popup/Properties");
        inspectCloseButton = FindButton(canvasTransform, "Software/ThisPC/Home/Dialog/Inspect/CloseButton");
        wrongContinueButton = FindButton(canvasTransform, "Software/ThisPC/Home/Dialog/Wrong/Background/ContinueButton");
        correctContinueButton = FindButton(canvasTransform, "Software/ThisPC/Home/Dialog/Correct/Background/ContinueButton");

        messageScenarioController = canvasTransform.GetComponent<MessageScenarioController>();
        decisionFeedbackAudioController = canvasTransform.GetComponent<DecisionFeedbackAudioController>();
        desktopApplicationsController = canvasTransform.GetComponent<DesktopApplicationsController>();
        databaseManager = DatabaseManager.Instance;

        if (thisPCWindow == null || emptyView == null || homeView == null ||
            folderView == null || subFolderView == null || missionFile == null || popup == null ||
            openOptionCard == null || deleteOptionCard == null || propertiesOptionCard == null ||
            thisPCDialogRoot == null || wrongDialog == null || correctDialog == null || inspectDialog == null ||
            inspectShadowImage == null || inspectShadowButton == null || missionFileRect == null ||
            popupRect == null || openOptionButton == null || deleteOptionButton == null ||
            propertiesOptionButton == null || inspectCloseButton == null || wrongContinueButton == null ||
            correctContinueButton == null || messageScenarioController == null || desktopApplicationsController == null)
        {
            Debug.LogError(
                "ThisPCScenarioController requires the This PC app, existing file popup/dialog controls, " +
                "Message scenario controller, and desktop application controller under the expected Canvas paths.", this);
            return false;
        }

        return true;
    }

    private void SubscribeToButtons()
    {
        openOptionButton.onClick.RemoveListener(OnOpenFileClicked);
        openOptionButton.onClick.AddListener(OnOpenFileClicked);
        deleteOptionButton.onClick.RemoveListener(OnDeleteFileClicked);
        deleteOptionButton.onClick.AddListener(OnDeleteFileClicked);
        propertiesOptionButton.onClick.RemoveListener(OnPropertiesClicked);
        propertiesOptionButton.onClick.AddListener(OnPropertiesClicked);
        inspectCloseButton.onClick.RemoveListener(OnInspectClosed);
        inspectCloseButton.onClick.AddListener(OnInspectClosed);
        inspectShadowButton.onClick.RemoveListener(OnInspectOutsideClicked);
        inspectShadowButton.onClick.AddListener(OnInspectOutsideClicked);
        wrongContinueButton.onClick.RemoveListener(OnScenarioFeedbackContinueClicked);
        wrongContinueButton.onClick.AddListener(OnScenarioFeedbackContinueClicked);
        correctContinueButton.onClick.RemoveListener(OnScenarioFeedbackContinueClicked);
        correctContinueButton.onClick.AddListener(OnScenarioFeedbackContinueClicked);
    }

    private void UnsubscribeFromButtons()
    {
        if (openOptionButton != null) openOptionButton.onClick.RemoveListener(OnOpenFileClicked);
        if (deleteOptionButton != null) deleteOptionButton.onClick.RemoveListener(OnDeleteFileClicked);
        if (propertiesOptionButton != null) propertiesOptionButton.onClick.RemoveListener(OnPropertiesClicked);
        if (inspectCloseButton != null) inspectCloseButton.onClick.RemoveListener(OnInspectClosed);
        if (inspectShadowButton != null) inspectShadowButton.onClick.RemoveListener(OnInspectOutsideClicked);
        if (wrongContinueButton != null) wrongContinueButton.onClick.RemoveListener(OnScenarioFeedbackContinueClicked);
        if (correctContinueButton != null) correctContinueButton.onClick.RemoveListener(OnScenarioFeedbackContinueClicked);
    }

    /// <summary>Initializes This PC after a normal app open or a direct mission-folder route.</summary>
    /// <param name="openMissionFolder">True to navigate directly to the downloaded Message file.</param>
    public void HandleThisPCWindowOpened(bool openMissionFolder)
    {
        bool preserveMissionFolderRequest = openMissionFolder &&
            databaseManager != null && databaseManager.IsDatabaseReady && currentUserId > 0 &&
            databaseManager.CurrentUserId == currentUserId && isMissionTaskAvailable &&
            isMissionFileDownloaded && !databaseManager.HasCompletedScenario(currentUserId, MessageScenarioId);
        if (!preserveMissionFolderRequest)
        {
            RefreshMissionFileAvailability();
        }

        SetPopupVisible(false);
        ignoreMissionFileHoverUntilExit = false;
        pointerInsideMissionFile = false;
        SetDialogVisible(wrongDialog, false);
        SetDialogVisible(correctDialog, false);
        SetDialogVisible(inspectDialog, false);
        if (!isMissionTaskAvailable || !isMissionFileDownloaded)
        {
            bool hasPendingFeedback = databaseManager != null && currentUserId > 0 &&
                databaseManager.HasCompletedScenario(currentUserId, MessageScenarioId) &&
                !databaseManager.HasDismissedMessageScenarioFeedback(currentUserId) &&
                databaseManager.GetMessageScenarioPendingOutcome(currentUserId) > 0;
            SetThisPCView(hasPendingFeedback, false);
            if (hasPendingFeedback) RestorePendingFeedback();
            return;
        }

        bool showMissionFolder = openMissionFolder || isMissionFileDownloaded;
        isMissionFolderOpen = showMissionFolder;
        SetThisPCView(true, showMissionFolder);

        ignoreMissionFileHoverUntilExit = showMissionFolder && IsPointerOverMissionFile();
        pointerInsideMissionFile = ignoreMissionFileHoverUntilExit;
        if (ignoreMissionFileHoverUntilExit) SetPopupVisible(false);
        if (messageScenarioController.TryRestoreStagedFileDecisionFeedback())
        {
            return;
        }

        RestorePendingFeedback();
    }

    /// <summary>Opens This PC directly to the profile's downloaded Message mission file.</summary>
    public void OpenMissionFolder()
    {
        RefreshMissionFileAvailability();
        if (!isMissionTaskAvailable || databaseManager == null || currentUserId <= 0)
        {
            return;
        }

        if (!isMissionFileDownloaded && !databaseManager.MarkMessageScenarioFileDownloaded(currentUserId))
        {
            Debug.LogWarning("The Message mission file download state could not be saved.", this);
            return;
        }

        isMissionFileDownloaded = true;
        isMissionFolderOpen = true;
        desktopApplicationsController.OpenThisPCMissionFolder();
    }

    /// <summary>Refreshes task availability and shows This PC Empty after Message completion.</summary>
    public void RefreshMissionFileAvailability()
    {
        databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady || databaseManager.CurrentUserId <= 0)
        {
            currentUserId = 0;
            currentRunId = 0;
            isMissionTaskAvailable = false;
            isMissionFileDownloaded = false;
            SetMissionFileVisible(false);
            if (thisPCWindow != null && thisPCWindow.activeSelf) SetThisPCView(false, false);
            return;
        }

        currentUserId = databaseManager.CurrentUserId;
        currentRunId = databaseManager.CurrentRunId;
        bool taskAnnounced = databaseManager.HasObjectiveNotificationBeenAnnounced(
            currentUserId, MessageTaskStartedObjectiveId);
        bool scenarioCompleted = databaseManager.HasCompletedScenario(currentUserId, MessageScenarioId);
        isMissionTaskAvailable = taskAnnounced && !scenarioCompleted;
        isMissionFileDownloaded = isMissionTaskAvailable && databaseManager.HasDownloadedMessageScenarioFile(currentUserId);
        SetMissionFileVisible(isMissionTaskAvailable && isMissionFileDownloaded && isMissionFolderOpen);

        if (thisPCWindow != null && thisPCWindow.activeSelf && !isMissionTaskAvailable)
        {
            CloseMissionDialogs();
            SetPopupVisible(false);
            SetThisPCView(false, false);
        }
    }

    /// <summary>Shows feedback for a staged Message decision made against the downloaded This PC file.</summary>
    /// <param name="isCorrect">Whether the selected This PC action is correct.</param>
    public void ShowDecisionFeedback(bool isCorrect)
    {
        SetPopupVisible(false);
        SetDialogVisible(inspectDialog, false);
        GameObject activeDialog = isCorrect ? correctDialog : wrongDialog;
        bool shouldPlayFeedback = activeDialog != null && !activeDialog.activeSelf;
        SetDialogVisible(wrongDialog, !isCorrect);
        SetDialogVisible(correctDialog, isCorrect);
        activeDialog.transform.SetAsLastSibling();
        if (shouldPlayFeedback && decisionFeedbackAudioController != null && currentUserId > 0 && currentRunId > 0)
        {
            string action = isCorrect ? "delete-file" : "open-file";
            string outcome = isCorrect ? "correct" : "wrong";
            string decisionKey = $"profile:{currentUserId}:run:{currentRunId}:scenario:{MessageScenarioId}:action:{action}:outcome:{outcome}";
            decisionFeedbackAudioController.PlayDecisionFeedback(decisionKey, isCorrect);
        }
    }

    private void OnOpenFileClicked()
    {
        if (!CanDecideOnMissionFile()) return;
        if (messageScenarioController.StageFileDecision(false))
        {
            ShowDecisionFeedback(false);
        }
    }

    private void OnDeleteFileClicked()
    {
        if (!CanDecideOnMissionFile()) return;
        if (messageScenarioController.StageFileDecision(true))
        {
            ShowDecisionFeedback(true);
        }
    }

    private void OnPropertiesClicked()
    {
        if (!CanDecideOnMissionFile()) return;
        SetPopupVisible(false);
        SetDialogVisible(wrongDialog, false);
        SetDialogVisible(correctDialog, false);
        SetDialogVisible(inspectDialog, true);
        inspectDialog.transform.SetAsLastSibling();
    }

    private void OnInspectOutsideClicked()
    {
        if (inspectDialog == null || !inspectDialog.activeInHierarchy)
        {
            return;
        }

        OnInspectClosed();
    }

    private void OnInspectClosed()
    {
        SetDialogVisible(inspectDialog, false);
        SetThisPCView(true, true);
    }

    private void OnScenarioFeedbackContinueClicked()
    {
        bool isWrongFeedbackVisible = wrongDialog != null && wrongDialog.activeSelf;
        Button continueButton = isWrongFeedbackVisible ? wrongContinueButton : correctContinueButton;
        if (continueButton == null || !continueButton.interactable)
        {
            return;
        }

        continueButton.interactable = false;
        messageScenarioController.ContinueScenarioFeedback(saveSucceeded =>
        {
            if (!saveSucceeded)
            {
                if (continueButton != null) continueButton.interactable = true;
                return;
            }

            CloseMissionDialogs();
            RefreshMissionFileAvailability();
            if (!isMissionTaskAvailable && thisPCWindow != null && thisPCWindow.activeSelf)
            {
                SetThisPCView(false, false);
            }
        });
    }

    private bool CanDecideOnMissionFile()
    {
        RefreshMissionFileAvailability();
        return isMissionTaskAvailable && isMissionFileDownloaded && isMissionFolderOpen &&
               databaseManager != null && !databaseManager.HasCompletedScenario(currentUserId, MessageScenarioId);
    }

    private void RestorePendingFeedback()
    {
        if (databaseManager == null || currentUserId <= 0 || !databaseManager.HasCompletedScenario(currentUserId, MessageScenarioId) ||
            databaseManager.HasDismissedMessageScenarioFeedback(currentUserId))
        {
            return;
        }

        int outcome = databaseManager.GetMessageScenarioPendingOutcome(currentUserId);
        if (outcome == 2) ShowDecisionFeedback(false);
        else if (outcome == 3) ShowDecisionFeedback(true);
    }

    private void ConfigurePointerEvents()
    {
        AddPointerTrigger(missionFile, EventTriggerType.PointerEnter, OnMissionFilePointerEntered);
        AddPointerTrigger(missionFile, EventTriggerType.PointerExit, OnMissionFilePointerExited);
        AddPointerTrigger(popup, EventTriggerType.PointerEnter, OnPopupPointerEntered);
        AddPointerTrigger(popup, EventTriggerType.PointerExit, OnPopupPointerExited);
        AddPointerTrigger(FindGameObject(popup.transform, "Open"), EventTriggerType.PointerEnter, OnOpenOptionPointerEntered);
        AddPointerTrigger(FindGameObject(popup.transform, "Open"), EventTriggerType.PointerExit, OnOpenOptionPointerExited);
        AddPointerTrigger(FindGameObject(popup.transform, "Delete"), EventTriggerType.PointerEnter, OnDeleteOptionPointerEntered);
        AddPointerTrigger(FindGameObject(popup.transform, "Delete"), EventTriggerType.PointerExit, OnDeleteOptionPointerExited);
        AddPointerTrigger(FindGameObject(popup.transform, "Properties"), EventTriggerType.PointerEnter, OnPropertiesOptionPointerEntered);
        AddPointerTrigger(FindGameObject(popup.transform, "Properties"), EventTriggerType.PointerExit, OnPropertiesOptionPointerExited);
    }

    private static void AddPointerTrigger(GameObject target, EventTriggerType eventType, System.Action<BaseEventData> callback)
    {
        if (target == null)
        {
            return;
        }

        EventTrigger eventTrigger = target.GetComponent<EventTrigger>();
        if (eventTrigger == null) eventTrigger = target.AddComponent<EventTrigger>();
        if (eventTrigger.triggers == null) eventTrigger.triggers = new System.Collections.Generic.List<EventTrigger.Entry>();

        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = eventType };
        entry.callback.AddListener(data => callback(data));
        eventTrigger.triggers.Add(entry);
    }

    private void OnMissionFilePointerEntered(BaseEventData eventData)
    {
        pointerInsideMissionFile = true;
        CancelPopupHide();
        if (ignoreMissionFileHoverUntilExit)
        {
            SetPopupVisible(false);
            return;
        }

        if (CanDecideOnMissionFile()) SetPopupVisible(true);
    }

    private void OnMissionFilePointerExited(BaseEventData eventData)
    {
        pointerInsideMissionFile = false;
        ignoreMissionFileHoverUntilExit = false;
        SchedulePopupHide(eventData);
    }

    private void OnPopupPointerEntered(BaseEventData eventData)
    {
        pointerInsidePopup = true;
        CancelPopupHide();
    }

    private void OnPopupPointerExited(BaseEventData eventData)
    {
        pointerInsidePopup = false;
        SchedulePopupHide(eventData);
    }

    private void OnOpenOptionPointerEntered(BaseEventData eventData) => SetOptionHighlighted(openOptionCard, true);
    private void OnOpenOptionPointerExited(BaseEventData eventData) => SetOptionHighlighted(openOptionCard, false);
    private void OnDeleteOptionPointerEntered(BaseEventData eventData) => SetOptionHighlighted(deleteOptionCard, true);
    private void OnDeleteOptionPointerExited(BaseEventData eventData) => SetOptionHighlighted(deleteOptionCard, false);
    private void OnPropertiesOptionPointerEntered(BaseEventData eventData) => SetOptionHighlighted(propertiesOptionCard, true);
    private void OnPropertiesOptionPointerExited(BaseEventData eventData) => SetOptionHighlighted(propertiesOptionCard, false);

    private void SchedulePopupHide(BaseEventData eventData)
    {
        PointerEventData pointerEvent = eventData as PointerEventData;
        Camera eventCamera = pointerEvent == null ? null : pointerEvent.enterEventCamera;
        CancelPopupHide();
        popupHideRoutine = StartCoroutine(HidePopupAfterPointerLeaves(eventCamera));
    }

    private IEnumerator HidePopupAfterPointerLeaves(Camera eventCamera)
    {
        yield return new WaitForSecondsRealtime(PopupHideDelaySeconds);
        popupHideRoutine = null;
        Vector2 pointerPosition = Input.mousePosition;
        bool stillOverFile = RectTransformUtility.RectangleContainsScreenPoint(missionFileRect, pointerPosition, eventCamera);
        bool stillOverPopup = RectTransformUtility.RectangleContainsScreenPoint(popupRect, pointerPosition, eventCamera);
        if (!pointerInsideMissionFile && !pointerInsidePopup && !stillOverFile && !stillOverPopup)
        {
            SetPopupVisible(false);
        }
    }

    private void CancelPopupHide()
    {
        if (popupHideRoutine != null)
        {
            StopCoroutine(popupHideRoutine);
            popupHideRoutine = null;
        }
    }

    private void SetOptionHighlighted(GameObject optionCard, bool isHighlighted)
    {
        if (optionCard != null) optionCard.SetActive(isHighlighted && popup.activeSelf);
    }

    private void SetPopupVisible(bool isVisible)
    {
        bool shouldShow = isVisible && isMissionTaskAvailable && isMissionFileDownloaded;
        if (popup != null) popup.SetActive(shouldShow);
        if (!shouldShow)
        {
            pointerInsideMissionFile = false;
            pointerInsidePopup = false;
            CancelPopupHide();
            if (openOptionCard != null) openOptionCard.SetActive(false);
            if (deleteOptionCard != null) deleteOptionCard.SetActive(false);
            if (propertiesOptionCard != null) propertiesOptionCard.SetActive(false);
        }
    }

    private void SetMissionFileVisible(bool isVisible)
    {
        if (missionFile != null) missionFile.SetActive(isVisible);
        if (!isVisible) SetPopupVisible(false);
    }

    private void SetThisPCView(bool showHome, bool showMissionFolder)
    {
        if (emptyView != null) emptyView.SetActive(!showHome);
        if (homeView != null) homeView.SetActive(showHome);
        if (folderView != null) folderView.SetActive(showHome);
        if (subFolderView != null) subFolderView.SetActive(showHome && showMissionFolder);
        isMissionFolderOpen = showHome && showMissionFolder;
        SetMissionFileVisible(showHome && showMissionFolder && isMissionTaskAvailable && isMissionFileDownloaded);
        if (!showHome) SetPopupVisible(false);
    }

    private void CloseMissionDialogs()
    {
        SetDialogVisible(wrongDialog, false);
        SetDialogVisible(correctDialog, false);
        SetDialogVisible(inspectDialog, false);
    }

    private void SetDialogVisible(GameObject dialog, bool isVisible)
    {
        if (dialog == null)
        {
            return;
        }

        dialog.SetActive(isVisible);
        if (thisPCDialogRoot == null)
        {
            return;
        }

        bool anyDialogVisible =
            (wrongDialog != null && wrongDialog.activeSelf) ||
            (correctDialog != null && correctDialog.activeSelf) ||
            (inspectDialog != null && inspectDialog.activeSelf);
        thisPCDialogRoot.SetActive(anyDialogVisible);
    }

    private bool IsPointerOverMissionFile()
    {
        return missionFileRect != null &&
               RectTransformUtility.RectangleContainsScreenPoint(missionFileRect, Input.mousePosition, null);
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

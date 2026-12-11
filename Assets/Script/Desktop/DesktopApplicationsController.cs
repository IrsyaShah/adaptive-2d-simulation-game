using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Routes desktop application icons and simulated email-link navigation to in-scene windows.
/// </summary>
public sealed class DesktopApplicationsController : MonoBehaviour
{
    private const int ModalBackdropSortingOrder = 80;
    private const int ModalDialogSortingOrder = 90;
    private const int FeedbackModalSortingOrder = 100;
    private const string ChecklistReviewObjectiveId = "checklist-review";
    private const string ChecklistFinalReviewObjectiveId = "checklist-final-review";
    private const string WindowTitleBarObjectName = "WindowTitleBar";
    private const string WindowObjectName = "Window";

    private Button emailButton;
    private Button browserButton;
    private Button checklistButton;
    private Button messageButton;
    private Button thisPCButton;
    private Button desktopSettingsButton;
    private Button desktopSettingsCloseButton;
    private Button emailCloseButton;
    private Button browserCloseButton;
    private Button messageCloseButton;
    private Button thisPCCloseButton;
    private Button returnToEmailButton;
    private GameObject emailWindow;
    private GameObject emailEmpty;
    private GameObject emailHome;
    private GameObject browserWindow;
    private GameObject browserEmpty;
    private GameObject checklistWindow;
    private GameObject checklistRedBullet;
    private GameObject messageWindow;
    private GameObject messageEmpty;
    private GameObject messageHome;
    private GameObject thisPCWindow;
    private GameObject thisPCEmpty;
    private GameObject thisPCHome;
    private GameObject desktopSettingsWindow;
    private GameObject desktopSettingsShadow;
    private GameObject softwareShadow;
    private GameObject emailDialogRoot;
    private GameObject browserHome;
    private GameObject browserDialogRoot;
    private GameObject browserLoginPanel;
    private GameObject browserWrongDialog;
    private GameObject messageDialogRoot;
    private GameObject thisPCDialogRoot;
    private GameObject simulatedPageView;
    private Transform softwareRoot;
    private GameObject feedbackWindow;
    private GameObject scenarioFeedbackBackdrop;
    private GameObject saveToastWindow;
    private TMP_Text simulatedAddressText;
    private TMP_Text simulatedPageTitleText;
    private TMP_Text simulatedConsequenceText;
    private AdaptiveScenarioController adaptiveScenarioController;
    private ScenarioHintController scenarioHintController;
    private ChecklistController checklistController;
    private MessageScenarioController messageScenarioController;
    private ThisPCScenarioController thisPCScenarioController;
    private PhoneCallScenarioController phoneCallScenarioController;
    private ObjectivesNotificationController objectivesNotificationController;
    private SettingsController desktopSettingsController;
    private bool referencesValid;
    private bool listenersSubscribed;
    private bool browserOverlayMode;
    private bool browserVerificationStarted;

    private void Awake()
    {
        referencesValid = InitializeReferences();
        if (!referencesValid)
        {
            enabled = false;
            return;
        }

        EnsureHintIntroductionControllerIsActive();
        ConfigureWindowInteractions();
        ConfigureModalCanvasSorting();
        SetChecklistRedBulletVisible(false);
        CloseAllApplicationWindows();
        SetWindowVisible(emailEmpty, true);
        SetWindowVisible(emailHome, false);
        SetWindowVisible(browserEmpty, true);
        SetWindowVisible(browserHome, false);
        SetWindowVisible(messageEmpty, true);
        SetWindowVisible(messageHome, false);
        SetWindowVisible(thisPCEmpty, true);
        SetWindowVisible(thisPCHome, false);
        SetWindowVisible(browserLoginPanel, true);
        SetWindowVisible(browserDialogRoot, false);
        SetWindowVisible(browserWrongDialog, false);
        SetWindowVisible(simulatedPageView, false);
        SetSoftwareShadowVisible(false);
        CloseDesktopSettingsDialog();
        UpdateScenarioHintContext();
    }

    private void Start()
    {
        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady ||
            databaseManager.CurrentUserId <= 0 || databaseManager.CurrentRunId <= 0)
        {
            return;
        }

        SaveStatusToastController saveStatusToast = GetComponent<SaveStatusToastController>();
        if (saveStatusToast == null)
        {
            Debug.LogWarning("Desktop entry could not show a session save toast because the controller is missing.", this);
            return;
        }

        saveStatusToast.RunSave(
            databaseManager.SaveCurrentSessionSnapshot,
            OnDesktopEntrySaveCompleted
        );
    }

    private void OnDesktopEntrySaveCompleted(bool saveSucceeded)
    {
        if (!saveSucceeded)
        {
            Debug.LogWarning("The active desktop session snapshot could not be saved.", this);
        }
    }

    private void OnEnable()
    {
        SubscribeToButtons();
    }

    private void OnDisable()
    {
        UnsubscribeFromButtons();
    }



    private bool InitializeReferences()
    {
        Transform canvasTransform = GetComponentInParent<Canvas>()?.transform;
        if (canvasTransform == null)
        {
            canvasTransform = transform.root;
        }

        emailButton = FindButton(canvasTransform, "Icons/Email/EmailButton");
        browserButton = FindButton(canvasTransform, "Icons/Browser/BrowserButton");
        checklistButton = FindButton(canvasTransform, "Icons/Checklist/ChecklistButton");
        messageButton = FindButton(canvasTransform, "Icons/Message/MessageButton");
        thisPCButton = FindButton(canvasTransform, "Icons/ThisPC/ThisPCButton");
        desktopSettingsButton = FindButton(canvasTransform, "Taskbar/Window");
        desktopSettingsCloseButton = FindButton(canvasTransform, "Setting/CloseButton");

        desktopSettingsWindow = FindGameObject(canvasTransform, "Setting");
        desktopSettingsShadow = FindGameObject(canvasTransform, "Shadow");
        desktopSettingsController = desktopSettingsWindow == null
            ? null
            : desktopSettingsWindow.GetComponent<SettingsController>();

        emailWindow = FindGameObject(canvasTransform, "Software/Email");
        emailEmpty = FindGameObject(canvasTransform, "Software/Email/Empty");
        emailHome = FindGameObject(canvasTransform, "Software/Email/Home");
        emailDialogRoot = FindGameObject(canvasTransform, "Software/Email/Home/Inbox/CampusEmail/Dialog");
        browserWindow = FindGameObject(canvasTransform, "Software/Browser");
        browserEmpty = FindGameObject(canvasTransform, "Software/Browser/Empty");
        messageWindow = FindGameObject(canvasTransform, "Software/Message");
        messageEmpty = FindGameObject(canvasTransform, "Software/Message/Empty");
        messageHome = FindGameObject(canvasTransform, "Software/Message/Home");
        messageDialogRoot = FindGameObject(canvasTransform, "Software/Message/Home/Inbox/WorkMessage/Dialog");
        thisPCWindow = FindGameObject(canvasTransform, "Software/ThisPC");
        thisPCEmpty = FindGameObject(canvasTransform, "Software/ThisPC/Empty");
        thisPCHome = FindGameObject(canvasTransform, "Software/ThisPC/Home");
        thisPCDialogRoot = FindGameObject(canvasTransform, "Software/ThisPC/Home/Dialog");
        softwareRoot = canvasTransform.Find("Software");
        feedbackWindow = FindGameObject(canvasTransform, "Software/Feedback");
        scenarioFeedbackBackdrop = FindGameObject(canvasTransform, "ScenarioFeedbackBackdrop");
        saveToastWindow = FindGameObject(canvasTransform, "SaveToast");
        browserHome = FindGameObject(canvasTransform, "Software/Browser/Home");
        browserDialogRoot = FindGameObject(canvasTransform, "Software/Browser/Home/Dialog");
        browserLoginPanel = FindGameObject(canvasTransform, "Software/Browser/Home/Background/LoginPanel");
        browserWrongDialog = FindGameObject(canvasTransform, "Software/Browser/Home/Dialog/Wrong");

        checklistWindow = FindGameObject(canvasTransform, "Software/Checklist");
        checklistRedBullet = FindGameObject(canvasTransform, "Icons/Checklist/ChecklistButton/RedBullet");
        softwareShadow = FindGameObject(canvasTransform, "Software/Shadow");
        checklistController = checklistWindow == null
            ? null
            : checklistWindow.GetComponent<ChecklistController>();
        Transform notificationButtonTransform = canvasTransform.Find("Taskbar/Notification");
        objectivesNotificationController = notificationButtonTransform == null
            ? null
            : notificationButtonTransform.GetComponent<ObjectivesNotificationController>();

        emailCloseButton = FindButton(canvasTransform, "Software/Email/CloseButton");
        browserCloseButton = FindButton(canvasTransform, "Software/Browser/CloseButton");
        messageCloseButton = FindButton(canvasTransform, "Software/Message/CloseButton");
        thisPCCloseButton = FindButton(canvasTransform, "Software/ThisPC/CloseButton");
        simulatedPageView = FindGameObject(canvasTransform, "Software/Browser/SimulatedPageView");
        simulatedAddressText = FindText(canvasTransform, "Software/Browser/SimulatedPageView/AddressText");
        simulatedPageTitleText = FindText(canvasTransform, "Software/Browser/SimulatedPageView/PageTitleText");
        simulatedConsequenceText = FindText(canvasTransform, "Software/Browser/SimulatedPageView/ConsequenceText");
        returnToEmailButton = FindButton(canvasTransform, "Software/Browser/SimulatedPageView/ReturnToEmailButton");
        adaptiveScenarioController = canvasTransform.GetComponent<AdaptiveScenarioController>();
        messageScenarioController = canvasTransform.GetComponent<MessageScenarioController>();
        thisPCScenarioController = canvasTransform.GetComponent<ThisPCScenarioController>();
        phoneCallScenarioController = canvasTransform.GetComponent<PhoneCallScenarioController>();
        Transform scenarioHintTransform = canvasTransform.Find("Taskbar/Sound");
        scenarioHintController = scenarioHintTransform == null
            ? null
            : scenarioHintTransform.GetComponent<ScenarioHintController>();

        if (emailButton == null || browserButton == null || checklistButton == null || messageButton == null || thisPCButton == null ||
            desktopSettingsButton == null || desktopSettingsCloseButton == null ||
            desktopSettingsWindow == null || desktopSettingsShadow == null ||
            emailWindow == null || emailEmpty == null || emailHome == null ||
            browserWindow == null || browserEmpty == null || messageWindow == null ||
            messageEmpty == null || messageHome == null || thisPCWindow == null || thisPCEmpty == null || thisPCHome == null ||
            thisPCDialogRoot == null || messageDialogRoot == null || softwareRoot == null ||
            checklistWindow == null || checklistController == null || messageScenarioController == null || thisPCScenarioController == null ||
            objectivesNotificationController == null ||
            emailCloseButton == null || browserCloseButton == null || messageCloseButton == null || thisPCCloseButton == null ||
            saveToastWindow == null ||
            browserHome == null || browserDialogRoot == null || browserLoginPanel == null || browserWrongDialog == null ||
            emailDialogRoot == null ||
            adaptiveScenarioController == null || scenarioHintController == null)
        {
            Debug.LogError(
                "DesktopApplicationsController requires the Email, Browser, Checklist, and Message applications, " +
                "the Objective Notification and Scenario Hint controllers, and their desktop controls " +
                "under the expected scene paths.", this);
            return false;
        }

        if (checklistRedBullet == null)
        {
            Debug.LogWarning(
                "DesktopApplicationsController could not find the Checklist icon RedBullet at Icons/Checklist/ChecklistButton/RedBullet.",
                this);
        }

        return true;
    }

    private void SubscribeToButtons()
    {
        if (!referencesValid || listenersSubscribed)
        {
            return;
        }

        emailButton.onClick.AddListener(OpenEmail);
        browserButton.onClick.AddListener(OpenBrowserFromDesktopIcon);
        checklistButton.onClick.AddListener(OpenChecklistWindow);
        messageButton.onClick.AddListener(OpenMessage);
        thisPCButton.interactable = true;
        thisPCButton.onClick.AddListener(OpenThisPC);
        desktopSettingsButton.onClick.AddListener(OpenDesktopSettingsDialog);
        desktopSettingsCloseButton.onClick.AddListener(CloseDesktopSettingsDialog);
        emailCloseButton.onClick.AddListener(CloseEmail);
        browserCloseButton.onClick.AddListener(CloseBrowser);
        messageCloseButton.onClick.AddListener(CloseMessage);
        thisPCCloseButton.onClick.AddListener(CloseThisPC);

        if (returnToEmailButton != null)
        {
            returnToEmailButton.onClick.AddListener(ReturnToEmail);
        }

        checklistController.ChecklistCloseRequested -= CloseChecklistWindow;
        checklistController.ChecklistCloseRequested += CloseChecklistWindow;
        checklistController.ChecklistOpened -= OnChecklistOpened;
        checklistController.ChecklistOpened += OnChecklistOpened;
        objectivesNotificationController.ObjectiveNotificationPresented -= OnObjectiveNotificationPresented;
        objectivesNotificationController.ObjectiveNotificationPresented += OnObjectiveNotificationPresented;
        objectivesNotificationController.ObjectivePresentedWithId -= OnObjectivePresentedWithId;
        objectivesNotificationController.ObjectivePresentedWithId += OnObjectivePresentedWithId;
        listenersSubscribed = true;
    }

    private void UnsubscribeFromButtons()
    {
        if (!listenersSubscribed)
        {
            return;
        }

        emailButton.onClick.RemoveListener(OpenEmail);
        browserButton.onClick.RemoveListener(OpenBrowserFromDesktopIcon);
        checklistButton.onClick.RemoveListener(OpenChecklistWindow);
        messageButton.onClick.RemoveListener(OpenMessage);
        thisPCButton.onClick.RemoveListener(OpenThisPC);
        desktopSettingsButton.onClick.RemoveListener(OpenDesktopSettingsDialog);
        desktopSettingsCloseButton.onClick.RemoveListener(CloseDesktopSettingsDialog);
        emailCloseButton.onClick.RemoveListener(CloseEmail);
        browserCloseButton.onClick.RemoveListener(CloseBrowser);
        messageCloseButton.onClick.RemoveListener(CloseMessage);
        thisPCCloseButton.onClick.RemoveListener(CloseThisPC);

        if (returnToEmailButton != null)
        {
            returnToEmailButton.onClick.RemoveListener(ReturnToEmail);
        }

        checklistController.ChecklistCloseRequested -= CloseChecklistWindow;
        checklistController.ChecklistOpened -= OnChecklistOpened;
        objectivesNotificationController.ObjectiveNotificationPresented -= OnObjectiveNotificationPresented;
        objectivesNotificationController.ObjectivePresentedWithId -= OnObjectivePresentedWithId;
        listenersSubscribed = false;
    }

    /// <summary>Activates the Checklist window and opens the view available to the active profile.</summary>
    private void OpenChecklistWindow()
    {
        if (checklistWindow != null && checklistWindow.activeSelf)
        {
            BringWindowToFront(checklistWindow);
            SetChecklistRedBulletVisible(false);
            return;
        }

        ActivateAndFocusWindow(checklistWindow);
        checklistController.OpenChecklist();
    }

    private void OnChecklistOpened()
    {
        SetChecklistRedBulletVisible(false);
    }

    private void OnObjectivePresentedWithId(string objectiveId)
    {
        if (!string.Equals(objectiveId, ChecklistReviewObjectiveId, StringComparison.Ordinal) &&
            !string.Equals(objectiveId, ChecklistFinalReviewObjectiveId, StringComparison.Ordinal))
        {
            return;
        }

        bool checklistIsOpen = checklistWindow != null && checklistWindow.activeInHierarchy;
        SetChecklistRedBulletVisible(!checklistIsOpen);
    }

    private void SetChecklistRedBulletVisible(bool isVisible)
    {
        if (checklistRedBullet != null)
        {
            checklistRedBullet.SetActive(isVisible);
        }
    }

    private void CloseChecklistWindow()
    {
        SetWindowVisible(checklistWindow, false);
        UpdateSoftwareShadowVisibility();
        UpdateScenarioHintContext();
    }

    private void OnObjectiveNotificationPresented()
    {
        if (checklistWindow != null && checklistWindow.activeInHierarchy && checklistController != null)
        {
            checklistController.HandleObjectiveNotificationPresented();
        }
    }

    /// <summary>Opens the Email application and refreshes its profile-gated inbox simulation.</summary>
    public void OpenEmail()
    {
        if (emailWindow != null && emailWindow.activeSelf)
        {
            adaptiveScenarioController.ConsumeEmailTaskStartedNotification();
            BringWindowToFront(emailWindow);
            UpdateScenarioHintContext();
            return;
        }

        adaptiveScenarioController.HandleEmailWindowOpened(browserOverlayMode);
        ActivateAndFocusWindow(emailWindow);
    }

    /// <summary>Opens the Message application and shows its task-aware home or empty view.</summary>
    public void OpenMessage()
    {
        if (messageWindow != null && messageWindow.activeSelf)
        {
            messageScenarioController.RefreshMessageTaskState();
            BringWindowToFront(messageWindow);
            UpdateScenarioHintContext();
            return;
        }

        ActivateAndFocusWindow(messageWindow);
        messageScenarioController.HandleMessageWindowOpened();
    }

    /// <summary>Opens This PC normally using the active profile's available task state.</summary>
    public void OpenThisPC()
    {
        OpenThisPC(false);
    }

    /// <summary>Opens This PC and navigates to the downloaded Message scenario file.</summary>
    public void OpenThisPCMissionFolder()
    {
        OpenThisPC(true);
    }

    private void OpenThisPC(bool openMissionFolder)
    {
        if (thisPCWindow != null && thisPCWindow.activeSelf)
        {
            BringWindowToFront(thisPCWindow);
            thisPCScenarioController.HandleThisPCWindowOpened(openMissionFolder);
            UpdateScenarioHintContext();
            return;
        }

        ActivateAndFocusWindow(thisPCWindow);
        thisPCScenarioController.HandleThisPCWindowOpened(openMissionFolder);
    }

    /// <summary>Closes the This PC application and updates shared desktop window state.</summary>
    public void CloseThisPC()
    {
        SetWindowVisible(thisPCWindow, false);
        UpdateSoftwareShadowVisibility();
        UpdateScenarioHintContext();
    }

    /// <summary>Closes the Message application and updates shared desktop window state.</summary>
    private void CloseMessage()
    {
        SetWindowVisible(messageWindow, false);
        UpdateSoftwareShadowVisibility();
        UpdateScenarioHintContext();
    }


    /// <summary>Opens the Browser in its default empty view.</summary>
    public void OpenBrowser()
    {
        if (browserWindow != null && browserWindow.activeSelf)
        {
            BringWindowToFront(browserWindow);
            UpdateScenarioHintContext();
            return;
        }

        if (!browserOverlayMode)
        {
            if (browserVerificationStarted)
            {
                SetBrowserLoginState();
            }
            else
            {
                SetBrowserEmptyState();
            }
        }

        ActivateAndFocusWindow(browserWindow);
    }

    /// <summary>Opens the Browser verification surface as an overlay while preserving the Email window.</summary>
    public void OpenBrowserForVerification()
    {
        browserVerificationStarted = true;
        browserOverlayMode = true;
        SetBrowserLoginState();
        bool emailWasOpen = emailWindow != null && emailWindow.activeSelf;
        SetWindowVisible(emailWindow, true);
        if (!emailWasOpen)
        {
            adaptiveScenarioController.HandleEmailWindowOpened(true);
        }

        ActivateAndFocusWindow(emailWindow);
        ActivateAndFocusWindow(browserWindow);
    }

    /// <summary>Shows the local Browser sign-in result without navigating externally.</summary>
    public void ShowBrowserVerificationDialog()
    {
        SetBrowserLoginState();
        SetWindowVisible(browserDialogRoot, true);
        SetWindowVisible(browserWrongDialog, true);
        ActivateAndFocusWindow(browserWindow);
    }

    /// <summary>Closes the completed Browser overlay and returns focus to Email when it was opened there.</summary>
    public void CompleteBrowserVerification()
    {
        browserVerificationStarted = false;
        SetWindowVisible(browserDialogRoot, false);
        SetWindowVisible(browserWrongDialog, false);
        SetBrowserEmptyState();
        CloseBrowser();
    }

    private void OpenBrowserFromDesktopIcon()
    {
        OpenBrowser();
    }

    private void SetBrowserLoginState()
    {
        SetWindowVisible(browserDialogRoot, false);
        SetWindowVisible(browserEmpty, false);
        SetWindowVisible(browserHome, true);
        SetWindowVisible(browserLoginPanel, true);
        SetWindowVisible(browserWrongDialog, false);
        SetWindowVisible(simulatedPageView, false);
    }

    private void SetBrowserEmptyState()
    {
        SetWindowVisible(browserDialogRoot, false);
        SetWindowVisible(browserEmpty, true);
        SetWindowVisible(browserHome, false);
        SetWindowVisible(browserWrongDialog, false);
        SetWindowVisible(simulatedPageView, false);
    }



    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame || !HasCompletedDesktopTutorial())
        {
            return;
        }

        if (desktopSettingsWindow != null && desktopSettingsWindow.activeSelf)
        {
            CloseDesktopSettingsDialog();
            return;
        }

        OpenDesktopSettingsDialog();
    }

    private void OpenDesktopSettingsDialog()
    {
        if (!HasCompletedDesktopTutorial() || desktopSettingsWindow == null || desktopSettingsShadow == null)
        {
            return;
        }

        desktopSettingsShadow.transform.SetAsLastSibling();
        desktopSettingsWindow.transform.SetAsLastSibling();
        SetWindowVisible(desktopSettingsShadow, true);
        SetWindowVisible(desktopSettingsWindow, true);

        if (desktopSettingsController == null)
        {
            desktopSettingsController = desktopSettingsWindow.GetComponent<SettingsController>();
        }

        if (desktopSettingsController != null)
        {
            desktopSettingsController.Initialize();
            desktopSettingsCloseButton.onClick.RemoveListener(desktopSettingsController.CloseSettings);
        }
        else
        {
            Debug.LogWarning("Desktop Settings could not refresh because SettingsController is missing on /Canvas/Setting.", this);
        }
    }

    private void CloseDesktopSettingsDialog()
    {
        SetWindowVisible(desktopSettingsWindow, false);
        SetWindowVisible(desktopSettingsShadow, false);
    }

    private static bool HasCompletedDesktopTutorial()
    {
        DatabaseManager databaseManager = DatabaseManager.Instance;
        return databaseManager != null && databaseManager.IsDatabaseReady &&
            databaseManager.CurrentUserId > 0 &&
            databaseManager.HasCompletedDesktopTutorial(databaseManager.CurrentUserId);
    }

    private void LateUpdate()
    {
        UpdateScenarioHintContext();
    }

    private void UpdateScenarioHintContext()
    {
        if (scenarioHintController == null)
        {
            return;
        }

        ScenarioHintContext phoneCallHintContext;
        if (phoneCallScenarioController != null &&
            phoneCallScenarioController.TryGetActiveHintContext(out phoneCallHintContext))
        {
            scenarioHintController.SetHintContext(phoneCallHintContext);
            return;
        }

        GameObject frontmostScenarioWindow = null;
        ScenarioHintContext selectedContext = ScenarioHintContext.Desktop;

        bool isBrowserVerificationActive = browserOverlayMode &&
            browserWindow != null && browserWindow.activeInHierarchy &&
            browserLoginPanel != null && browserLoginPanel.activeInHierarchy;
        ConsiderScenarioHintCandidate(
            emailWindow,
            adaptiveScenarioController != null && adaptiveScenarioController.IsScenarioEmailHomeViewActive,
            ScenarioHintContext.Email,
            ref frontmostScenarioWindow,
            ref selectedContext);
        ConsiderScenarioHintCandidate(
            browserWindow,
            isBrowserVerificationActive,
            ScenarioHintContext.BrowserVerification,
            ref frontmostScenarioWindow,
            ref selectedContext);
        ConsiderScenarioHintCandidate(
            messageWindow,
            messageScenarioController != null && messageScenarioController.IsScenarioHomeViewActive,
            ScenarioHintContext.Message,
            ref frontmostScenarioWindow,
            ref selectedContext);
        ConsiderScenarioHintCandidate(
            thisPCWindow,
            thisPCScenarioController != null && thisPCScenarioController.IsDownloadedMissionFileViewActive,
            ScenarioHintContext.ThisPC,
            ref frontmostScenarioWindow,
            ref selectedContext);

        scenarioHintController.SetHintContext(selectedContext);
    }

    private void ConsiderScenarioHintCandidate(
        GameObject candidateWindow,
        bool isEligible,
        ScenarioHintContext candidateContext,
        ref GameObject frontmostScenarioWindow,
        ref ScenarioHintContext selectedContext)
    {
        if (!isEligible || candidateWindow == null || !candidateWindow.activeInHierarchy ||
            softwareRoot == null || candidateWindow.transform.parent != softwareRoot)
        {
            return;
        }

        if (frontmostScenarioWindow != null &&
            candidateWindow.transform.GetSiblingIndex() <= frontmostScenarioWindow.transform.GetSiblingIndex())
        {
            return;
        }

        frontmostScenarioWindow = candidateWindow;
        selectedContext = candidateContext;
    }

    /// <summary>Shows a fictional in-game page for a scenario link without using external navigation.</summary>
    /// <param name="address">Authored simulated destination on a reserved .invalid domain.</param>
    /// <param name="pageTitle">Title of the fictional page.</param>
    /// <param name="consequenceText">Simulation-only consequence to display.</param>
    public void OpenSimulatedBrowserPage(string address, string pageTitle, string consequenceText)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out Uri parsedAddress) ||
            !string.Equals(parsedAddress.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !(string.Equals(parsedAddress.Host, "invalid", StringComparison.OrdinalIgnoreCase) ||
              parsedAddress.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase)))
        {
            Debug.LogWarning("The simulated browser accepts only authored HTTPS destinations on .invalid domains.", this);
            return;
        }

        if (simulatedPageView == null || simulatedAddressText == null ||
            simulatedPageTitleText == null || simulatedConsequenceText == null)
        {
            Debug.LogWarning("The scene does not contain the optional simulated Browser page controls.", this);
            return;
        }

        browserOverlayMode = false;
        SetWindowVisible(browserEmpty, false);
        SetWindowVisible(browserHome, false);
        simulatedPageView.SetActive(true);
        simulatedAddressText.text = address;
        simulatedPageTitleText.text = pageTitle;
        simulatedConsequenceText.text = consequenceText +
            "\n\nTraining page only. No info is saved.";
        ActivateAndFocusWindow(browserWindow);
    }

    /// <summary>Closes the Email application and discards its uncommitted scenario run.</summary>
    public void CloseEmail()
    {
        SetWindowVisible(emailWindow, false);
        UpdateSoftwareShadowVisibility();
        UpdateScenarioHintContext();
    }

    /// <summary>Shows the scenario outcome as a modal above a dimmed desktop.</summary>
    public void ShowScenarioFeedbackModal()
    {
        if (objectivesNotificationController != null)
        {
            objectivesNotificationController.CloseNotificationPanelFromOutsideClick();
        }

        browserOverlayMode = false;
        CloseAllApplicationWindows();
        SetWindowVisible(scenarioFeedbackBackdrop, true);
        SetWindowVisible(feedbackWindow, true);
        SetSoftwareShadowVisible(false);
        if (feedbackWindow != null)
        {
            feedbackWindow.transform.SetAsLastSibling();
        }

        UpdateScenarioHintContext();
    }

    /// <summary>Dismisses the outcome modal and returns to the unobscured desktop.</summary>
    public void CloseScenarioFeedbackModal()
    {
        SetWindowVisible(feedbackWindow, false);
        SetWindowVisible(scenarioFeedbackBackdrop, false);
        UpdateSoftwareShadowVisibility();
        UpdateScenarioHintContext();
    }

    private void ConfigureModalCanvasSorting()
    {
        Canvas feedbackCanvas = feedbackWindow == null
            ? null
            : feedbackWindow.GetComponent<Canvas>();
        if (feedbackCanvas == null && feedbackWindow != null)
        {
            feedbackCanvas = feedbackWindow.AddComponent<Canvas>();
        }

        if (feedbackCanvas != null)
        {
            feedbackCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            feedbackCanvas.overrideSorting = true;
            feedbackCanvas.sortingOrder = FeedbackModalSortingOrder;
            if (feedbackWindow.GetComponent<GraphicRaycaster>() == null)
            {
                feedbackWindow.AddComponent<GraphicRaycaster>();
            }
        }

        Canvas emailDialogCanvas = emailDialogRoot == null
            ? null
            : emailDialogRoot.GetComponent<Canvas>();

        if (emailDialogCanvas == null && emailDialogRoot != null)
        {
            emailDialogCanvas = emailDialogRoot.AddComponent<Canvas>();
        }

        if (emailDialogCanvas != null)
        {
            emailDialogCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            emailDialogCanvas.overrideSorting = true;
            emailDialogCanvas.sortingOrder = ModalDialogSortingOrder;
            if (emailDialogRoot.GetComponent<GraphicRaycaster>() == null)
            {
                emailDialogRoot.AddComponent<GraphicRaycaster>();
            }
        }
        Canvas messageDialogCanvas = messageDialogRoot == null
            ? null
            : messageDialogRoot.GetComponent<Canvas>();
        if (messageDialogCanvas == null && messageDialogRoot != null)
        {
            messageDialogCanvas = messageDialogRoot.AddComponent<Canvas>();
        }

        if (messageDialogCanvas != null)
        {
            messageDialogCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            messageDialogCanvas.overrideSorting = true;
            messageDialogCanvas.sortingOrder = ModalDialogSortingOrder;
            if (messageDialogRoot.GetComponent<GraphicRaycaster>() == null)
            {
                messageDialogRoot.AddComponent<GraphicRaycaster>();
            }

        }

        Canvas thisPCDialogCanvas = thisPCDialogRoot == null
            ? null
            : thisPCDialogRoot.GetComponent<Canvas>();
        if (thisPCDialogCanvas == null && thisPCDialogRoot != null)
        {
            thisPCDialogCanvas = thisPCDialogRoot.AddComponent<Canvas>();
        }

        if (thisPCDialogCanvas != null)
        {
            thisPCDialogCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            thisPCDialogCanvas.overrideSorting = true;
            thisPCDialogCanvas.sortingOrder = ModalDialogSortingOrder;
            if (thisPCDialogRoot.GetComponent<GraphicRaycaster>() == null)
            {
                thisPCDialogRoot.AddComponent<GraphicRaycaster>();
            }
        }

        Canvas browserDialogCanvas = browserDialogRoot == null
            ? null
            : browserDialogRoot.GetComponent<Canvas>();
        if (browserDialogCanvas == null && browserDialogRoot != null)
        {
            browserDialogCanvas = browserDialogRoot.AddComponent<Canvas>();
        }

        if (browserDialogCanvas != null)
        {
            browserDialogCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            browserDialogCanvas.overrideSorting = true;
            browserDialogCanvas.sortingOrder = ModalDialogSortingOrder;
            if (browserDialogRoot.GetComponent<GraphicRaycaster>() == null)
            {
                browserDialogRoot.AddComponent<GraphicRaycaster>();
            }
        }



        Canvas toastCanvas = saveToastWindow == null
            ? null
            : saveToastWindow.GetComponent<Canvas>();
        if (toastCanvas == null && saveToastWindow != null)
        {
            toastCanvas = saveToastWindow.AddComponent<Canvas>();
        }

        if (toastCanvas != null)
        {
            toastCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            toastCanvas.overrideSorting = true;
            toastCanvas.sortingOrder = 110;
        }
    }

    /// <summary>Closes the Browser application without disabling the desktop.</summary>
    public void CloseBrowser()
    {
        SetWindowVisible(browserWindow, false);
        SetWindowVisible(browserDialogRoot, false);
        if (browserOverlayMode)
        {
            browserOverlayMode = false;
            if (emailWindow != null && emailWindow.activeSelf)
            {
                BringWindowToFront(emailWindow);
            }
        }

        UpdateSoftwareShadowVisibility();
        UpdateScenarioHintContext();
    }



    private void ReturnToEmail()
    {
        ActivateAndFocusWindow(emailWindow);
        // HandleReturnFromSimulatedBrowser performs the verification-aware Email-open callback.
        adaptiveScenarioController.HandleReturnFromSimulatedBrowser();
    }

    /// <summary>Moves an application window to the front of its Software siblings.</summary>
    /// <param name="window">The application window to focus.</param>
    public void BringWindowToFront(GameObject window)
    {
        if (window == null || softwareRoot == null || window.transform.parent != softwareRoot)
        {
            return;
        }

        window.transform.SetAsLastSibling();
        if (feedbackWindow != null && feedbackWindow.activeInHierarchy && feedbackWindow.transform.parent == softwareRoot)
        {
            feedbackWindow.transform.SetAsLastSibling();
        }
    }

    private void ActivateAndFocusWindow(GameObject windowToActivate)
    {
        if (windowToActivate == null)
        {
            return;
        }

        SetWindowVisible(windowToActivate, true);
        SetSoftwareShadowVisible(true);
        BringWindowToFront(windowToActivate);
        UpdateScenarioHintContext();
    }

    /// <summary>Closes open Email, Browser, and Checklist windows without dismissing scenario feedback.</summary>
    public void CloseOpenSoftwareWindows()
    {
        browserOverlayMode = false;
        SetWindowVisible(emailWindow, false);
        SetWindowVisible(browserWindow, false);
        SetWindowVisible(browserDialogRoot, false);
        SetWindowVisible(browserWrongDialog, false);
        SetWindowVisible(checklistWindow, false);
        SetWindowVisible(messageWindow, false);
        SetWindowVisible(thisPCWindow, false);
        SetSoftwareShadowVisible(false);
        UpdateScenarioHintContext();
    }

    private void CloseAllApplicationWindows()
    {
        SetWindowVisible(emailWindow, false);
        SetWindowVisible(browserWindow, false);
        SetWindowVisible(checklistWindow, false);
        SetWindowVisible(messageWindow, false);
        SetWindowVisible(thisPCWindow, false);
        SetWindowVisible(feedbackWindow, false);
        SetWindowVisible(scenarioFeedbackBackdrop, false);
        SetWindowVisible(browserDialogRoot, false);
        SetSoftwareShadowVisible(false);
    }

    private void UpdateSoftwareShadowVisibility()
    {
        bool hasVisibleSoftwareWindow =
            (emailWindow != null && emailWindow.activeSelf) ||
            (browserWindow != null && browserWindow.activeSelf) ||
            (checklistWindow != null && checklistWindow.activeSelf) ||
            (messageWindow != null && messageWindow.activeSelf) ||
            (thisPCWindow != null && thisPCWindow.activeSelf);
        SetSoftwareShadowVisible(hasVisibleSoftwareWindow);
    }

    /// <summary>Shows or hides the fixed Canvas-root dimmer used by software modal dialogs.</summary>
    private void SetSoftwareShadowVisible(bool isVisible)
    {
        SetWindowVisible(softwareShadow, isVisible);
    }

    private void EnsureHintIntroductionControllerIsActive()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        Transform canvasTransform = canvas == null ? transform.root : canvas.rootCanvas.transform;
        Transform hintIntroduction = canvasTransform.Find("HintIntroduction");
        if (hintIntroduction != null && !hintIntroduction.gameObject.activeSelf)
        {
            hintIntroduction.gameObject.SetActive(true);
        }
    }


    private void ConfigureWindowInteractions()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        Transform canvasTransform = canvas == null ? transform.root : canvas.rootCanvas.transform;
        RectTransform desktopBounds = canvasTransform.GetComponent<RectTransform>();
        RectTransform borderTop = FindRectTransform(canvasTransform, "Border/BorderTop");
        RectTransform borderBottom = FindRectTransform(canvasTransform, "Border/BorderBottom");
        RectTransform borderLeft = FindRectTransform(canvasTransform, "Border/BorderLeft");
        RectTransform borderRight = FindRectTransform(canvasTransform, "Border/BorderRight");
        if (desktopBounds == null || borderTop == null || borderBottom == null || borderLeft == null || borderRight == null)
        {
            Debug.LogWarning("Desktop window interactions require the root Canvas RectTransform and all four border bounds.", this);
            return;
        }

        ConfigureWindowFocusHandlers(emailWindow, desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
        ConfigureWindowFocusHandlers(browserWindow, desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
        ConfigureWindowFocusHandlers(checklistWindow, desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
        ConfigureWindowFocusHandlers(messageWindow, desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
        ConfigureWindowFocusHandlers(thisPCWindow, desktopBounds, borderTop, borderBottom, borderLeft, borderRight);

        ConfigureDraggableTitleBar(
            FindWindowTitleBar(canvasTransform, "Email"), emailWindow,
            desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
        ConfigureDraggableTitleBar(
            FindWindowTitleBar(canvasTransform, "Browser"), browserWindow,
            desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
        ConfigureDraggableTitleBar(
            FindWindowTitleBar(canvasTransform, "Checklist"), checklistWindow,
            desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
        ConfigureDraggableTitleBar(
            FindWindowTitleBar(canvasTransform, "Message"), messageWindow,
            desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
        ConfigureDraggableTitleBar(
            FindWindowTitleBar(canvasTransform, "ThisPC"), thisPCWindow,
            desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
    }

    private static Transform FindWindowTitleBar(Transform canvasTransform, string softwareName)
    {
        if (canvasTransform == null)
        {
            return null;
        }

        string softwarePath = "Software/" + softwareName + "/";
        Transform titleBar = canvasTransform.Find(softwarePath + WindowTitleBarObjectName);
        return titleBar != null ? titleBar : canvasTransform.Find(softwarePath + WindowObjectName);
    }

    private void ConfigureWindowFocusHandlers(
        GameObject window,
        RectTransform desktopBounds,
        RectTransform borderTop,
        RectTransform borderBottom,
        RectTransform borderLeft,
        RectTransform borderRight)
    {
        if (window == null)
        {
            return;
        }

        AddWindowFocusHandler(window, window, desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
        Graphic[] windowGraphics = window.GetComponentsInChildren<Graphic>(true);
        foreach (Graphic graphic in windowGraphics)
        {
            if (graphic != null && graphic.gameObject != window)
            {
                AddWindowFocusHandler(graphic.gameObject, window, desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
            }
        }
    }

    private void AddWindowFocusHandler(
        GameObject target,
        GameObject window,
        RectTransform desktopBounds,
        RectTransform borderTop,
        RectTransform borderBottom,
        RectTransform borderLeft,
        RectTransform borderRight)
    {
        if (target == null || window == null || desktopBounds == null)
        {
            return;
        }

        RectTransform windowRoot = window.GetComponent<RectTransform>();
        if (windowRoot == null)
        {
            return;
        }

        DraggableDesktopWindow focusHandler = target.GetComponent<DraggableDesktopWindow>() ??
            target.AddComponent<DraggableDesktopWindow>();
        focusHandler.Configure(
            windowRoot, desktopBounds, borderTop, borderBottom, borderLeft, borderRight, this, false);
    }

    private void ConfigureDraggableTitleBar(
        Transform titleBar,
        GameObject window,
        RectTransform desktopBounds,
        RectTransform borderTop,
        RectTransform borderBottom,
        RectTransform borderLeft,
        RectTransform borderRight)
    {
        if (titleBar == null)
        {
            Debug.LogWarning("A desktop window title bar is missing from its expected scene path.", this);
            return;
        }

        RectTransform windowRoot = window == null ? null : window.GetComponent<RectTransform>();
        if (windowRoot == null || desktopBounds == null)
        {
            Debug.LogWarning("A desktop window or desktop bounds RectTransform is missing for dragging.", this);
            return;
        }

        ConfigureDragHandler(
            titleBar.gameObject, windowRoot, desktopBounds, borderTop, borderBottom, borderLeft, borderRight);

        Graphic[] titleBarGraphics = titleBar.GetComponentsInChildren<Graphic>(true);
        for (int index = 0; index < titleBarGraphics.Length; index++)
        {
            Graphic graphic = titleBarGraphics[index];
            if (graphic != null)
            {
                ConfigureDragHandler(
                    graphic.gameObject, windowRoot, desktopBounds, borderTop, borderBottom, borderLeft, borderRight);
            }
        }
    }

    private void ConfigureDragHandler(
        GameObject target,
        RectTransform windowRoot,
        RectTransform desktopBounds,
        RectTransform borderTop,
        RectTransform borderBottom,
        RectTransform borderLeft,
        RectTransform borderRight)
    {
        DraggableDesktopWindow draggableWindow = target.GetComponent<DraggableDesktopWindow>() ??
            target.AddComponent<DraggableDesktopWindow>();
        draggableWindow.Configure(
            windowRoot, desktopBounds, borderTop, borderBottom, borderLeft, borderRight, this, true);
    }

    private static RectTransform FindRectTransform(Transform root, string relativePath)
    {
        Transform target = root == null ? null : root.Find(relativePath);
        return target == null ? null : target.GetComponent<RectTransform>();
    }


    private static void SetWindowVisible(GameObject window, bool isVisible)
    {
        if (window != null && window.activeSelf != isVisible)
        {
            window.SetActive(isVisible);
        }
    }

    private static Button FindButton(Transform root, string relativePath)
    {
        Transform target = root == null ? null : root.Find(relativePath);
        return target == null ? null : target.GetComponent<Button>();
    }

    private static TMP_Text FindText(Transform root, string relativePath)
    {
        Transform target = root == null ? null : root.Find(relativePath);
        return target == null ? null : target.GetComponent<TMP_Text>();
    }

    private static GameObject FindGameObject(Transform root, string relativePath)
    {
        Transform target = root == null ? null : root.Find(relativePath);
        return target == null ? null : target.gameObject;
    }
}

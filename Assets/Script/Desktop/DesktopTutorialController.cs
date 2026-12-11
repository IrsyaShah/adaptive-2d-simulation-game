using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class DesktopTutorialController : MonoBehaviour
{
    private const int TutorialStepCount = 3;
    private const string TutorialCardPath = "TutorialCard";
    private const string ReadyCardPath = "ReadyCard";

    /// <summary>
    /// Raised after the selected profile's desktop tutorial completion is saved successfully.
    /// </summary>
    public event Action TutorialCompleted;

    [Header("Tutorial Copy")]
    [Tooltip("Title shown for each highlighted desktop area, in tutorial order.")]
    [SerializeField] private string[] stepTitles =
    {
        "Welcome to your desktop!",
        "This is the taskbar.",
        "Make It Your Way!"
    };

    [Tooltip("Description shown for each highlighted desktop area, in tutorial order.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] stepDescriptions =
    {
        "You can open applications by selecting their desktop icons.",
        "You can access applications and system controls from here.",
        "Adjust your volume and revisit the tutorial whenever you need."
    };

    [Tooltip("Darkness applied outside the highlighted area. Zero is clear; one is black.")]
    [SerializeField, Range(0f, 1f)] private float dimmerAlpha = 0.78f;

    [Tooltip("Extra space in canvas pixels between the target anchor and the spotlight edge.")]
    [SerializeField, Min(0f)] private float spotlightPadding = 16f;

    [Tooltip("Thickness in canvas pixels for the cyan spotlight border.")]
    [SerializeField, Min(1f)] private float focusBorderThickness = 4f;

    private CanvasGroup overlayGroup;
    private RectTransform canvasRect;
    private RectTransform focusFrame;
    private RectTransform focusInputBlocker;
    private RectTransform[] focusBorderRects;
    private RectTransform[] dimmerRects;
    private Image[] dimmerImages;
    private RectTransform[] stepTargets;
    private GameObject tutorialCard;
    private GameObject readyCard;
    private GameObject notificationPanel;
    private ObjectivesNotificationController objectivesNotificationController;
    private TMP_Text stepTitleText;
    private TMP_Text stepDescriptionText;
    private TMP_Text stepCounterText;
    private Button nextButton;
    private Button skipButton;
    private Button continueButton;
    private int currentStepIndex;
    private bool isSavePending;

    private void Awake()
    {
        if (!InitializeReferences())
        {
            HideOverlay();
            enabled = false;
            return;
        }

        BindButtonEvents();
        readyCard.SetActive(false);
        tutorialCard.SetActive(false);
        notificationPanel.SetActive(false);
        HideOverlay();
    }

    private void Start()
    {
        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null ||
            !databaseManager.IsDatabaseReady ||
            databaseManager.CurrentUserId <= 0)
        {
            Debug.LogWarning(
                "Desktop tutorial was not shown because no selected player profile is available.",
                this
            );
            return;
        }

        // Tutorial visibility is based on this profile's saved completion state.

        if (databaseManager.HasCompletedDesktopTutorial(databaseManager.CurrentUserId))
        {
            return;
        }

        ShowStep(0);
    }

    /// <summary>
    /// Advances to the next desktop tutorial step or displays the completion card.
    /// </summary>
    public void ShowNextStep()
    {
        if (isSavePending)
        {
            return;
        }

        if (currentStepIndex + 1 < TutorialStepCount)
        {
            ShowStep(currentStepIndex + 1);
            return;
        }

        ShowReadyCard();
    }

    /// <summary>
    /// Skips the tutorial and records the choice for the selected player profile.
    /// </summary>
    public void SkipTutorial()
    {
        CompleteTutorialForCurrentProfile();
    }

    /// <summary>
    /// Completes the tutorial after the player confirms the ready card.
    /// </summary>
    public void FinishTutorial()
    {
        CompleteTutorialForCurrentProfile();
    }

    private bool InitializeReferences()
    {
        overlayGroup = GetComponent<CanvasGroup>();
        canvasRect = transform.parent as RectTransform;

        Transform tutorialCardTransform = transform.Find(TutorialCardPath);
        Transform readyCardTransform = transform.Find(ReadyCardPath);
        Transform anchorsTransform = transform.Find("Anchors");
        Transform rootCanvasTransform = transform.parent;
        Canvas canvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = canvas == null ? null : canvas.rootCanvas;
        if (rootCanvas != null)
        {
            rootCanvasTransform = rootCanvas.transform;
        }

        Transform notificationTransform = rootCanvasTransform == null
            ? null
            : rootCanvasTransform.Find("Notification");
        Transform taskbarNotificationTransform = rootCanvasTransform == null
            ? null
            : rootCanvasTransform.Find("Taskbar/Notification");
        Transform focusFrameTransform = transform.Find("FocusFrame");
        Transform focusInputBlockerTransform = transform.Find("FocusInputBlocker");

        if (overlayGroup == null ||
            canvasRect == null ||
            tutorialCardTransform == null ||
            readyCardTransform == null ||
            anchorsTransform == null ||
            notificationTransform == null ||
            focusFrameTransform == null ||
            focusInputBlockerTransform == null)
        {
            Debug.LogError("DesktopTutorial is missing required root or child references.", this);
            return false;
        }

        tutorialCard = tutorialCardTransform.gameObject;
        readyCard = readyCardTransform.gameObject;
        notificationPanel = notificationTransform.gameObject;
        objectivesNotificationController = taskbarNotificationTransform == null
            ? null
            : taskbarNotificationTransform.GetComponent<ObjectivesNotificationController>();
        if (objectivesNotificationController == null)
        {
            Debug.LogWarning(
                "Desktop tutorial could not find ObjectivesNotificationController at " +
                "/Canvas/Taskbar/Notification; its red-bullet cue will be unavailable.",
                this
            );
        }

        focusFrame = focusFrameTransform as RectTransform;
        focusInputBlocker = focusInputBlockerTransform as RectTransform;
        string[] borderNames = { "Top", "Bottom", "Left", "Right" };
        focusBorderRects = new RectTransform[borderNames.Length];
        for (int index = 0; index < borderNames.Length; index++)
        {
            focusBorderRects[index] = focusFrameTransform.Find(borderNames[index]) as RectTransform;
        }

        stepTargets = new RectTransform[TutorialStepCount];
        stepTargets[0] = anchorsTransform.Find("IconAreaAnchor") as RectTransform;
        stepTargets[1] = anchorsTransform.Find("NotificationAreaAnchor") as RectTransform;
        stepTargets[2] = anchorsTransform.Find("SettingAreaAnchor") as RectTransform;

        dimmerRects = new RectTransform[4];
        dimmerImages = new Image[4];
        string[] dimmerNames = { "DimmerTop", "DimmerBottom", "DimmerLeft", "DimmerRight" };
        for (int index = 0; index < dimmerNames.Length; index++)
        {
            Transform dimmerTransform = transform.Find(dimmerNames[index]);
            if (dimmerTransform == null)
            {
                Debug.LogError("DesktopTutorial is missing " + dimmerNames[index] + ".", this);
                return false;
            }

            dimmerRects[index] = dimmerTransform as RectTransform;
            dimmerImages[index] = dimmerTransform.GetComponent<Image>();
        }

        Transform tutorialContent = tutorialCardTransform.Find("Content");
        Transform readyContent = readyCardTransform.Find("Content");
        if (tutorialContent == null || readyContent == null)
        {
            Debug.LogError("DesktopTutorial cards require a Content child.", this);
            return false;
        }

        stepTitleText = FindText(tutorialContent, "Title");
        stepDescriptionText = FindText(tutorialContent, "Description");
        stepCounterText = FindText(tutorialContent, "StepCounter");
        nextButton = FindButton(tutorialContent, "NextButton");
        skipButton = FindButton(tutorialContent, "SkipButton");
        continueButton = FindButton(readyContent, "ContinueButton");

        if (focusFrame == null ||
            focusInputBlocker == null ||
            focusBorderRects[0] == null ||
            focusBorderRects[1] == null ||
            focusBorderRects[2] == null ||
            focusBorderRects[3] == null ||
            dimmerRects[0] == null ||
            dimmerRects[1] == null ||
            dimmerRects[2] == null ||
            dimmerRects[3] == null ||
            dimmerImages[0] == null ||
            dimmerImages[1] == null ||
            dimmerImages[2] == null ||
            dimmerImages[3] == null ||
            stepTargets[0] == null ||
            stepTargets[1] == null ||
            stepTargets[2] == null ||
            stepTitleText == null ||
            stepDescriptionText == null ||
            stepCounterText == null ||
            nextButton == null ||
            skipButton == null ||
            continueButton == null)
        {
            Debug.LogError("DesktopTutorial is missing one or more required UI components.", this);
            return false;
        }

        return true;
    }

    private void BindButtonEvents()
    {
        nextButton.onClick.AddListener(ShowNextStep);
        skipButton.onClick.AddListener(SkipTutorial);
        continueButton.onClick.AddListener(FinishTutorial);
    }

    private void ShowStep(int stepIndex)
    {
        currentStepIndex = Mathf.Clamp(stepIndex, 0, TutorialStepCount - 1);
        tutorialCard.SetActive(true);
        readyCard.SetActive(false);
        notificationPanel.SetActive(currentStepIndex == 1);
        if (objectivesNotificationController != null)
        {
            objectivesNotificationController.SetTutorialNotificationCueVisible(currentStepIndex == 1);
        }

        stepTitleText.text = GetStepCopy(stepTitles, currentStepIndex, "Desktop guide");
        stepDescriptionText.text = GetStepCopy(stepDescriptions, currentStepIndex, string.Empty);
        stepCounterText.text = "Step " + (currentStepIndex + 1) + " of " + TutorialStepCount;

        UpdateSpotlight(stepTargets[currentStepIndex]);
        ShowOverlay();
    }

    private void ShowReadyCard()
    {
        tutorialCard.SetActive(false);
        readyCard.SetActive(true);
        notificationPanel.SetActive(false);
        if (objectivesNotificationController != null)
        {
            objectivesNotificationController.SetTutorialNotificationCueVisible(false);
        }

        UpdateSpotlight(null);
        ShowOverlay();
    }

    private void UpdateSpotlight(RectTransform target)
    {
        if (target == null)
        {
            SetRect(dimmerRects[0], 0f, 0f, canvasRect.rect.width, canvasRect.rect.height);
            SetRect(dimmerRects[1], 0f, 0f, 0f, 0f);
            SetRect(dimmerRects[2], 0f, 0f, 0f, 0f);
            SetRect(dimmerRects[3], 0f, 0f, 0f, 0f);
            focusFrame.gameObject.SetActive(false);
            focusInputBlocker.gameObject.SetActive(false);
            return;
        }

        Vector3[] worldCorners = new Vector3[4];
        target.GetWorldCorners(worldCorners);
        Vector3 bottomLeft = canvasRect.InverseTransformPoint(worldCorners[0]);
        Vector3 topRight = canvasRect.InverseTransformPoint(worldCorners[2]);

        float halfWidth = canvasRect.rect.width * 0.5f;
        float halfHeight = canvasRect.rect.height * 0.5f;
        float targetLeft = bottomLeft.x - spotlightPadding;
        float targetRight = topRight.x + spotlightPadding;
        float targetBottom = bottomLeft.y - spotlightPadding;
        float targetTop = topRight.y + spotlightPadding;
        float targetCenterX = (targetLeft + targetRight) * 0.5f;
        float targetCenterY = (targetBottom + targetTop) * 0.5f;

        SetRect(
            dimmerRects[0],
            0f,
            (targetTop + halfHeight) * 0.5f,
            canvasRect.rect.width,
            Mathf.Max(0f, halfHeight - targetTop)
        );
        SetRect(
            dimmerRects[1],
            0f,
            (-halfHeight + targetBottom) * 0.5f,
            canvasRect.rect.width,
            Mathf.Max(0f, targetBottom + halfHeight)
        );
        SetRect(
            dimmerRects[2],
            (-halfWidth + targetLeft) * 0.5f,
            targetCenterY,
            Mathf.Max(0f, targetLeft + halfWidth),
            Mathf.Max(0f, targetTop - targetBottom)
        );
        SetRect(
            dimmerRects[3],
            (targetRight + halfWidth) * 0.5f,
            targetCenterY,
            Mathf.Max(0f, halfWidth - targetRight),
            Mathf.Max(0f, targetTop - targetBottom)
        );

        float targetWidth = Mathf.Max(0f, targetRight - targetLeft);
        float targetHeight = Mathf.Max(0f, targetTop - targetBottom);
        SetRect(focusFrame, targetCenterX, targetCenterY, targetWidth, targetHeight);
        SetRect(focusInputBlocker, targetCenterX, targetCenterY, targetWidth, targetHeight);
        SetRect(
            focusBorderRects[0],
            0f,
            targetHeight * 0.5f - focusBorderThickness * 0.5f,
            targetWidth,
            focusBorderThickness
        );
        SetRect(
            focusBorderRects[1],
            0f,
            -targetHeight * 0.5f + focusBorderThickness * 0.5f,
            targetWidth,
            focusBorderThickness
        );
        SetRect(
            focusBorderRects[2],
            -targetWidth * 0.5f + focusBorderThickness * 0.5f,
            0f,
            focusBorderThickness,
            targetHeight
        );
        SetRect(
            focusBorderRects[3],
            targetWidth * 0.5f - focusBorderThickness * 0.5f,
            0f,
            focusBorderThickness,
            targetHeight
        );
        focusFrame.gameObject.SetActive(true);
        focusInputBlocker.gameObject.SetActive(true);
    }

    private void SetRect(
        RectTransform rectTransform,
        float anchoredX,
        float anchoredY,
        float width,
        float height)
    {
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = new Vector2(anchoredX, anchoredY);
        rectTransform.sizeDelta = new Vector2(width, height);
    }

    private void ShowOverlay()
    {
        for (int index = 0; index < dimmerImages.Length; index++)
        {
            Color dimmerColor = dimmerImages[index].color;
            dimmerColor.a = dimmerAlpha;
            dimmerImages[index].color = dimmerColor;
        }

        overlayGroup.alpha = 1f;
        overlayGroup.interactable = true;
        overlayGroup.blocksRaycasts = true;
    }

    private void HideOverlay()
    {
        if (overlayGroup == null)
        {
            return;
        }

        overlayGroup.alpha = 0f;
        overlayGroup.interactable = false;
        overlayGroup.blocksRaycasts = false;
    }

    private void CompleteTutorialForCurrentProfile()
    {
        if (isSavePending)
        {
            return;
        }

        notificationPanel.SetActive(false);
        if (objectivesNotificationController != null)
        {
            objectivesNotificationController.SetTutorialNotificationCueVisible(false);
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady || databaseManager.CurrentUserId <= 0)
        {
            Debug.LogWarning("Tutorial completion could not be saved because no profile is selected.", this);
            return;
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = canvas == null ? null : canvas.rootCanvas;
        SaveStatusToastController saveStatusToast = rootCanvas == null
            ? null
            : rootCanvas.GetComponent<SaveStatusToastController>();
        if (saveStatusToast == null)
        {
            Debug.LogError("Tutorial completion requires a SaveStatusToastController on the root Canvas.", this);
            return;
        }

        int userId = databaseManager.CurrentUserId;
        isSavePending = true;
        SetTutorialCompletionButtonsInteractable(false);
        saveStatusToast.RunSave(
            () => databaseManager.MarkDesktopTutorialCompleted(userId),
            OnTutorialSaveCompleted,
            SaveToastMilestone.DesktopTutorialCompletion
        );
    }

    private void OnTutorialSaveCompleted(bool completionSaved)
    {
        isSavePending = false;
        SetTutorialCompletionButtonsInteractable(true);

        if (!completionSaved)
        {
            Debug.LogWarning(
                "Tutorial completion could not be saved. You can retry from the ready card.",
                this
            );
            return;
        }

        tutorialCard.SetActive(false);
        readyCard.SetActive(false);
        HideOverlay();
        TutorialCompleted?.Invoke();
    }

    private void SetTutorialCompletionButtonsInteractable(bool interactable)
    {
        if (continueButton != null)
        {
            continueButton.interactable = interactable;
        }

        if (skipButton != null)
        {
            skipButton.interactable = interactable;
        }
    }

    private static TMP_Text FindText(Transform parent, string childName)
    {
        Transform textTransform = parent.Find(childName);
        return textTransform == null ? null : textTransform.GetComponent<TMP_Text>();
    }

    private static Button FindButton(Transform parent, string childName)
    {
        Transform buttonTransform = parent.Find(childName);
        return buttonTransform == null ? null : buttonTransform.GetComponent<Button>();
    }

    private static string GetStepCopy(string[] copy, int index, string fallback)
    {
        if (copy == null || index < 0 || index >= copy.Length || string.IsNullOrWhiteSpace(copy[index]))
        {
            return fallback;
        }

        return copy[index];
    }
}

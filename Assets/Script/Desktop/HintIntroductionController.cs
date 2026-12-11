using System.Collections;

using UnityEngine;
using UnityEngine.UI;

/// <summary>Introduces the taskbar hint control independently from the desktop tutorial.</summary>
public sealed class HintIntroductionController : MonoBehaviour
{
    private const string CompletedPreferencePrefix = "HintIntroduction.Completed.";
    private const string SeenSessionPreferencePrefix = "HintIntroduction.SeenSession.";
    private const string ContinueButtonName = "ContinueButton";
    private const float IntroductionDelaySeconds = 1f;

    private CanvasGroup overlayGroup;
    private RectTransform overlayRect;
    private RectTransform focusFrame;
    private RectTransform[] dimmerRects;
    private Button continueButton;
    private ChecklistController checklistController;
    private SaveStatusToastController saveStatusToastController;
    private ScenarioHintController scenarioHintController;
    private RectTransform soundTarget;
    private Coroutine introductionDelayCoroutine;
    private int introductionDelayUserId;
    private int introductionDelayRunId;
    private bool hasShownIntroductionThisSession;

    /// <summary>Raised after the current profile completes the hint introduction.</summary>
    public event System.Action IntroductionCompleted;

    /// <summary>True when the current profile has continued past the hint introduction.</summary>
    public bool IsCompletedForCurrentProfile
    {
        get
        {
            return TryGetCompletionPreferenceKey(out string preferenceKey) &&
                   PlayerPrefs.GetInt(preferenceKey, 0) == 1;
        }
    }

    /// <summary>True when the current profile has previously seen the hint introduction.</summary>
    public bool HasSeenIntroductionForCurrentProfile
    {
        get
        {
            return IsCompletedForCurrentProfile ||
                   (TryGetSeenRunPreferenceKey(out string preferenceKey, out _) &&
                    PlayerPrefs.GetInt(preferenceKey, 0) > 0);
        }
    }

    private void Awake()
    {
        ResolveReferences();
        HideOverlay();
    }

    private void OnEnable()
    {
        SubscribeToChecklistCompletion();
        if (continueButton != null)
        {
            continueButton.onClick.RemoveListener(ContinueIntroduction);
            continueButton.onClick.AddListener(ContinueIntroduction);
        }
    }

    private void Start()
    {
        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return;
        }

        if (!databaseManager.HasCompletedPreTest(databaseManager.CurrentUserId))
        {
            SetHintControlVisible(false);
            SetHintAccessEnabled(false);
            HideOverlay();
            return;
        }

        RestoreSavedHintState();
        bool wasCompletedBeforeRestore = IsCompletedForCurrentProfile;
        bool hasSeenIntroduction = HasSeenIntroductionForCurrentProfile;
        if (hasSeenIntroduction && TryGetCompletionPreferenceKey(out string completionPreferenceKey))
        {
            PlayerPrefs.SetInt(completionPreferenceKey, 1);
            PlayerPrefs.Save();
        }

        bool hasContinued = IsCompletedForCurrentProfile;
        SetHintControlVisible(hasContinued);
        SetHintAccessEnabled(hasContinued);
        if (hasContinued)
        {
            StopIntroductionDelay();
            HideOverlay();
            if (hasSeenIntroduction && !wasCompletedBeforeRestore)
            {
                IntroductionCompleted?.Invoke();
            }

            return;
        }

        BeginIntroduction();
    }

    private void OnDisable()
    {
        StopIntroductionDelay();
        if (checklistController != null)
        {
            checklistController.PreTestCompleted -= HandlePreTestCompleted;
        }

        if (continueButton != null)
        {
            continueButton.onClick.RemoveListener(ContinueIntroduction);
        }
    }

    private void LateUpdate()
    {
        if (overlayGroup != null && overlayGroup.alpha > 0f)
        {
            UpdateSpotlight();
        }
    }

    /// <summary>Begins or resumes the delayed introduction when the current profile completed the pre-test.</summary>
    public void BeginIntroduction()
    {
        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager) ||
            !databaseManager.HasCompletedPreTest(databaseManager.CurrentUserId))
        {
            SetHintControlVisible(false);
            SetHintAccessEnabled(false);
            return;
        }

        if (IsCompletedForCurrentProfile)
        {
            StopIntroductionDelay();
            RestoreSavedHintState();
            SetHintControlVisible(true);
            SetHintAccessEnabled(true);
            HideOverlay();
            return;
        }

        if (hasShownIntroductionThisSession)
        {
            return;
        }

        SetHintControlVisible(false);
        SetHintAccessEnabled(false);
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        if (overlayGroup == null || overlayRect == null || focusFrame == null || saveStatusToastController == null)
        {
            ResolveReferences();
        }

        CloseChecklistWindow();

        if (overlayGroup == null || overlayRect == null || focusFrame == null)
        {
            Debug.LogError("HintIntroduction is missing its overlay or spotlight UI references.", this);
            return;
        }

        if ((overlayGroup.alpha > 0f && overlayGroup.interactable) || introductionDelayCoroutine != null)
        {
            return;
        }

        introductionDelayUserId = databaseManager.CurrentUserId;
        introductionDelayRunId = databaseManager.CurrentRunId;
        introductionDelayCoroutine = StartCoroutine(ShowIntroductionAfterDelay(
            introductionDelayUserId,
            introductionDelayRunId));
    }

    private IEnumerator ShowIntroductionAfterDelay(int expectedUserId, int expectedRunId)
    {
        while (saveStatusToastController != null && saveStatusToastController.IsToastActive)
        {
            yield return null;
        }

        yield return new WaitForSecondsRealtime(IntroductionDelaySeconds);
        introductionDelayCoroutine = null;
        introductionDelayUserId = 0;
        introductionDelayRunId = 0;

        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager) ||
            databaseManager.CurrentUserId != expectedUserId ||
            databaseManager.CurrentRunId != expectedRunId ||
            expectedRunId <= 0 ||
            !databaseManager.HasCompletedPreTest(expectedUserId) ||
            IsCompletedForCurrentProfile)
        {
            SetHintControlVisible(false);
            SetHintAccessEnabled(false);
            HideOverlay();
            yield break;
        }

        if (overlayGroup == null || overlayRect == null || focusFrame == null)
        {
            Debug.LogError("HintIntroduction is missing its overlay or spotlight UI references.", this);
            SetHintControlVisible(false);
            SetHintAccessEnabled(false);
            HideOverlay();
            yield break;
        }

        RestoreSavedHintState();
        SetHintControlVisible(true);
        SetHintAccessEnabled(false);
        UpdateSpotlight();
        overlayGroup.alpha = 1f;
        overlayGroup.interactable = true;
        overlayGroup.blocksRaycasts = true;
        hasShownIntroductionThisSession = true;

        string seenSessionPreferenceKey = SeenSessionPreferencePrefix + expectedUserId;
        PlayerPrefs.SetInt(seenSessionPreferenceKey, expectedRunId);
        PlayerPrefs.Save();
    }

    private void StopIntroductionDelay()
    {
        if (introductionDelayCoroutine == null)
        {
            return;
        }

        StopCoroutine(introductionDelayCoroutine);
        introductionDelayCoroutine = null;
        introductionDelayUserId = 0;
        introductionDelayRunId = 0;
    }

    private void HandlePreTestCompleted()
    {
        CloseChecklistWindow();
        BeginIntroduction();
    }

    private void ContinueIntroduction()
    {
        if (!TryGetCompletionPreferenceKey(out string preferenceKey))
        {
            Debug.LogWarning("Hint introduction could not be saved because no current profile is available.", this);
            return;
        }

        RestoreSavedHintState();
        PlayerPrefs.SetInt(preferenceKey, 1);
        PlayerPrefs.Save();
        SetHintControlVisible(true);
        SetHintAccessEnabled(true);
        HideOverlay();
        IntroductionCompleted?.Invoke();
    }

    private void ResolveReferences()
    {
        Transform canvasTransform = transform.parent;
        if (canvasTransform == null)
        {
            canvasTransform = transform.root;
        }

        overlayGroup = GetComponent<CanvasGroup>();
        overlayRect = transform as RectTransform;
        focusFrame = transform.Find("FocusFrame") as RectTransform;
        Canvas canvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = canvas == null ? null : canvas.rootCanvas;
        saveStatusToastController = rootCanvas == null
            ? null
            : rootCanvas.GetComponent<SaveStatusToastController>();
        soundTarget = FindSoundTarget(canvasTransform) as RectTransform;
        if (soundTarget != null)
        {
            scenarioHintController = soundTarget.GetComponent<ScenarioHintController>();
        }

        Transform checklistTransform = FindChecklistTransform(canvasTransform);
        checklistController = checklistTransform == null
            ? FindAnyObjectByType<ChecklistController>(FindObjectsInactive.Include)
            : checklistTransform.GetComponent<ChecklistController>();

        string[] dimmerNames = { "DimmerTop", "DimmerBottom", "DimmerLeft", "DimmerRight" };
        dimmerRects = new RectTransform[dimmerNames.Length];
        for (int index = 0; index < dimmerNames.Length; index++)
        {
            dimmerRects[index] = transform.Find(dimmerNames[index]) as RectTransform;
        }

        Transform card = transform.Find("Card");
        if (card != null)
        {
            Transform buttonTransform = card.Find(ContinueButtonName);
            continueButton = buttonTransform == null ? null : buttonTransform.GetComponent<Button>();
        }
    }

    private void SubscribeToChecklistCompletion()
    {
        if (checklistController == null)
        {
            Transform canvasTransform = transform.parent == null ? transform.root : transform.parent;
            Transform checklistTransform = FindChecklistTransform(canvasTransform);
            checklistController = checklistTransform == null
                ? FindAnyObjectByType<ChecklistController>(FindObjectsInactive.Include)
                : checklistTransform.GetComponent<ChecklistController>();
        }

        if (checklistController != null)
        {
            checklistController.PreTestCompleted -= HandlePreTestCompleted;
            checklistController.PreTestCompleted += HandlePreTestCompleted;
        }
    }

    private void CloseChecklistWindow()
    {
        if (checklistController != null)
        {
            checklistController.CloseChecklist();
            return;
        }

        Transform canvasTransform = transform.parent == null ? transform.root : transform.parent;
        Transform checklistTransform = FindChecklistTransform(canvasTransform);
        if (checklistTransform != null)
        {
            checklistTransform.gameObject.SetActive(false);
        }
    }

    private void RestoreSavedHintState()
    {
        EnsureScenarioHintController();
        if (scenarioHintController == null)
        {
            Debug.LogWarning("HintIntroduction could not find ScenarioHintController on /Canvas/Taskbar/Sound.", this);
            return;
        }

        scenarioHintController.RestoreSavedHintState();
    }

    private void SetHintAccessEnabled(bool enabled)
    {
        EnsureScenarioHintController();
        if (scenarioHintController != null)
        {
            scenarioHintController.SetHintAccessEnabled(enabled);
        }
        else
        {
            Debug.LogWarning("HintIntroduction could not find ScenarioHintController on /Canvas/Taskbar/Sound.", this);
        }
    }

    private void SetHintControlVisible(bool visible)
    {
        EnsureScenarioHintController();
        if (scenarioHintController != null)
        {
            scenarioHintController.SetHintControlVisible(visible);
        }
        else
        {
            Debug.LogWarning("HintIntroduction could not find ScenarioHintController on /Canvas/Taskbar/Sound.", this);
        }
    }

    private void EnsureScenarioHintController()
    {
        if (scenarioHintController != null)
        {
            return;
        }

        Transform canvasTransform = transform.parent == null ? transform.root : transform.parent;
        Transform soundTransform = FindSoundTarget(canvasTransform);
        scenarioHintController = soundTransform == null
            ? null
            : soundTransform.GetComponent<ScenarioHintController>();
    }

    private void UpdateSpotlight()
    {
        if (overlayRect == null || focusFrame == null || dimmerRects == null ||
            overlayRect.rect.width <= 0f || overlayRect.rect.height <= 0f)
        {
            return;
        }

        Vector3[] focusWorldCorners = new Vector3[4];
        focusFrame.GetWorldCorners(focusWorldCorners);
        Vector2 focusMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 focusMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int index = 0; index < focusWorldCorners.Length; index++)
        {
            Vector3 localCorner = overlayRect.InverseTransformPoint(focusWorldCorners[index]);
            Vector2 localPoint = new Vector2(localCorner.x, localCorner.y);
            focusMin = Vector2.Min(focusMin, localPoint);
            focusMax = Vector2.Max(focusMax, localPoint);
        }

        Rect canvasBounds = overlayRect.rect;
        focusMin.x = Mathf.Clamp(focusMin.x, canvasBounds.xMin, canvasBounds.xMax);
        focusMin.y = Mathf.Clamp(focusMin.y, canvasBounds.yMin, canvasBounds.yMax);
        focusMax.x = Mathf.Clamp(focusMax.x, canvasBounds.xMin, canvasBounds.xMax);
        focusMax.y = Mathf.Clamp(focusMax.y, canvasBounds.yMin, canvasBounds.yMax);

        SetRect(dimmerRects[0],
            new Vector2(0f, (canvasBounds.yMax + focusMax.y) * 0.5f),
            new Vector2(canvasBounds.width, Mathf.Max(0f, canvasBounds.yMax - focusMax.y)));
        SetRect(dimmerRects[1],
            new Vector2(0f, (canvasBounds.yMin + focusMin.y) * 0.5f),
            new Vector2(canvasBounds.width, Mathf.Max(0f, focusMin.y - canvasBounds.yMin)));
        SetRect(dimmerRects[2],
            new Vector2((canvasBounds.xMin + focusMin.x) * 0.5f, (focusMin.y + focusMax.y) * 0.5f),
            new Vector2(Mathf.Max(0f, focusMin.x - canvasBounds.xMin), focusMax.y - focusMin.y));
        SetRect(dimmerRects[3],
            new Vector2((focusMax.x + canvasBounds.xMax) * 0.5f, (focusMin.y + focusMax.y) * 0.5f),
            new Vector2(Mathf.Max(0f, canvasBounds.xMax - focusMax.x), focusMax.y - focusMin.y));
    }


    private static void SetRect(RectTransform rectTransform, Vector2 position, Vector2 size)
    {
        if (rectTransform == null)
        {
            return;
        }

        rectTransform.anchoredPosition = position;
        rectTransform.sizeDelta = size;
    }

    private void HideOverlay()
    {
        if (overlayGroup != null)
        {
            overlayGroup.alpha = 0f;
            overlayGroup.interactable = false;
            overlayGroup.blocksRaycasts = false;
        }
    }

    private bool TryGetSeenRunPreferenceKey(out string preferenceKey, out int currentRunId)
    {
        preferenceKey = null;
        currentRunId = 0;
        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return false;
        }

        preferenceKey = SeenSessionPreferencePrefix + databaseManager.CurrentUserId;
        currentRunId = databaseManager.CurrentRunId;
        return true;
    }

    private bool WasSeenInPreviousRun(DatabaseManager databaseManager)
    {
        if (databaseManager == null || databaseManager.CurrentRunId <= 0 || IsCompletedForCurrentProfile)
        {
            return false;
        }

        string preferenceKey = SeenSessionPreferencePrefix + databaseManager.CurrentUserId;
        int seenRunId = PlayerPrefs.GetInt(preferenceKey, 0);
        return seenRunId > 0 && seenRunId != databaseManager.CurrentRunId;
    }

    private bool TryGetCompletionPreferenceKey(out string preferenceKey)
    {
        preferenceKey = null;
        if (!TryGetCurrentDatabase(out DatabaseManager databaseManager))
        {
            return false;
        }

        preferenceKey = CompletedPreferencePrefix + databaseManager.CurrentUserId;
        return true;
    }

    private static bool TryGetCurrentDatabase(out DatabaseManager databaseManager)
    {
        databaseManager = DatabaseManager.Instance;
        return databaseManager != null &&
               databaseManager.IsDatabaseReady &&
               databaseManager.CurrentUserId > 0;
    }

    private static Transform FindSoundTarget(Transform canvasTransform)
    {
        if (canvasTransform == null)
        {
            return null;
        }

        Transform sound = canvasTransform.Find("Taskbar/Sound");
        if (sound == null && canvasTransform.name != "Canvas")
        {
            sound = canvasTransform.root.Find("Canvas/Taskbar/Sound");
        }

        return sound;
    }

    private static Transform FindChecklistTransform(Transform canvasTransform)
    {
        if (canvasTransform == null)
        {
            return null;
        }

        Transform checklist = canvasTransform.Find("Software/Checklist");
        if (checklist == null && canvasTransform.name != "Canvas")
        {
            checklist = canvasTransform.root.Find("Canvas/Software/Checklist");
        }

        return checklist;
    }
}

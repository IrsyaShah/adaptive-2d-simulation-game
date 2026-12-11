using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Identifies which save milestone may display a profile's one-time saving toast.</summary>
public enum SaveToastMilestone
{
    None,
    DesktopTutorialCompletion,
    PreTestCompletion
}

/// <summary>
/// Displays a brief desktop-style notification while save requests are processed in order.
/// </summary>
public sealed class SaveStatusToastController : MonoBehaviour
{
    private const float MinimumAnimationDurationSeconds = 0.01f;
    private const float DefaultVisibleAnchoredX = -42.2f;
    private const float DefaultTopOffsetY = -41.5f;
    private const string SavingStatusText = "Saving…";
    private const string SaveFailedStatusText = "Save failed";

    [Header("Toast References")]
    [Tooltip("Compact status panel placed near the upper-right edge of the desktop.")]
    [SerializeField] private RectTransform toastRectTransform;

    [Tooltip("CanvasGroup used to fade the toast without blocking desktop interaction.")]
    [SerializeField] private CanvasGroup toastCanvasGroup;

    [Tooltip("Text that displays the current save status.")]
    [SerializeField] private TMP_Text statusText;

    [Header("Toast Position and Timing")]
    [Tooltip("Horizontal anchored position of the toast while visible.")]
    [SerializeField] private float visibleAnchoredX = DefaultVisibleAnchoredX;

    [Tooltip("Vertical anchored position measured down from the top-right anchor.")]
    [SerializeField] private float topOffsetY = DefaultTopOffsetY;

    [Tooltip("Duration of each fade transition.")]
    [SerializeField, Min(MinimumAnimationDurationSeconds)] private float animationDurationSeconds = 0.24f;

    [Tooltip("How long to keep the saving status visible after the save operation completes.")]
    [SerializeField, Min(0f)] private float savingDisplayDurationSeconds = 3f;

    private readonly Queue<SaveRequest> queuedSaveRequests = new Queue<SaveRequest>();
    private Coroutine saveRoutine;
    private SaveRequest activeSaveRequest;
    private bool referencesValid;
    private bool isSaveOperationRunning;

    /// <summary>True while the saving toast is active in the scene hierarchy.</summary>
    public bool IsToastActive => referencesValid &&
                                 toastRectTransform != null &&
                                 toastRectTransform.gameObject.activeInHierarchy;

    private void Awake()
    {
        referencesValid = InitializeReferences();
        if (!referencesValid)
        {
            enabled = false;
            return;
        }

        HideImmediately();
    }

    private void OnDisable()
    {
        if (saveRoutine != null && !isSaveOperationRunning)
        {
            StopCoroutine(saveRoutine);
            saveRoutine = null;
        }

        if (activeSaveRequest != null && !isSaveOperationRunning)
        {
            CompleteRequest(activeSaveRequest, false);
            activeSaveRequest = null;
        }

        while (queuedSaveRequests.Count > 0)
        {
            CompleteRequest(queuedSaveRequests.Dequeue(), false);
        }

        if (referencesValid && toastRectTransform != null && toastCanvasGroup != null)
        {
            HideImmediately();
        }
    }

    /// <summary>
    /// Queues and performs a synchronous save operation after the Saving state has rendered,
    /// then reports its result through the callback.
    /// </summary>
    /// <param name="saveOperation">Persistence operation returning true only after a successful commit.</param>
    /// <param name="completionCallback">Callback invoked exactly once with the persistence result.</param>
    /// <param name="toastMilestone">Milestone whose one-time toast may be presented; None keeps the save silent.</param>
    public void RunSave(
        Func<bool> saveOperation,
        Action<bool> completionCallback,
        SaveToastMilestone toastMilestone = SaveToastMilestone.None)
    {
        QueueSaveRequest(saveOperation, completionCallback, toastMilestone, false);
    }

    /// <summary>
    /// Queues a scenario save through the shared save queue and always displays its status toast,
    /// without claiming a tutorial or pre-test milestone.
    /// </summary>
    /// <param name="saveOperation">Persistence operation returning true only after a successful commit.</param>
    /// <param name="completionCallback">Callback invoked exactly once with the persistence result.</param>
    public void RunScenarioSave(Func<bool> saveOperation, Action<bool> completionCallback)
    {
        QueueSaveRequest(saveOperation, completionCallback, SaveToastMilestone.None, true);
    }

    private void QueueSaveRequest(
        Func<bool> saveOperation,
        Action<bool> completionCallback,
        SaveToastMilestone toastMilestone,
        bool alwaysShowToast)
    {
        if (saveOperation == null)
        {
            Debug.LogError("Save status toast requires a save operation.", this);
            InvokeCallbackSafely(completionCallback, false);
            return;
        }

        if (!referencesValid || !isActiveAndEnabled)
        {
            Debug.LogError("Save status toast is not available; save operation was not run.", this);
            InvokeCallbackSafely(completionCallback, false);
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        int userId = databaseManager == null ? 0 : databaseManager.CurrentUserId;

        queuedSaveRequests.Enqueue(new SaveRequest(
            saveOperation,
            completionCallback,
            toastMilestone,
            userId,
            alwaysShowToast));
        if (saveRoutine == null)
        {
            saveRoutine = StartCoroutine(ProcessSaveQueue());
        }
    }

    private static bool TryClaimToastMilestone(
        DatabaseManager databaseManager,
        SaveRequest saveRequest)
    {
        switch (saveRequest.ToastMilestone)
        {
            case SaveToastMilestone.DesktopTutorialCompletion:
                return databaseManager.TryClaimDesktopTutorialSaveToast(saveRequest.UserId);
            case SaveToastMilestone.PreTestCompletion:
                return databaseManager.TryClaimPreTestCompletionSaveToast(saveRequest.UserId);
            default:
                return false;
        }
    }

    private bool InitializeReferences()
    {
        Transform toastTransform = transform.Find("SaveToast");
        if (toastTransform == null)
        {
            Debug.LogError("SaveStatusToastController requires a SaveToast child under the Canvas.", this);
            return false;
        }

        toastRectTransform = toastTransform as RectTransform;
        toastCanvasGroup = toastTransform.GetComponent<CanvasGroup>();
        Transform spinnerTransform = toastTransform.Find("Spinner");
        Image spinnerImage = spinnerTransform == null ? null : spinnerTransform.GetComponent<Image>();
        Animator spinnerAnimator = spinnerTransform == null ? null : spinnerTransform.GetComponent<Animator>();
        statusText = FindText(toastTransform, "StatusText");

        if (toastRectTransform == null || toastCanvasGroup == null || spinnerImage == null ||
            spinnerImage.sprite == null || spinnerAnimator == null || statusText == null)
        {
            Debug.LogError(
                "SaveToast requires a RectTransform, CanvasGroup, Spinner Image with a sprite and Animator, and StatusText.",
                this);
            return false;
        }

        spinnerAnimator.enabled = true;
        return true;
    }

    private IEnumerator ProcessSaveQueue()
    {
        while (queuedSaveRequests.Count > 0)
        {
            activeSaveRequest = queuedSaveRequests.Dequeue();
            if (activeSaveRequest.IsCompleted)
            {
                activeSaveRequest = null;
                continue;
            }

            DatabaseManager databaseManager = DatabaseManager.Instance;
            bool shouldShowToast = activeSaveRequest.AlwaysShowToast ||
                (activeSaveRequest.UserId > 0 &&
                 databaseManager != null &&
                 TryClaimToastMilestone(databaseManager, activeSaveRequest));

            if (shouldShowToast)
            {
                SetStatus(SavingStatusText);
                PositionToastAtVisibleLocation();
                toastCanvasGroup.alpha = 0f;
                toastCanvasGroup.interactable = false;
                toastCanvasGroup.blocksRaycasts = false;
                toastRectTransform.gameObject.SetActive(true);

                yield return AnimateToast(1f);
                yield return null;
            }

            bool saveSucceeded = false;
            isSaveOperationRunning = true;
            try
            {
                saveSucceeded = activeSaveRequest.SaveOperation();
            }
            catch (Exception exception)
            {
                Debug.LogError("Save operation threw an exception:\n" + exception, this);
            }
            finally
            {
                isSaveOperationRunning = false;
            }

            if (shouldShowToast && !saveSucceeded)
            {
                SetStatus(SaveFailedStatusText);
            }

            CompleteRequest(activeSaveRequest, saveSucceeded);

            if (shouldShowToast && savingDisplayDurationSeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(savingDisplayDurationSeconds);
            }

            if (shouldShowToast)
            {
                yield return AnimateToast(0f);
                toastRectTransform.gameObject.SetActive(false);
            }

            activeSaveRequest = null;
        }

        saveRoutine = null;
    }

    private IEnumerator AnimateToast(float targetAlpha)
    {
        float startAlpha = toastCanvasGroup.alpha;
        float duration = Mathf.Max(MinimumAnimationDurationSeconds, animationDurationSeconds);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            float easedTime = normalizedTime * normalizedTime * (3f - 2f * normalizedTime);
            toastCanvasGroup.alpha = Mathf.LerpUnclamped(startAlpha, targetAlpha, easedTime);
            yield return null;
        }

        toastCanvasGroup.alpha = targetAlpha;
    }

    private void SetStatus(string message)
    {
        statusText.text = message;
    }

    private void PositionToastAtVisibleLocation()
    {
        toastRectTransform.anchoredPosition = new Vector2(visibleAnchoredX, topOffsetY);
    }

    private void HideImmediately()
    {
        PositionToastAtVisibleLocation();
        toastCanvasGroup.alpha = 0f;
        toastCanvasGroup.interactable = false;
        toastCanvasGroup.blocksRaycasts = false;
        toastRectTransform.gameObject.SetActive(false);
    }

    private void CompleteRequest(SaveRequest request, bool saveSucceeded)
    {
        if (request == null || request.IsCompleted)
        {
            return;
        }

        request.IsCompleted = true;
        InvokeCallbackSafely(request.CompletionCallback, saveSucceeded);
    }

    private void InvokeCallbackSafely(Action<bool> completionCallback, bool saveSucceeded)
    {
        if (completionCallback == null)
        {
            return;
        }

        try
        {
            completionCallback.Invoke(saveSucceeded);
        }
        catch (Exception exception)
        {
            Debug.LogError("Save completion callback threw an exception:\n" + exception, this);
        }
    }

    private static TMP_Text FindText(Transform parent, string childName)
    {
        Transform child = parent == null ? null : parent.Find(childName);
        return child == null ? null : child.GetComponent<TMP_Text>();
    }

    private sealed class SaveRequest
    {
        public readonly Func<bool> SaveOperation;
        public readonly Action<bool> CompletionCallback;
        public readonly SaveToastMilestone ToastMilestone;
        public readonly int UserId;
        public readonly bool AlwaysShowToast;
        public bool IsCompleted;

        public SaveRequest(
            Func<bool> saveOperation,
            Action<bool> completionCallback,
            SaveToastMilestone toastMilestone,
            int userId,
            bool alwaysShowToast)
        {
            SaveOperation = saveOperation;
            CompletionCallback = completionCallback;
            ToastMilestone = toastMilestone;
            UserId = userId;
            AlwaysShowToast = alwaysShowToast;
        }
    }
}

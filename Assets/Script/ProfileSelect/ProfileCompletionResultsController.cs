using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Presents persisted completion results for a profile from the profile selector.</summary>
public sealed class ProfileCompletionResultsController : MonoBehaviour
{
    private const int MaximumAssessmentScore = 10;
    private const float DefaultAnimationDurationSeconds = 0.22f;
    private const float ShadowTargetAlpha = 0.65f;
    private const float ToastDurationSeconds = 1.6f;
    private const string ResultRootPath = "Result";
    private const string ShadowPath = "Shadow";
    private const string CloseButtonPath = "Result/ButtonClose";
    private const string PreTestScorePath = "Result/Assessment/PreTest/Score/Text";
    private const string PostTestScorePath = "Result/Assessment/PostTest/Score/Text";
    private const string ScoreImprovementPath = "Result/Assessment/ScoreImprove/Percent";
    private const string DecisionPercentPath = "Result/Performance/Decision/Percent";
    private const string ResponseTimePath = "Result/Performance/Response/Seconds";
    private const string CompletionPercentPath = "Result/Summary/Completion/Percent";
    private const string PlayTimePath = "Result/Summary/PlayTime/Minutes";
    private const string DecisionProgressSliderPath = "Result/Performance/Decision/Progress";
    private const string UnavailableToastPath = "ResultUnavailableToast";
    private const string UnavailableToastTextPath = "Text";

    [Header("Animation")]
    [SerializeField] private float animationDuration = DefaultAnimationDurationSeconds;

    private CanvasGroup resultCanvasGroup;
    private CanvasGroup shadowCanvasGroup;
    private Button closeButton;
    private TMP_Text preTestScoreText;
    private TMP_Text postTestScoreText;
    private TMP_Text scoreImprovementText;
    private TMP_Text decisionPercentText;
    private TMP_Text responseTimeText;
    private TMP_Text completionPercentText;
    private TMP_Text playTimeText;
    private Slider decisionProgressSlider;
    private GameObject resultRoot;
    private GameObject shadowRoot;
    private CanvasGroup unavailableToastCanvasGroup;
    private TMP_Text unavailableToastText;
    private Coroutine animationRoutine;
    private Coroutine toastRoutine;
    private bool referencesValid;

    private void Awake()
    {
        referencesValid = InitializeReferences();
        if (!referencesValid)
        {
            enabled = false;
            return;
        }

        resultCanvasGroup.alpha = 0f;
        resultCanvasGroup.interactable = false;
        resultCanvasGroup.blocksRaycasts = false;
        shadowCanvasGroup.alpha = 0f;
        shadowCanvasGroup.interactable = false;
        shadowCanvasGroup.blocksRaycasts = false;

        if (unavailableToastCanvasGroup != null)
        {
            unavailableToastCanvasGroup.alpha = 0f;
            unavailableToastCanvasGroup.interactable = false;
            unavailableToastCanvasGroup.blocksRaycasts = false;
            unavailableToastCanvasGroup.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(CloseResults);
            closeButton.onClick.AddListener(CloseResults);
        }
    }

    private void OnDisable()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(CloseResults);
        }

        StopRoutine(ref animationRoutine);
        StopRoutine(ref toastRoutine);
    }

    /// <summary>Loads and presents saved completion results for the specified profile.</summary>
    /// <param name="userId">The database ID of the profile whose results should be shown.</param>
    public void ShowForProfile(int userId)
    {
        if (!referencesValid)
        {
            return;
        }

        StopRoutine(ref animationRoutine);
        if (userId <= 0)
        {
            HideResultsImmediately();
            ShowUnavailableToast();
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady ||
            !databaseManager.TryGetGameCompletionResults(userId, out GameCompletionResults results) || results == null ||
            results.progress_percent < 100d)
        {
            HideResultsImmediately();
            ShowUnavailableToast();
            return;
        }

        PopulateResultFields(results);
        resultRoot.SetActive(true);
        shadowRoot.SetActive(true);
        shadowRoot.transform.SetAsLastSibling();
        resultRoot.transform.SetAsLastSibling();
        resultCanvasGroup.interactable = false;
        resultCanvasGroup.blocksRaycasts = true;
        shadowCanvasGroup.interactable = false;
        shadowCanvasGroup.blocksRaycasts = true;
        animationRoutine = StartCoroutine(FadeResults(true));
    }

    /// <summary>Closes the results dialog and returns interaction to the profile selector.</summary>
    public void CloseResults()
    {
        if (!referencesValid)
        {
            return;
        }

        StopRoutine(ref animationRoutine);
        resultCanvasGroup.interactable = false;
        resultCanvasGroup.blocksRaycasts = false;
        shadowCanvasGroup.interactable = false;
        shadowCanvasGroup.blocksRaycasts = true;
        animationRoutine = StartCoroutine(FadeResults(false));
    }

    private bool InitializeReferences()
    {
        Transform canvasTransform = transform;
        if (canvasTransform.name != "Canvas")
        {
            Transform canvas = transform.root.Find("Canvas");
            if (canvas != null)
            {
                canvasTransform = canvas;
            }
        }

        Transform resultTransform = canvasTransform.Find(ResultRootPath);
        Transform shadowTransform = canvasTransform.Find(ShadowPath);
        resultRoot = resultTransform == null ? null : resultTransform.gameObject;
        shadowRoot = shadowTransform == null ? null : shadowTransform.gameObject;
        resultCanvasGroup = resultTransform == null ? null : resultTransform.GetComponent<CanvasGroup>();
        shadowCanvasGroup = shadowTransform == null ? null : shadowTransform.GetComponent<CanvasGroup>();
        closeButton = FindButton(canvasTransform, CloseButtonPath);
        preTestScoreText = FindText(canvasTransform, PreTestScorePath);
        postTestScoreText = FindText(canvasTransform, PostTestScorePath);
        scoreImprovementText = FindText(canvasTransform, ScoreImprovementPath);
        decisionPercentText = FindText(canvasTransform, DecisionPercentPath);
        responseTimeText = FindText(canvasTransform, ResponseTimePath);
        completionPercentText = FindText(canvasTransform, CompletionPercentPath);
        playTimeText = FindText(canvasTransform, PlayTimePath);
        decisionProgressSlider = FindSlider(canvasTransform, DecisionProgressSliderPath);

        Transform toastTransform = canvasTransform.Find(UnavailableToastPath);
        if (toastTransform != null)
        {
            unavailableToastCanvasGroup = toastTransform.GetComponent<CanvasGroup>();
            Transform toastTextTransform = toastTransform.Find(UnavailableToastTextPath);
            unavailableToastText = toastTextTransform == null ? null : toastTextTransform.GetComponent<TMP_Text>();
        }

        if (resultRoot == null || shadowRoot == null || resultCanvasGroup == null || shadowCanvasGroup == null ||
            closeButton == null || preTestScoreText == null || postTestScoreText == null ||
            scoreImprovementText == null || decisionPercentText == null || responseTimeText == null ||
            completionPercentText == null || playTimeText == null || decisionProgressSlider == null)
        {
            Debug.LogError(
                "ProfileCompletionResultsController requires Result and Shadow CanvasGroups, ButtonClose, and all result labels and Slider.",
                this);
            return false;
        }

        return true;
    }

    private static Button FindButton(Transform root, string relativePath)
    {
        Transform target = root.Find(relativePath);
        return target == null ? null : target.GetComponent<Button>();
    }

    private static TMP_Text FindText(Transform root, string relativePath)
    {
        Transform target = root.Find(relativePath);
        return target == null ? null : target.GetComponent<TMP_Text>();
    }

    private static Slider FindSlider(Transform root, string relativePath)
    {
        Transform target = root.Find(relativePath);
        return target == null ? null : target.GetComponent<Slider>();
    }

    private void PopulateResultFields(GameCompletionResults results)
    {
        preTestScoreText.text = results.pre_test_score.ToString(CultureInfo.InvariantCulture) +
                                " / " + MaximumAssessmentScore.ToString(CultureInfo.InvariantCulture);
        postTestScoreText.text = results.post_test_score.ToString(CultureInfo.InvariantCulture) +
                                 " / " + MaximumAssessmentScore.ToString(CultureInfo.InvariantCulture);

        double scoreImprovementPercent =
            ((results.post_test_score - results.pre_test_score) / (double)MaximumAssessmentScore) * 100d;
        scoreImprovementText.text = FormatSignedPercent(scoreImprovementPercent);

        double decisionAccuracy = results.total_decision_count > 0
            ? Mathf.Clamp01((float)results.correct_decision_count / results.total_decision_count)
            : 0d;
        decisionProgressSlider.minValue = 0f;
        decisionProgressSlider.maxValue = 1f;
        decisionProgressSlider.value = (float)decisionAccuracy;
        decisionPercentText.text = FormatPercent(decisionAccuracy * 100d);
        responseTimeText.text = FormatResponseTime(results.total_response_time_seconds);
        completionPercentText.text = FormatPercent(Mathf.Clamp((float)results.progress_percent, 0f, 100f));
        playTimeText.text = FormatPlayTime(results.total_play_time_seconds);
    }

    private IEnumerator FadeResults(bool opening)
    {
        float duration = Mathf.Max(0.01f, animationDuration);
        float startResultAlpha = resultCanvasGroup.alpha;
        float startShadowAlpha = shadowCanvasGroup.alpha;
        float targetResultAlpha = opening ? 1f : 0f;
        float targetShadowAlpha = opening ? ShadowTargetAlpha : 0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            resultCanvasGroup.alpha = Mathf.Lerp(startResultAlpha, targetResultAlpha, t);
            shadowCanvasGroup.alpha = Mathf.Lerp(startShadowAlpha, targetShadowAlpha, t);
            yield return null;
        }

        resultCanvasGroup.alpha = targetResultAlpha;
        shadowCanvasGroup.alpha = targetShadowAlpha;
        resultCanvasGroup.interactable = opening;
        resultCanvasGroup.blocksRaycasts = opening;
        shadowCanvasGroup.interactable = false;
        shadowCanvasGroup.blocksRaycasts = opening;
        if (!opening)
        {
            resultRoot.SetActive(false);
        }

        animationRoutine = null;
    }

    private void HideResultsImmediately()
    {
        resultCanvasGroup.alpha = 0f;
        resultCanvasGroup.interactable = false;
        resultCanvasGroup.blocksRaycasts = false;
        shadowCanvasGroup.alpha = 0f;
        shadowCanvasGroup.interactable = false;
        shadowCanvasGroup.blocksRaycasts = false;
        resultRoot.SetActive(false);
    }

    private void ShowUnavailableToast()
    {
        if (unavailableToastCanvasGroup == null || unavailableToastText == null)
        {
            Debug.LogWarning(
                "Completion results are unavailable, and ResultUnavailableToast with a CanvasGroup and Text could not be found.",
                this);
            return;
        }

        StopRoutine(ref toastRoutine);
        unavailableToastText.text = "Results are currently unavailable.";
        unavailableToastCanvasGroup.gameObject.SetActive(true);
        unavailableToastCanvasGroup.alpha = 0f;
        unavailableToastCanvasGroup.interactable = false;
        unavailableToastCanvasGroup.blocksRaycasts = false;
        toastRoutine = StartCoroutine(ShowUnavailableToastRoutine());
    }

    private IEnumerator ShowUnavailableToastRoutine()
    {
        float fadeDuration = Mathf.Max(0.01f, animationDuration * 0.75f);
        yield return FadeCanvasGroup(unavailableToastCanvasGroup, 0f, 1f, fadeDuration);
        yield return new WaitForSecondsRealtime(ToastDurationSeconds);
        yield return FadeCanvasGroup(unavailableToastCanvasGroup, 1f, 0f, fadeDuration);
        unavailableToastCanvasGroup.gameObject.SetActive(false);
        toastRoutine = null;
    }

    private static IEnumerator FadeCanvasGroup(CanvasGroup canvasGroup, float startAlpha, float targetAlpha, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
    }

    private void StopRoutine(ref Coroutine routine)
    {
        if (routine == null)
        {
            return;
        }

        StopCoroutine(routine);
        routine = null;
    }

    private static string FormatSignedPercent(double percent)
    {
        double roundedPercent = System.Math.Round(percent, System.MidpointRounding.AwayFromZero);
        if (roundedPercent > 0d)
        {
            return "+" + roundedPercent.ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        return roundedPercent.ToString("0", CultureInfo.InvariantCulture) + "%";
    }

    private static string FormatPercent(double percent)
    {
        return percent.ToString("0.#", CultureInfo.InvariantCulture) + " %";
    }

    private static string FormatResponseTime(double totalSeconds)
    {
        if (double.IsNaN(totalSeconds) || double.IsInfinity(totalSeconds) || totalSeconds < 0d)
        {
            totalSeconds = 0d;
        }

        return totalSeconds.ToString("0.##", CultureInfo.InvariantCulture) + " sec";
    }

    private static string FormatPlayTime(double totalSeconds)
    {
        if (double.IsNaN(totalSeconds) || double.IsInfinity(totalSeconds) || totalSeconds < 0d)
        {
            totalSeconds = 0d;
        }

        System.TimeSpan playTime = System.TimeSpan.FromSeconds(totalSeconds);
        long totalHours = (long)playTime.TotalHours;
        if (totalHours > 0)
        {
            return totalHours.ToString(CultureInfo.InvariantCulture) + " hours " +
                   playTime.Minutes.ToString(CultureInfo.InvariantCulture) + " minutes";
        }

        if (playTime.Minutes > 0)
        {
            return playTime.Minutes.ToString(CultureInfo.InvariantCulture) + " minutes";
        }

        return playTime.Seconds.ToString(CultureInfo.InvariantCulture) + " seconds";
    }
}

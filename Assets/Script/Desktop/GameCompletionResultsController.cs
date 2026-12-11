using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Presents persisted assessment and gameplay results after the Post-Test completes.</summary>
public sealed class GameCompletionResultsController : MonoBehaviour
{
    private const string CreditScenePath = "Assets/Scenes/Credit.unity";
    private const int MaximumAssessmentScore = 10;
    private const float ResultPresentationDelaySeconds = 1f;
    private const string ResultRootPath = "Result";
    private const string ShadowPath = "Shadow";
    private const string ContinueButtonPath = "Result/ButtonContinue";
    private const string PreTestScorePath = "Result/Assessment/PreTest/Score/Text";
    private const string PostTestScorePath = "Result/Assessment/PostTest/Score/Text";
    private const string ScoreImprovementPath = "Result/Assessment/ScoreImprove/Percent";
    private const string DecisionPercentPath = "Result/Performance/Decision/Percent";
    private const string ResponseTimePath = "Result/Performance/Response/Seconds";
    private const string CompletionPercentPath = "Result/Summary/Completion/Percent";
    private const string PlayTimePath = "Result/Summary/PlayTime/Minutes";
    private const string DecisionProgressSliderPath = "Result/Performance/Decision/Progress";

    private ChecklistController checklistController;
    private SaveStatusToastController saveStatusToastController;
    private DatabaseManager databaseManager;
    private SceneFadeTransition sceneFadeTransition;
    private GameObject resultRoot;
    private GameObject shadowRoot;
    private Button continueButton;
    private TMP_Text preTestScoreText;
    private TMP_Text postTestScoreText;
    private TMP_Text scoreImprovementText;
    private TMP_Text decisionPercentText;
    private TMP_Text responseTimeText;
    private TMP_Text completionPercentText;
    private TMP_Text playTimeText;
    private Slider decisionProgressSlider;
    private Coroutine resultPresentationRoutine;
    private bool referencesValid;

    private void Awake()
    {
        referencesValid = InitializeReferences();
        if (!referencesValid)
        {
            enabled = false;
            return;
        }

        resultRoot.SetActive(false);
        shadowRoot.SetActive(false);
        continueButton.interactable = true;
    }

    private void OnEnable()
    {
        if (!referencesValid)
        {
            return;
        }

        checklistController.PostTestCompletedAndSaved -= HandlePostTestCompletedAndSaved;
        checklistController.PostTestCompletedAndSaved += HandlePostTestCompletedAndSaved;
        continueButton.onClick.RemoveListener(HandleContinueClicked);
        continueButton.onClick.AddListener(HandleContinueClicked);
    }

    private void OnDisable()
    {
        if (checklistController != null)
        {
            checklistController.PostTestCompletedAndSaved -= HandlePostTestCompletedAndSaved;
        }

        if (continueButton != null)
        {
            continueButton.onClick.RemoveListener(HandleContinueClicked);
        }

        if (resultPresentationRoutine != null)
        {
            StopCoroutine(resultPresentationRoutine);
            resultPresentationRoutine = null;
        }
    }

    /// <summary>Schedules the result panel after the successful Post-Test save toast has closed.</summary>
    /// <param name="userId">The profile whose Post-Test was saved.</param>
    public void HandlePostTestCompletedAndSaved(int userId)
    {
        if (!referencesValid || userId <= 0)
        {
            return;
        }

        if (resultPresentationRoutine != null)
        {
            StopCoroutine(resultPresentationRoutine);
        }

        resultPresentationRoutine = StartCoroutine(PresentResultsAfterToast(userId));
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

        Transform checklistTransform = canvasTransform.Find("Software/Checklist");
        checklistController = checklistTransform != null
            ? checklistTransform.GetComponent<ChecklistController>()
            : null;
        saveStatusToastController = canvasTransform.GetComponent<SaveStatusToastController>();
        databaseManager = DatabaseManager.Instance;
        sceneFadeTransition = canvasTransform.GetComponent<SceneFadeTransition>();

        Transform resultTransform = canvasTransform.Find(ResultRootPath);
        resultRoot = resultTransform == null ? null : resultTransform.gameObject;
        Transform shadowTransform = canvasTransform.Find(ShadowPath);
        shadowRoot = shadowTransform == null ? null : shadowTransform.gameObject;
        continueButton = FindButton(canvasTransform, ContinueButtonPath);
        preTestScoreText = FindText(canvasTransform, PreTestScorePath);
        postTestScoreText = FindText(canvasTransform, PostTestScorePath);
        scoreImprovementText = FindText(canvasTransform, ScoreImprovementPath);
        decisionPercentText = FindText(canvasTransform, DecisionPercentPath);
        responseTimeText = FindText(canvasTransform, ResponseTimePath);
        completionPercentText = FindText(canvasTransform, CompletionPercentPath);
        playTimeText = FindText(canvasTransform, PlayTimePath);
        decisionProgressSlider = FindSlider(canvasTransform, DecisionProgressSliderPath);

        if (checklistController == null || saveStatusToastController == null ||
            sceneFadeTransition == null || resultRoot == null || shadowRoot == null || continueButton == null ||
            preTestScoreText == null || postTestScoreText == null || scoreImprovementText == null ||
            decisionPercentText == null || responseTimeText == null || completionPercentText == null ||
            playTimeText == null || decisionProgressSlider == null)
        {
            Debug.LogError(
                "GameCompletionResultsController requires the Post-Test, toast, database, scene fade, Shadow, Result UI text, Slider, and Continue references.",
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

    private IEnumerator PresentResultsAfterToast(int userId)
    {
        while (saveStatusToastController != null && saveStatusToastController.IsToastActive)
        {
            yield return null;
        }

        yield return new WaitForSecondsRealtime(ResultPresentationDelaySeconds);

        databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady || databaseManager.CurrentUserId != userId)
        {
            Debug.LogWarning("Final results were not shown because the active profile changed or the database is unavailable.", this);
            resultPresentationRoutine = null;
            yield break;
        }

        databaseManager.StopPlayTimeTracking();
        if (!databaseManager.TryGetGameCompletionResults(userId, out GameCompletionResults results) || results == null)
        {
            Debug.LogError("Final results could not be read from the database for profile " + userId + ".", this);
            resultPresentationRoutine = null;
            yield break;
        }

        PopulateResultFields(results);
        shadowRoot.SetActive(true);
        resultRoot.SetActive(true);
        shadowRoot.transform.SetAsLastSibling();
        resultRoot.transform.SetAsLastSibling();
        continueButton.interactable = true;
        resultPresentationRoutine = null;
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

        if (results.progress_percent < 100d)
        {
            Debug.LogWarning(
                "The Post-Test result is complete, but the stored profile progress is below 100%.",
                this);
        }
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

    private void HandleContinueClicked()
    {
        if (continueButton == null || !continueButton.interactable)
        {
            return;
        }

        if (sceneFadeTransition == null || !sceneFadeTransition.isActiveAndEnabled)
        {
            Debug.LogError("The Credit transition is unavailable; the result panel will remain open.", this);
            return;
        }

        continueButton.interactable = false;
        sceneFadeTransition.BeginFadeToScene(CreditScenePath);
    }
}

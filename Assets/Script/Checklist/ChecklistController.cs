using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ChecklistController : MonoBehaviour
{
    private const int QuestionCount = 10;
    private const int AnswerOptionCount = 4;
    private const string OptionLetters = "ABCD";
    private const string QuestionMarkersName = "QuestionMarkers";
    private const string ChecklistFinalReviewObjectiveId = "checklist-final-review";
    private const float CurrentProgressMarkerScaleMultiplier = 1.1f;
    private const float MinimumQuestionTransitionDurationSeconds = 0.01f;
    private const float PreTestCheckpointProgressPercent = 10f;

    [Header("Pre-Test Answer Key")]
    [Tooltip("Correct answer index for each question in order: A=0, B=1, C=2, D=3. Set all ten values before playtesting Finish.")]
    [SerializeField] private int[] correctOptionIndices =
    {
        -1, -1, -1, -1, -1, -1, -1, -1, -1, -1
    };

    private Sprite selectedAnswerSprite;

    [Header("Question Transition")]
    [Tooltip("Duration of the slide-and-fade when moving between questions.")]
    [SerializeField, Min(MinimumQuestionTransitionDurationSeconds)]
    private float questionTransitionDurationSeconds = 0.18f;
    [Tooltip("Horizontal travel distance in Canvas units during question changes.")]
    [SerializeField, Min(0f)] private float questionTransitionDistance = 72f;

    private GameObject homeView;
    private GameObject inGameView;
    private GameObject emptyView;
    private Button startButton;
    private Button finishButton;
    private GameObject continueButtonObject;
    private GameObject closeButtonObject;
    private GameObject inGameCloseButtonObject;
    private Button[][] answerButtons;
    private Image[][] answerBackgroundImages;
    private Sprite[][] answerBackgroundBaseSprites;
    private Color[][] answerBackgroundBaseColors;
    private Button[] nextButtons;
    private Button[] previousButtons;
    private Button[] progressButtons;
    private Image[] progressImages;
    private TMP_Text[] progressLabels;
    private RectTransform[] progressMarkerTransforms;
    private Vector3[] progressMarkerBaseScales;
    private Vector3[] progressLabelBaseScales;
    private GameObject[] questionPanels;
    private RectTransform[] questionPanelTransforms;
    private CanvasGroup[] questionCanvasGroups;
    private Vector2[] questionRestingPositions;
    private TMP_Text[][] answerOptionLabels;
    private TMP_Text[] questionTitleLabels;
    private TMP_Text[] questionSubtitleLabels;
    private TMP_Text[] questionCardTitleLabels;
    private TMP_Text[] questionCardSubtitleLabels;
    private Image[] questionScenarioImages;
    private string[] authoredQuestionTitles;
    private string[] authoredQuestionSubtitles;
    private string[] authoredQuestionCardTitles;
    private string[] authoredQuestionCardSubtitles;
    private Sprite[] authoredQuestionScenarioSprites;
    private TMP_Text[] homeQuestionTitleLabels;
    private TMP_Text[] homeQuestionSubtitleLabels;
    private TMP_Text[] homeQuestionNumberLabels;
    private Image[] homeQuestionIcons;
    private string[] authoredHomeQuestionTitles;
    private string[] authoredHomeQuestionSubtitles;
    private Sprite[] authoredHomeQuestionSprites;
    private string[][] authoredAnswerTexts;
    private string[][] authoredAnswerOptionLabels;

    private Image[][] answerLineImages;
    private TMP_Text[][] answerTextLabels;
    private Color[][] answerOptionBaseColors;
    private Color[][] answerLineBaseColors;
    private Color[][] answerTextBaseColors;
    private GameObject[] progressExampleObjects;
    private Sprite currentProgressSprite;
    private Sprite answeredProgressSprite;
    private Sprite unansweredProgressSprite;
    private GameObject[] checklistCheckedIcons;
    private GameObject[] checklistUncheckedIcons;
    private GameObject[] statusPendingIcons;
    private GameObject[] statusCompleteIcons;
    private int[] selectedOptionByQuestion;
    private int[] postTestQuestionOrder;
    private int[][] postTestOptionOrders;
    private int currentAssessmentUserId;
    private int currentQuestionIndex;
    private bool isPostTestMode;
    private bool hasStartedThisAttempt;
    private bool isQuestionTransitioning;
    private bool isSavePending;
    private bool isInitialized;
    private Coroutine questionTransitionCoroutine;

    /// <summary>Raised after the Checklist closes and its views are hidden.</summary>
    public event System.Action ChecklistCloseRequested;

    /// <summary>Raised after the Checklist Home view is successfully displayed.</summary>
    public event System.Action ChecklistHomeOpened;

    /// <summary>Raised after a Checklist view opens successfully, including the completed-profile Empty view.</summary>
    public event System.Action ChecklistOpened;

    /// <summary>Raised after the pre-test is successfully completed and saved.</summary>
    public event System.Action PreTestCompleted;

    /// <summary>Raised after the post-test is successfully completed and saved, with the associated user ID.</summary>
    public event System.Action<int> PostTestCompletedAndSaved;

    private void Awake()
    {
        EnsureChecklistInitialized();
    }

    private bool EnsureChecklistInitialized()
    {
        if (isInitialized)
        {
            return true;
        }

        if (!InitializeReferences())
        {
            enabled = false;
            return false;
        }

        selectedOptionByQuestion = new int[QuestionCount];
        SetProgressExampleObjectsActive(false);
        ResetRuntimeAnswers();
        BindUiEvents();
        SetQuestionPanelsActive(false);
        homeView.SetActive(false);
        inGameView.SetActive(false);
        emptyView.SetActive(false);
        continueButtonObject.SetActive(false);
        SetCloseControls(false, false);
        SetHomeProgress(false, false);
        ApplyContentOrder();
        isInitialized = true;

        if (!enabled)
        {
            enabled = true;
        }

        return true;
    }

    /// <summary>Opens the saved completion view or the home view for the current profile's pre-test.</summary>
    public void OpenChecklist()
    {
        if (isSavePending || !EnsureChecklistInitialized())
        {
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null ||
            !databaseManager.IsDatabaseReady ||
            databaseManager.CurrentUserId <= 0)
        {
            Debug.LogError(
                "Checklist requires a selected player profile and a ready database.",
                this
            );

            CloseChecklist();
            return;
        }

        int userId = databaseManager.CurrentUserId;
        bool preTestComplete = databaseManager.HasCompletedPreTest(userId);
        isPostTestMode = preTestComplete &&
                         !databaseManager.HasCompletedPostTest(userId) &&
                         HasFinalReviewBeenPresented(databaseManager, userId);
        currentAssessmentUserId = userId;

        if (isPostTestMode && !EnsurePostTestShuffleMaps(databaseManager, userId))
        {
            Debug.LogError("The shuffled post-test order could not be prepared for this profile.", this);
            isPostTestMode = false;
            return;
        }

        if (!isPostTestMode)
        {
            postTestQuestionOrder = null;
            postTestOptionOrders = null;
        }

        ApplyContentOrder();
        if (preTestComplete && !isPostTestMode)
        {
            hasStartedThisAttempt = false;
            ResetRuntimeAnswers();
            ShowEmptyView(true);
            ChecklistOpened?.Invoke();
            return;
        }

        emptyView.SetActive(false);
        hasStartedThisAttempt = false;
        ResetRuntimeAnswers();

        bool hasDraftAnswers = isPostTestMode
            ? LoadPostTestDraftAnswers(userId)
            : LoadDraftAnswers(userId);

        homeView.SetActive(true);
        inGameView.SetActive(false);
        SetCloseControls(true, false);
        SetQuestionPanelsActive(false);
        startButton.gameObject.SetActive(!hasDraftAnswers);
        continueButtonObject.SetActive(hasDraftAnswers);
        SetHomeProgress(false, hasDraftAnswers);
        RefreshProgressIndicators();
        SetFinishButtonAvailability();
        ChecklistHomeOpened?.Invoke();
        ChecklistOpened?.Invoke();
    }

    /// <summary>
    /// Refreshes an active Empty view after an objective notification is presented.
    /// </summary>
    public void HandleObjectiveNotificationPresented()
    {
        if (!gameObject.activeInHierarchy ||
            !EnsureChecklistInitialized() ||
            !emptyView.activeSelf ||
            homeView.activeSelf ||
            inGameView.activeSelf)
        {
            return;
        }

        OpenChecklist();
    }

    /// <summary>
    /// Starts or resumes the active assessment for the currently selected profile.
    /// </summary>
    public void StartPreTest()
    {
        if (isSavePending)
        {
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null ||
            !databaseManager.IsDatabaseReady ||
            databaseManager.CurrentUserId <= 0)
        {
            Debug.LogError("A selected player profile is required to start the pre-test.", this);
            return;
        }

        int userId = databaseManager.CurrentUserId;
        bool assessmentAlreadyComplete = isPostTestMode
            ? databaseManager.HasCompletedPostTest(userId)
            : databaseManager.HasCompletedPreTest(userId);
        if (assessmentAlreadyComplete)
        {
            startButton.gameObject.SetActive(false);
            continueButtonObject.SetActive(false);
            SetHomeProgress(true, false);
            Debug.LogWarning(isPostTestMode
                ? "This profile has already completed the post-test."
                : "This profile has already completed the pre-test.", this);
            return;
        }

        if (isPostTestMode && !EnsurePostTestShuffleMaps(databaseManager, userId))
        {
            Debug.LogError("The shuffled post-test order could not be prepared for this profile.", this);
            return;
        }

        ResetRuntimeAnswers();
        if (isPostTestMode)
        {
            LoadPostTestDraftAnswers(userId);
        }
        else
        {
            LoadDraftAnswers(userId);
        }

        currentQuestionIndex = QuestionCount - 1;
        for (int displayQuestionIndex = 0; displayQuestionIndex < QuestionCount; displayQuestionIndex++)
        {
            int sourceQuestionIndex = GetSourceQuestionIndex(displayQuestionIndex);
            if (selectedOptionByQuestion[sourceQuestionIndex] < 0)
            {
                currentQuestionIndex = displayQuestionIndex;
                break;
            }
        }

        hasStartedThisAttempt = true;
        isQuestionTransitioning = false;
        homeView.SetActive(false);
        inGameView.SetActive(true);
        SetCloseControls(false, true);
        ShowQuestion(currentQuestionIndex);
    }

    /// <summary>
    /// Stores the selected source option for the currently displayed question as a draft answer.
    /// </summary>
    /// <param name="optionIndex">The answer index: A=0, B=1, C=2, or D=3.</param>
    public void SelectAnswer(int optionIndex)
    {
        if (!hasStartedThisAttempt ||
            isSavePending ||
            isQuestionTransitioning ||
            optionIndex < 0 ||
            optionIndex >= AnswerOptionCount)
        {
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        int sourceQuestionIndex = GetSourceQuestionIndex(currentQuestionIndex);
        int sourceOptionIndex = GetSourceOptionIndex(sourceQuestionIndex, optionIndex);
        int userId = currentAssessmentUserId;
        bool answerSaved = databaseManager != null && userId > 0 &&
            (isPostTestMode
                ? databaseManager.SavePostTestDraftAnswer(
                    userId,
                    GetQuestionId(sourceQuestionIndex),
                    OptionLetters[sourceOptionIndex].ToString())
                : databaseManager.SavePreTestDraftAnswer(
                    userId,
                    GetQuestionId(sourceQuestionIndex),
                    OptionLetters[sourceOptionIndex].ToString()));

        if (!answerSaved)
        {
            Debug.LogError("The answer was not saved. Please try selecting it again.", this);
            return;
        }

        selectedOptionByQuestion[sourceQuestionIndex] = sourceOptionIndex;
        RefreshAnswerSelection(currentQuestionIndex);
        RefreshProgressIndicators();
        SetFinishButtonAvailability();
        SetHomeProgress(false, true);
    }

    private string GetQuestionId(int sourceQuestionIndex)
    {
        return "Q" + (sourceQuestionIndex + 1).ToString("00");
    }

    private int GetSourceQuestionIndex(int displayQuestionIndex)
    {
        if (!isPostTestMode ||
            postTestQuestionOrder == null ||
            displayQuestionIndex < 0 ||
            displayQuestionIndex >= postTestQuestionOrder.Length)
        {
            return displayQuestionIndex;
        }

        return postTestQuestionOrder[displayQuestionIndex];
    }

    private int GetSourceOptionIndex(int sourceQuestionIndex, int displayOptionIndex)
    {
        if (!isPostTestMode ||
            postTestOptionOrders == null ||
            sourceQuestionIndex < 0 ||
            sourceQuestionIndex >= postTestOptionOrders.Length ||
            postTestOptionOrders[sourceQuestionIndex] == null ||
            displayOptionIndex < 0 ||
            displayOptionIndex >= postTestOptionOrders[sourceQuestionIndex].Length)
        {
            return displayOptionIndex;
        }

        return postTestOptionOrders[sourceQuestionIndex][displayOptionIndex];
    }

    private bool LoadDraftAnswers(int userId)
    {
        List<PreTestDraftAnswerRecord> savedAnswers =
            DatabaseManager.Instance.GetPreTestDraftAnswers(userId);

        bool loadedAnyAnswer = false;

        foreach (PreTestDraftAnswerRecord savedAnswer in savedAnswers)
        {
            if (savedAnswer == null ||
                string.IsNullOrWhiteSpace(savedAnswer.question_id) ||
                string.IsNullOrWhiteSpace(savedAnswer.selected_option))
            {
                continue;
            }

            string questionId = savedAnswer.question_id.Trim().ToUpperInvariant();

            if (questionId.Length != 3 ||
                questionId[0] != 'Q' ||
                !int.TryParse(questionId.Substring(1), out int questionNumber) ||
                questionNumber < 1 ||
                questionNumber > QuestionCount)
            {
                continue;
            }

            int optionIndex = OptionLetters.IndexOf(
                savedAnswer.selected_option.Trim().ToUpperInvariant()
            );

            if (optionIndex < 0 || optionIndex >= AnswerOptionCount)
            {
                continue;
            }

            selectedOptionByQuestion[questionNumber - 1] = optionIndex;
            RefreshAnswerSelection(questionNumber - 1);
            loadedAnyAnswer = true;
        }

        RefreshProgressIndicators();
        SetFinishButtonAvailability();
        return loadedAnyAnswer;
    }

    private bool LoadPostTestDraftAnswers(int userId)
    {
        List<PreTestDraftAnswerRecord> savedAnswers =
            DatabaseManager.Instance.GetPostTestDraftAnswers(userId);
        bool loadedAnyAnswer = false;

        foreach (PreTestDraftAnswerRecord savedAnswer in savedAnswers)
        {
            if (savedAnswer == null ||
                string.IsNullOrWhiteSpace(savedAnswer.question_id) ||
                string.IsNullOrWhiteSpace(savedAnswer.selected_option))
            {
                continue;
            }

            string questionId = savedAnswer.question_id.Trim().ToUpperInvariant();
            if (questionId.Length != 3 ||
                questionId[0] != 'Q' ||
                !int.TryParse(questionId.Substring(1), out int questionNumber) ||
                questionNumber < 1 ||
                questionNumber > QuestionCount)
            {
                continue;
            }

            int sourceOptionIndex = OptionLetters.IndexOf(
                savedAnswer.selected_option.Trim().ToUpperInvariant());
            if (sourceOptionIndex < 0 || sourceOptionIndex >= AnswerOptionCount)
            {
                continue;
            }

            selectedOptionByQuestion[questionNumber - 1] = sourceOptionIndex;
            loadedAnyAnswer = true;
        }

        for (int displayQuestionIndex = 0; displayQuestionIndex < QuestionCount; displayQuestionIndex++)
        {
            RefreshAnswerSelection(displayQuestionIndex);
        }

        RefreshProgressIndicators();
        SetFinishButtonAvailability();
        return loadedAnyAnswer;
    }

    private bool EnsurePostTestShuffleMaps(DatabaseManager databaseManager, int userId)
    {
        if (databaseManager == null || userId <= 0)
        {
            return false;
        }

        if (databaseManager.HasPostTestQuestionOrder(userId))
        {
            postTestQuestionOrder = databaseManager.GetPostTestQuestionOrder(userId);
        }
        else
        {
            postTestQuestionOrder = CreateShuffledOrder(QuestionCount);
            if (!databaseManager.SavePostTestQuestionOrder(userId, postTestQuestionOrder))
            {
                return false;
            }
        }

        if (postTestQuestionOrder == null || postTestQuestionOrder.Length != QuestionCount)
        {
            return false;
        }

        postTestOptionOrders = new int[QuestionCount][];
        for (int sourceQuestionIndex = 0; sourceQuestionIndex < QuestionCount; sourceQuestionIndex++)
        {
            if (databaseManager.HasPostTestOptionOrder(userId, sourceQuestionIndex))
            {
                postTestOptionOrders[sourceQuestionIndex] =
                    databaseManager.GetPostTestOptionOrder(userId, sourceQuestionIndex);
            }
            else
            {
                postTestOptionOrders[sourceQuestionIndex] = CreateShuffledOrder(AnswerOptionCount);
                if (!databaseManager.SavePostTestOptionOrder(
                        userId,
                        sourceQuestionIndex,
                        postTestOptionOrders[sourceQuestionIndex]))
                {
                    return false;
                }
            }

            if (postTestOptionOrders[sourceQuestionIndex] == null ||
                postTestOptionOrders[sourceQuestionIndex].Length != AnswerOptionCount)
            {
                return false;
            }
        }

        return true;
    }

    private int[] CreateShuffledOrder(int itemCount)
    {
        int[] order = new int[itemCount];
        for (int itemIndex = 0; itemIndex < itemCount; itemIndex++)
        {
            order[itemIndex] = itemIndex;
        }

        for (int itemIndex = itemCount - 1; itemIndex > 0; itemIndex--)
        {
            int swapIndex = Random.Range(0, itemIndex + 1);
            int temporaryValue = order[itemIndex];
            order[itemIndex] = order[swapIndex];
            order[swapIndex] = temporaryValue;
        }

        return order;
    }

    private bool HasFinalReviewBeenPresented(DatabaseManager databaseManager, int userId)
    {
        return databaseManager != null &&
               databaseManager.HasObjectiveNotificationBeenAnnounced(
                   userId,
                   ChecklistFinalReviewObjectiveId);
    }

    /// <summary>Displays the next question with a directional slide and fade.</summary>
    public void ShowNextQuestion()
    {
        if (!hasStartedThisAttempt || isSavePending || isQuestionTransitioning || currentQuestionIndex >= QuestionCount - 1)
        {
            return;
        }

        NavigateToQuestion(currentQuestionIndex + 1);
    }

    /// <summary>
    /// Displays the previous question without saving answers to the database.
    /// </summary>
    public void ShowPreviousQuestion()
    {
        if (!hasStartedThisAttempt || isSavePending || isQuestionTransitioning || currentQuestionIndex <= 0)
        {
            return;
        }

        NavigateToQuestion(currentQuestionIndex - 1);
    }

    /// <summary>
    /// Validates all ten selections, calculates correctness, and saves the active assessment.
    /// </summary>
    public void FinishPreTest()
    {
        if (!hasStartedThisAttempt ||
            isSavePending ||
            isQuestionTransitioning ||
            currentQuestionIndex != QuestionCount - 1 ||
            !AreAllQuestionsAnswered())
        {
            return;
        }

        for (int displayQuestionIndex = 0; displayQuestionIndex < QuestionCount; displayQuestionIndex++)
        {
            int sourceQuestionIndex = GetSourceQuestionIndex(displayQuestionIndex);
            if (selectedOptionByQuestion[sourceQuestionIndex] < 0)
            {
                currentQuestionIndex = displayQuestionIndex;
                ShowQuestion(currentQuestionIndex);
                Debug.LogWarning(
                    "Answer every question before finishing. Question " +
                    (displayQuestionIndex + 1) + " is unanswered.",
                    this);
                return;
            }

            if (correctOptionIndices == null ||
                correctOptionIndices.Length != QuestionCount ||
                correctOptionIndices[sourceQuestionIndex] < 0 ||
                correctOptionIndices[sourceQuestionIndex] >= AnswerOptionCount)
            {
                Debug.LogError(
                    "Set the correct A-D answer for every question in the ChecklistController Inspector before finishing.",
                    this);
                return;
            }
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null ||
            !databaseManager.IsDatabaseReady ||
            currentAssessmentUserId <= 0 ||
            databaseManager.CurrentUserId != currentAssessmentUserId)
        {
            Debug.LogError("The selected player profile is not available; assessment was not saved.", this);
            return;
        }

        int correctAnswerCount = 0;
        for (int sourceQuestionIndex = 0; sourceQuestionIndex < QuestionCount; sourceQuestionIndex++)
        {
            if (selectedOptionByQuestion[sourceQuestionIndex] == correctOptionIndices[sourceQuestionIndex])
            {
                correctAnswerCount++;
            }
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = canvas == null ? null : canvas.rootCanvas;
        SaveStatusToastController saveStatusToast = rootCanvas == null
            ? null
            : rootCanvas.GetComponent<SaveStatusToastController>();
        if (saveStatusToast == null)
        {
            Debug.LogError("Checklist requires a SaveStatusToastController on the root Canvas.", this);
            return;
        }

        int userId = currentAssessmentUserId;
        bool savingPostTest = isPostTestMode;
        isSavePending = true;
        SetFinishButtonAvailability();
        if (savingPostTest)
        {
            CloseChecklistForPostTestSave();
            saveStatusToast.RunScenarioSave(
                () => databaseManager.SavePostTest(userId, correctAnswerCount),
                saved => CompleteAssessmentSave(saved, userId, true));
        }
        else
        {
            saveStatusToast.RunSave(
                () => databaseManager.SavePreTest(
                    userId,
                    correctAnswerCount,
                    PreTestCheckpointProgressPercent),
                saved => CompleteAssessmentSave(saved, userId, false),
                SaveToastMilestone.PreTestCompletion);
        }
    }

    private void CloseChecklistForPostTestSave()
    {
        hasStartedThisAttempt = false;
        isQuestionTransitioning = false;
        SetQuestionPanelsActive(false);
        homeView.SetActive(false);
        inGameView.SetActive(false);
        emptyView.SetActive(false);
        SetCloseControls(false, false);
        ChecklistCloseRequested?.Invoke();
    }

    private void CompleteAssessmentSave(bool assessmentSaved, int userId, bool savedPostTest)
    {
        isSavePending = false;
        if (!assessmentSaved)
        {
            Debug.LogError(
                savedPostTest
                    ? "Post-test could not be saved. You can correct the issue and try Finish again."
                    : "Pre-test could not be saved. You can correct the issue and try Finish again.",
                this);
            SetFinishButtonAvailability();
            return;
        }

        hasStartedThisAttempt = false;
        if (!savedPostTest)
        {
            ShowEmptyView(true);
            PreTestCompleted?.Invoke();
        }

        if (assessmentSaved && savedPostTest)
        {
            PostTestCompletedAndSaved?.Invoke(userId);
        }

        Debug.Log(
            (savedPostTest ? "Post-test" : "Pre-test") +
            " completed and saved for user ID " + userId + ".",
            this);
    }

    private void ShowEmptyView(bool isPreTestComplete)
    {
        homeView.SetActive(false);
        inGameView.SetActive(false);
        emptyView.SetActive(true);
        SetQuestionPanelsActive(false);
        SetCloseControls(true, false);
        startButton.gameObject.SetActive(false);
        continueButtonObject.SetActive(false);

        if (!isPreTestComplete)
        {
            return;
        }

        SetHomeProgress(true, false);
        RefreshProgressIndicators();
        SetFinishButtonAvailability();
    }

    /// <summary>
    /// Hides the Checklist views and requests that the desktop launcher close its window.
    /// </summary>
    public void CloseChecklist()
    {
        if (isSavePending)
        {
            return;
        }

        if (questionTransitionCoroutine != null)
        {
            StopCoroutine(questionTransitionCoroutine);
            questionTransitionCoroutine = null;
        }

        isQuestionTransitioning = false;
        hasStartedThisAttempt = false;

        if (homeView != null)
        {
            homeView.SetActive(false);
        }

        if (inGameView != null)
        {
            inGameView.SetActive(false);
        }

        if (emptyView != null)
        {
            emptyView.SetActive(false);
        }

        SetQuestionPanelsActive(false);
        SetCloseControls(false, false);
        ChecklistCloseRequested?.Invoke();
    }

    private void SetCloseControls(bool homeVisible, bool inGameVisible)
    {
        if (closeButtonObject != null && closeButtonObject == inGameCloseButtonObject)
        {
            closeButtonObject.SetActive(homeVisible || inGameVisible);
            return;
        }

        if (closeButtonObject != null)
        {
            closeButtonObject.SetActive(homeVisible);
        }

        if (inGameCloseButtonObject != null)
        {
            inGameCloseButtonObject.SetActive(inGameVisible);
        }
    }



    private bool InitializeReferences()
    {
        Transform homeTransform = transform.Find("Home");
        Transform inGameTransform = transform.Find("InGame");
        Transform emptyTransform = transform.Find("Empty");
        if (homeTransform == null || inGameTransform == null || emptyTransform == null)
        {
            Debug.LogError("ChecklistController requires Home, InGame, and Empty children.", this);
            return false;
        }

        homeView = homeTransform.gameObject;
        inGameView = inGameTransform.gameObject;
        emptyView = emptyTransform.gameObject;
        startButton = FindButton(homeTransform, "Card/GameButton/StartButton", true);
        continueButtonObject = FindGameObject(homeTransform, "Card/GameButton/ContinueButton", true);
        closeButtonObject = FindGameObject(homeTransform, "CloseButton", false);
        if (closeButtonObject == null)
        {
            closeButtonObject = FindGameObject(transform, "CloseButton", true);
        }

        inGameCloseButtonObject = FindGameObject(inGameTransform, "CloseButton", false);
        if (inGameCloseButtonObject == null)
        {
            inGameCloseButtonObject = closeButtonObject;
        }

        if (startButton == null ||
            continueButtonObject == null ||
            closeButtonObject == null ||
            inGameCloseButtonObject == null)
        {
            Debug.LogError("ChecklistController could not find all required close/start buttons.", this);
            return false;
        }

        Transform selectedAnswerTransform = inGameTransform.Find("SelectAnswer");
        Image selectedAnswerImage = selectedAnswerTransform == null
            ? null
            : selectedAnswerTransform.GetComponent<Image>();
        if (selectedAnswerImage == null)
        {
            Debug.LogError(
                "ChecklistController requires InGame/SelectAnswer with an Image component.",
                this);
            return false;
        }

        selectedAnswerSprite = selectedAnswerImage.sprite;
        if (selectedAnswerSprite == null)
        {
            Debug.LogError(
                "ChecklistController requires the SelectAnswer Image to have a selected answer sprite.",
                this);
            return false;
        }

        answerButtons = new Button[QuestionCount][];
        answerBackgroundImages = new Image[QuestionCount][];
        answerBackgroundBaseSprites = new Sprite[QuestionCount][];
        answerBackgroundBaseColors = new Color[QuestionCount][];
        nextButtons = new Button[QuestionCount];
        previousButtons = new Button[QuestionCount];
        progressButtons = new Button[QuestionCount];
        progressImages = new Image[QuestionCount];
        progressLabels = new TMP_Text[QuestionCount];
        progressMarkerTransforms = new RectTransform[QuestionCount];
        progressMarkerBaseScales = new Vector3[QuestionCount];
        progressLabelBaseScales = new Vector3[QuestionCount];
        questionPanels = new GameObject[QuestionCount];
        questionPanelTransforms = new RectTransform[QuestionCount];
        questionCanvasGroups = new CanvasGroup[QuestionCount];
        questionRestingPositions = new Vector2[QuestionCount];
        answerOptionLabels = new TMP_Text[QuestionCount][];
        answerLineImages = new Image[QuestionCount][];
        answerTextLabels = new TMP_Text[QuestionCount][];
        answerOptionBaseColors = new Color[QuestionCount][];
        answerLineBaseColors = new Color[QuestionCount][];
        answerTextBaseColors = new Color[QuestionCount][];
        authoredAnswerTexts = new string[QuestionCount][];
        authoredAnswerOptionLabels = new string[QuestionCount][];
        questionTitleLabels = new TMP_Text[QuestionCount];
        questionSubtitleLabels = new TMP_Text[QuestionCount];
        questionCardTitleLabels = new TMP_Text[QuestionCount];
        questionCardSubtitleLabels = new TMP_Text[QuestionCount];
        questionScenarioImages = new Image[QuestionCount];
        authoredQuestionTitles = new string[QuestionCount];
        authoredQuestionSubtitles = new string[QuestionCount];
        authoredQuestionCardTitles = new string[QuestionCount];
        authoredQuestionCardSubtitles = new string[QuestionCount];
        authoredQuestionScenarioSprites = new Sprite[QuestionCount];
        homeQuestionTitleLabels = new TMP_Text[QuestionCount];
        homeQuestionSubtitleLabels = new TMP_Text[QuestionCount];
        homeQuestionNumberLabels = new TMP_Text[QuestionCount];
        homeQuestionIcons = new Image[QuestionCount];
        authoredHomeQuestionTitles = new string[QuestionCount];
        authoredHomeQuestionSubtitles = new string[QuestionCount];
        authoredHomeQuestionSprites = new Sprite[QuestionCount];
        checklistCheckedIcons = new GameObject[QuestionCount];
        checklistUncheckedIcons = new GameObject[QuestionCount];
        statusPendingIcons = new GameObject[QuestionCount];
        statusCompleteIcons = new GameObject[QuestionCount];

        Transform progressIndicatorTransform = inGameTransform.Find("ProgressIndicator");
        if (progressIndicatorTransform == null)
        {
            Debug.LogError("ChecklistController could not find the ProgressIndicator.", this);
            return false;
        }

        string[] progressExampleNames = { "Current", "Answered", "Unanswered" };
        Image[] progressExampleImages = new Image[progressExampleNames.Length];
        progressExampleObjects = new GameObject[progressExampleNames.Length];
        for (int exampleIndex = 0; exampleIndex < progressExampleNames.Length; exampleIndex++)
        {
            Transform exampleTransform = progressIndicatorTransform.Find(progressExampleNames[exampleIndex]);
            Image exampleImage = exampleTransform == null
                ? null
                : exampleTransform.GetComponent<Image>();
            if (exampleImage == null || exampleImage.sprite == null)
            {
                Debug.LogError(
                    "ChecklistController requires Current, Answered, and Unanswered progress images.",
                    this);
                return false;
            }

            progressExampleImages[exampleIndex] = exampleImage;
            progressExampleObjects[exampleIndex] = exampleTransform.gameObject;
        }

        currentProgressSprite = progressExampleImages[0].sprite;
        answeredProgressSprite = progressExampleImages[1].sprite;
        unansweredProgressSprite = progressExampleImages[2].sprite;

        Transform questionMarkersTransform = progressIndicatorTransform.Find(QuestionMarkersName);
        if (questionMarkersTransform == null)
        {
            Debug.LogError("ChecklistController could not find the QuestionMarkers row.", this);
            return false;
        }

        for (int questionIndex = 0; questionIndex < QuestionCount; questionIndex++)
        {
            Transform markerTransform = questionMarkersTransform.Find("Question" + (questionIndex + 1));
            Transform labelTransform = markerTransform == null ? null : markerTransform.Find("Label");
            progressButtons[questionIndex] = markerTransform == null
                ? null
                : markerTransform.GetComponent<Button>();
            progressImages[questionIndex] = markerTransform == null
                ? null
                : markerTransform.GetComponent<Image>();
            progressLabels[questionIndex] = labelTransform == null
                ? null
                : labelTransform.GetComponent<TMP_Text>();
            progressMarkerTransforms[questionIndex] = markerTransform as RectTransform;

            if (progressButtons[questionIndex] == null ||
                progressImages[questionIndex] == null ||
                progressLabels[questionIndex] == null ||
                progressMarkerTransforms[questionIndex] == null)
            {
                Debug.LogError(
                    "ChecklistController requires a RectTransform, Button, Image, and numbered Label for progress marker " +
                    (questionIndex + 1) + ".",
                    this);
                return false;
            }

            progressMarkerBaseScales[questionIndex] =
                progressMarkerTransforms[questionIndex].localScale;
            progressLabelBaseScales[questionIndex] =
                progressLabels[questionIndex].transform.localScale;
        }

        for (int questionIndex = 0; questionIndex < QuestionCount; questionIndex++)
        {
            int questionNumber = questionIndex + 1;
            Transform questionTransform = inGameTransform.Find("Question" + questionNumber);
            if (questionTransform == null)
            {
                Debug.LogError("Missing Checklist Question" + questionNumber + " panel.", this);
                return false;
            }

            questionPanels[questionIndex] = questionTransform.gameObject;
            questionPanelTransforms[questionIndex] = questionTransform as RectTransform;
            questionCanvasGroups[questionIndex] = questionTransform.GetComponent<CanvasGroup>();
            if (questionPanelTransforms[questionIndex] == null ||
                questionCanvasGroups[questionIndex] == null)
            {
                Debug.LogError(
                    "Checklist Question" + questionNumber + " requires a RectTransform and CanvasGroup.",
                    this);
                return false;
            }

            questionRestingPositions[questionIndex] =
                questionPanelTransforms[questionIndex].anchoredPosition;
            questionTitleLabels[questionIndex] = FindText(questionTransform, "Title", true);
            questionSubtitleLabels[questionIndex] = FindText(questionTransform, "Subtitle", true);
            questionCardTitleLabels[questionIndex] = FindText(questionTransform, "Card/Title", true);
            questionCardSubtitleLabels[questionIndex] = FindText(questionTransform, "Card/Subtitle", true);
            Transform scenarioTransform = questionTransform.Find("Scenario");
            questionScenarioImages[questionIndex] = scenarioTransform == null
                ? null
                : scenarioTransform.GetComponent<Image>();
            if (questionTitleLabels[questionIndex] == null ||
                questionSubtitleLabels[questionIndex] == null ||
                questionCardTitleLabels[questionIndex] == null ||
                questionCardSubtitleLabels[questionIndex] == null ||
                questionScenarioImages[questionIndex] == null)
            {
                Debug.LogError("Checklist Question" + questionNumber + " is missing its title, subtitle, card text, or scenario Image.", this);
                return false;
            }

            authoredQuestionTitles[questionIndex] = questionTitleLabels[questionIndex].text;
            authoredQuestionSubtitles[questionIndex] = questionSubtitleLabels[questionIndex].text;
            authoredQuestionCardTitles[questionIndex] = questionCardTitleLabels[questionIndex].text;
            authoredQuestionCardSubtitles[questionIndex] = questionCardSubtitleLabels[questionIndex].text;
            authoredQuestionScenarioSprites[questionIndex] = questionScenarioImages[questionIndex].sprite;
            answerButtons[questionIndex] = new Button[AnswerOptionCount];
            answerBackgroundImages[questionIndex] = new Image[AnswerOptionCount];
            answerBackgroundBaseSprites[questionIndex] = new Sprite[AnswerOptionCount];
            answerBackgroundBaseColors[questionIndex] = new Color[AnswerOptionCount];
            answerOptionLabels[questionIndex] = new TMP_Text[AnswerOptionCount];
            answerLineImages[questionIndex] = new Image[AnswerOptionCount];
            answerTextLabels[questionIndex] = new TMP_Text[AnswerOptionCount];
            answerOptionBaseColors[questionIndex] = new Color[AnswerOptionCount];
            answerLineBaseColors[questionIndex] = new Color[AnswerOptionCount];
            answerTextBaseColors[questionIndex] = new Color[AnswerOptionCount];
            authoredAnswerTexts[questionIndex] = new string[AnswerOptionCount];
            authoredAnswerOptionLabels[questionIndex] = new string[AnswerOptionCount];

            for (int optionIndex = 0; optionIndex < AnswerOptionCount; optionIndex++)
            {
                string answerName = "Answer/Answer" + OptionLetters[optionIndex];
                Transform answerTransform = questionTransform.Find(answerName);
                answerButtons[questionIndex][optionIndex] = FindButton(
                    questionTransform,
                    answerName,
                    true
                );

                if (answerButtons[questionIndex][optionIndex] == null || answerTransform == null)
                {
                    return false;
                }

                answerBackgroundImages[questionIndex][optionIndex] =
                    answerTransform.GetComponent<Image>();
                if (answerBackgroundImages[questionIndex][optionIndex] == null)
                {
                    Debug.LogError(
                        "ChecklistController requires an Image on 'Question" +
                        questionNumber + "/" + answerName + "'.",
                        this);
                    return false;
                }

                Transform optionTransform = answerTransform.Find("Option");
                Transform lineTransform = answerTransform.Find("Line");
                Transform textTransform = answerTransform.Find("Text");
                answerOptionLabels[questionIndex][optionIndex] = optionTransform == null
                    ? null
                    : optionTransform.GetComponent<TMP_Text>();
                answerLineImages[questionIndex][optionIndex] = lineTransform == null
                    ? null
                    : lineTransform.GetComponent<Image>();
                answerTextLabels[questionIndex][optionIndex] = textTransform == null
                    ? null
                    : textTransform.GetComponent<TMP_Text>();

                if (answerOptionLabels[questionIndex][optionIndex] == null ||
                    answerLineImages[questionIndex][optionIndex] == null ||
                    answerTextLabels[questionIndex][optionIndex] == null)
                {
                    Debug.LogError(
                        "ChecklistController requires Option TMP_Text, Line Image, and Text TMP_Text at 'Question" +
                        questionNumber + "/" + answerName + "'.",
                        this);
                    return false;
                }

                answerBackgroundBaseSprites[questionIndex][optionIndex] =
                    answerBackgroundImages[questionIndex][optionIndex].sprite;
                answerBackgroundBaseColors[questionIndex][optionIndex] =
                    answerBackgroundImages[questionIndex][optionIndex].color;
                answerOptionBaseColors[questionIndex][optionIndex] =
                    answerOptionLabels[questionIndex][optionIndex].color;
                answerLineBaseColors[questionIndex][optionIndex] =
                    answerLineImages[questionIndex][optionIndex].color;
                answerTextBaseColors[questionIndex][optionIndex] =
                    answerTextLabels[questionIndex][optionIndex].color;
                authoredAnswerTexts[questionIndex][optionIndex] =
                    answerTextLabels[questionIndex][optionIndex].text;
                authoredAnswerOptionLabels[questionIndex][optionIndex] =
                    answerOptionLabels[questionIndex][optionIndex].text;
            }

            nextButtons[questionIndex] = FindButton(
                questionTransform,
                "NextButton",
                questionIndex < QuestionCount - 1
            );
            previousButtons[questionIndex] = FindButton(
                questionTransform,
                "BackButton",
                questionIndex > 0
            );

            if ((questionIndex < QuestionCount - 1 && nextButtons[questionIndex] == null) ||
                (questionIndex > 0 && previousButtons[questionIndex] == null))
            {
                return false;
            }

            Transform checklistItem = homeView.transform.Find(
                "Checklist/Item" + questionNumber
            );
            Transform questionRow = homeView.transform.Find(
                "Content/Question" + questionNumber
            );
            if (questionRow == null)
            {
                Debug.LogError(
                    "Missing Checklist Home question row at 'Content/Question" +
                    questionNumber + "'.",
                    this
                );
                return false;
            }

            homeQuestionTitleLabels[questionIndex] = FindText(questionRow, "Title", true);
            homeQuestionSubtitleLabels[questionIndex] = FindText(questionRow, "Subtitle", true);
            homeQuestionNumberLabels[questionIndex] = FindText(questionRow, "Bullet/Number", true);
            Transform homeIconTransform = questionRow.Find("Icon");
            homeQuestionIcons[questionIndex] = homeIconTransform == null
                ? null
                : homeIconTransform.GetComponent<Image>();
            if (homeQuestionTitleLabels[questionIndex] == null ||
                homeQuestionSubtitleLabels[questionIndex] == null ||
                homeQuestionNumberLabels[questionIndex] == null ||
                homeQuestionIcons[questionIndex] == null)
            {
                Debug.LogError("Checklist Home Question" + questionNumber + " is missing its title, subtitle, icon, or bullet number.", this);
                return false;
            }

            authoredHomeQuestionTitles[questionIndex] = homeQuestionTitleLabels[questionIndex].text;
            authoredHomeQuestionSubtitles[questionIndex] = homeQuestionSubtitleLabels[questionIndex].text;
            authoredHomeQuestionSprites[questionIndex] = homeQuestionIcons[questionIndex].sprite;

            if (checklistItem != null)
            {
                checklistCheckedIcons[questionIndex] = FindGameObject(
                    checklistItem,
                    "Check",
                    false
                );
                checklistUncheckedIcons[questionIndex] = FindGameObject(
                    checklistItem,
                    "Uncheck",
                    false
                );
            }

            statusPendingIcons[questionIndex] = FindGameObject(
                questionRow,
                "Status/Pending",
                true
            );
            statusCompleteIcons[questionIndex] = FindGameObject(
                questionRow,
                "Status/Complete",
                true
            );

            if (statusPendingIcons[questionIndex] == null ||
                statusCompleteIcons[questionIndex] == null)
            {
                return false;
            }
        }

        finishButton = FindButton(
            questionPanels[QuestionCount - 1].transform,
            "FinishButton",
            true
        );
        if (finishButton == null)
        {
            return false;
        }

        return true;
    }

    private void BindUiEvents()
    {
        startButton.onClick.AddListener(StartPreTest);
        continueButtonObject.GetComponent<Button>().onClick.AddListener(StartPreTest);
        Button homeCloseButton = closeButtonObject.GetComponent<Button>();
        homeCloseButton.onClick.AddListener(CloseChecklist);

        Button inGameCloseButton = inGameCloseButtonObject.GetComponent<Button>();
        if (inGameCloseButton != homeCloseButton)
        {
            inGameCloseButton.onClick.AddListener(CloseChecklist);
        }

        for (int questionIndex = 0; questionIndex < QuestionCount; questionIndex++)
        {
            int capturedQuestionIndex = questionIndex;
            for (int optionIndex = 0; optionIndex < AnswerOptionCount; optionIndex++)
            {
                int capturedOptionIndex = optionIndex;
                Button answerButton = answerButtons[questionIndex][optionIndex];
                answerButton.transition = Selectable.Transition.None;
                answerButton.onClick.AddListener(
                    () => SelectAnswerForQuestion(
                        capturedQuestionIndex,
                        capturedOptionIndex
                    )
                );
            }

            if (nextButtons[questionIndex] != null)
            {
                nextButtons[questionIndex].onClick.AddListener(ShowNextQuestion);
            }

            if (previousButtons[questionIndex] != null)
            {
                previousButtons[questionIndex].onClick.AddListener(ShowPreviousQuestion);
            }

            int capturedProgressQuestionIndex = questionIndex;
            progressButtons[questionIndex].onClick.AddListener(
                () => OnProgressMarkerClicked(capturedProgressQuestionIndex)
            );
        }

        finishButton.onClick.AddListener(FinishPreTest);
        finishButton.interactable = false;
    }

    private void SelectAnswerForQuestion(int questionIndex, int optionIndex)
    {
        if (questionIndex != currentQuestionIndex)
        {
            return;
        }

        SelectAnswer(optionIndex);
    }

    private void ShowQuestion(int questionIndex)
    {
        currentQuestionIndex = Mathf.Clamp(questionIndex, 0, QuestionCount - 1);
        SetQuestionPanelsActive(false);

        GameObject questionPanel = questionPanels[currentQuestionIndex];
        RectTransform questionTransform = questionPanelTransforms[currentQuestionIndex];
        CanvasGroup questionGroup = questionCanvasGroups[currentQuestionIndex];
        questionTransform.anchoredPosition = questionRestingPositions[currentQuestionIndex];
        questionGroup.alpha = 1f;
        questionGroup.interactable = true;
        questionGroup.blocksRaycasts = true;
        questionPanel.SetActive(true);

        RefreshAnswerSelection(currentQuestionIndex);
        RefreshProgressIndicators();
        SetFinishButtonAvailability();
    }

    private void OnProgressMarkerClicked(int questionIndex)
    {
        NavigateToQuestion(questionIndex);
    }

    private void NavigateToQuestion(int targetQuestionIndex)
    {
        if (!hasStartedThisAttempt ||
            isSavePending ||
            isQuestionTransitioning ||
            targetQuestionIndex < 0 ||
            targetQuestionIndex >= QuestionCount ||
            targetQuestionIndex == currentQuestionIndex)
        {
            return;
        }

        int previousQuestionIndex = currentQuestionIndex;
        int direction = targetQuestionIndex > previousQuestionIndex ? 1 : -1;
        currentQuestionIndex = targetQuestionIndex;
        isQuestionTransitioning = true;
        RefreshProgressIndicators();
        SetFinishButtonAvailability();

        questionTransitionCoroutine = StartCoroutine(
            AnimateQuestionTransition(previousQuestionIndex, targetQuestionIndex, direction)
        );
    }

    private IEnumerator AnimateQuestionTransition(
        int previousQuestionIndex,
        int targetQuestionIndex,
        int direction)
    {
        GameObject previousPanel = questionPanels[previousQuestionIndex];
        RectTransform previousTransform = questionPanelTransforms[previousQuestionIndex];
        CanvasGroup previousGroup = questionCanvasGroups[previousQuestionIndex];
        Vector2 previousRestingPosition = questionRestingPositions[previousQuestionIndex];

        GameObject targetPanel = questionPanels[targetQuestionIndex];
        RectTransform targetTransform = questionPanelTransforms[targetQuestionIndex];
        CanvasGroup targetGroup = questionCanvasGroups[targetQuestionIndex];
        Vector2 targetRestingPosition = questionRestingPositions[targetQuestionIndex];

        targetPanel.SetActive(true);
        previousGroup.interactable = false;
        previousGroup.blocksRaycasts = false;
        targetGroup.interactable = false;
        targetGroup.blocksRaycasts = false;
        targetGroup.alpha = 0f;
        targetTransform.anchoredPosition = targetRestingPosition +
            new Vector2(direction * questionTransitionDistance, 0f);

        float duration = Mathf.Max(
            questionTransitionDurationSeconds,
            MinimumQuestionTransitionDurationSeconds);
        float elapsedSeconds = 0f;

        while (elapsedSeconds < duration)
        {
            elapsedSeconds += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsedSeconds / duration);
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

            previousGroup.alpha = 1f - easedProgress;
            previousTransform.anchoredPosition = previousRestingPosition +
                new Vector2(-direction * questionTransitionDistance * easedProgress, 0f);
            targetGroup.alpha = easedProgress;
            targetTransform.anchoredPosition = targetRestingPosition +
                new Vector2(direction * questionTransitionDistance * (1f - easedProgress), 0f);

            yield return null;
        }

        previousGroup.alpha = 1f;
        previousTransform.anchoredPosition = previousRestingPosition;
        previousGroup.interactable = true;
        previousGroup.blocksRaycasts = true;
        previousPanel.SetActive(false);

        targetGroup.alpha = 1f;
        targetTransform.anchoredPosition = targetRestingPosition;
        targetGroup.interactable = true;
        targetGroup.blocksRaycasts = true;
        targetPanel.SetActive(true);

        isQuestionTransitioning = false;
        questionTransitionCoroutine = null;
        RefreshProgressIndicators();
        SetFinishButtonAvailability();
    }

    private void SetQuestionPanelsActive(bool isActive)
    {
        if (questionPanels == null)
        {
            return;
        }

        for (int questionIndex = 0; questionIndex < questionPanels.Length; questionIndex++)
        {
            if (questionPanels[questionIndex] == null)
            {
                continue;
            }

            if (questionPanelTransforms != null && questionPanelTransforms[questionIndex] != null)
            {
                questionPanelTransforms[questionIndex].anchoredPosition =
                    questionRestingPositions[questionIndex];
            }

            if (questionCanvasGroups != null && questionCanvasGroups[questionIndex] != null)
            {
                questionCanvasGroups[questionIndex].alpha = 1f;
                questionCanvasGroups[questionIndex].interactable = true;
                questionCanvasGroups[questionIndex].blocksRaycasts = true;
            }

            questionPanels[questionIndex].SetActive(isActive);
        }
    }

    private void RefreshProgressIndicators()
    {
        if (progressButtons == null || selectedOptionByQuestion == null)
        {
            return;
        }

        for (int questionIndex = 0; questionIndex < QuestionCount; questionIndex++)
        {
            if (progressButtons[questionIndex] == null ||
                progressImages[questionIndex] == null ||
                progressLabels[questionIndex] == null ||
                progressMarkerTransforms[questionIndex] == null)
            {
                continue;
            }

            int sourceQuestionIndex = GetSourceQuestionIndex(questionIndex);
            bool isCurrentQuestion =
                hasStartedThisAttempt && questionIndex == currentQuestionIndex;
            if (isCurrentQuestion)
            {
                progressImages[questionIndex].sprite = currentProgressSprite;
                progressMarkerTransforms[questionIndex].localScale =
                    progressMarkerBaseScales[questionIndex] * CurrentProgressMarkerScaleMultiplier;
                progressLabels[questionIndex].transform.localScale =
                    progressLabelBaseScales[questionIndex] / CurrentProgressMarkerScaleMultiplier;
            }
            else
            {
                progressImages[questionIndex].sprite =
                    selectedOptionByQuestion[sourceQuestionIndex] >= 0
                        ? answeredProgressSprite
                        : unansweredProgressSprite;
                progressMarkerTransforms[questionIndex].localScale =
                    progressMarkerBaseScales[questionIndex];
                progressLabels[questionIndex].transform.localScale =
                    progressLabelBaseScales[questionIndex];
            }

            progressLabels[questionIndex].text = (questionIndex + 1).ToString();
            progressButtons[questionIndex].interactable =
                hasStartedThisAttempt && !isQuestionTransitioning;
        }
    }

    private bool AreAllQuestionsAnswered()
    {
        if (selectedOptionByQuestion == null || selectedOptionByQuestion.Length != QuestionCount)
        {
            return false;
        }

        for (int questionIndex = 0; questionIndex < QuestionCount; questionIndex++)
        {
            if (selectedOptionByQuestion[questionIndex] < 0 ||
                selectedOptionByQuestion[questionIndex] >= AnswerOptionCount)
            {
                return false;
            }
        }

        return true;
    }

    private void SetFinishButtonAvailability()
    {
        if (finishButton != null)
        {
            finishButton.interactable =
                hasStartedThisAttempt &&
                !isSavePending &&
                !isQuestionTransitioning &&
                currentQuestionIndex == QuestionCount - 1 &&
                AreAllQuestionsAnswered();
        }
    }

    private void SetProgressExampleObjectsActive(bool isActive)
    {
        if (progressExampleObjects == null)
        {
            return;
        }

        for (int exampleIndex = 0; exampleIndex < progressExampleObjects.Length; exampleIndex++)
        {
            if (progressExampleObjects[exampleIndex] != null)
            {
                progressExampleObjects[exampleIndex].SetActive(isActive);
            }
        }
    }

    private void RefreshAnswerSelection(int displayQuestionIndex)
    {
        int sourceQuestionIndex = GetSourceQuestionIndex(displayQuestionIndex);
        int selectedSourceOption = selectedOptionByQuestion[sourceQuestionIndex];
        for (int displayOptionIndex = 0; displayOptionIndex < AnswerOptionCount; displayOptionIndex++)
        {
            int sourceOptionIndex = GetSourceOptionIndex(sourceQuestionIndex, displayOptionIndex);
            bool isSelected = sourceOptionIndex == selectedSourceOption;
            Image answerBackground = answerBackgroundImages[displayQuestionIndex][displayOptionIndex];
            answerBackground.sprite = isSelected
                ? selectedAnswerSprite
                : answerBackgroundBaseSprites[displayQuestionIndex][displayOptionIndex];
            answerBackground.color = isSelected
                ? Color.white
                : answerBackgroundBaseColors[displayQuestionIndex][displayOptionIndex];

            answerOptionLabels[displayQuestionIndex][displayOptionIndex].color = isSelected
                ? Color.white
                : answerOptionBaseColors[displayQuestionIndex][displayOptionIndex];
            answerLineImages[displayQuestionIndex][displayOptionIndex].color = isSelected
                ? Color.white
                : answerLineBaseColors[displayQuestionIndex][displayOptionIndex];
            answerTextLabels[displayQuestionIndex][displayOptionIndex].color = isSelected
                ? Color.white
                : answerTextBaseColors[displayQuestionIndex][displayOptionIndex];
        }
    }

    private void ResetRuntimeAnswers()
    {
        if (selectedOptionByQuestion == null)
        {
            return;
        }

        for (int questionIndex = 0; questionIndex < selectedOptionByQuestion.Length; questionIndex++)
        {
            selectedOptionByQuestion[questionIndex] = -1;
            if (answerButtons != null && answerButtons[questionIndex] != null)
            {
                RefreshAnswerSelection(questionIndex);
            }
        }

        RefreshProgressIndicators();
        SetFinishButtonAvailability();
    }

    private void SetHomeProgress(bool isPersistedComplete, bool hasDraftAnswers)
    {
        if (selectedOptionByQuestion == null)
        {
            return;
        }

        for (int displayQuestionIndex = 0;
             displayQuestionIndex < QuestionCount;
             displayQuestionIndex++)
        {
            int sourceQuestionIndex = GetSourceQuestionIndex(displayQuestionIndex);
            bool questionHasDraftAnswer =
                hasDraftAnswers && selectedOptionByQuestion[sourceQuestionIndex] >= 0;
            bool questionIsComplete = isPersistedComplete || questionHasDraftAnswer;

            if (checklistCheckedIcons[displayQuestionIndex] != null)
            {
                checklistCheckedIcons[displayQuestionIndex].SetActive(questionIsComplete);
            }

            if (checklistUncheckedIcons[displayQuestionIndex] != null)
            {
                checklistUncheckedIcons[displayQuestionIndex].SetActive(!questionIsComplete);
            }

            if (statusPendingIcons[displayQuestionIndex] != null)
            {
                statusPendingIcons[displayQuestionIndex].SetActive(!questionIsComplete);
            }

            if (statusCompleteIcons[displayQuestionIndex] != null)
            {
                statusCompleteIcons[displayQuestionIndex].SetActive(questionIsComplete);
            }
        }
    }

    private void ApplyContentOrder()
    {
        if (questionTitleLabels == null || homeQuestionTitleLabels == null || authoredAnswerTexts == null)
        {
            return;
        }

        for (int displayQuestionIndex = 0; displayQuestionIndex < QuestionCount; displayQuestionIndex++)
        {
            int sourceQuestionIndex = GetSourceQuestionIndex(displayQuestionIndex);
            if (sourceQuestionIndex < 0 || sourceQuestionIndex >= QuestionCount)
            {
                continue;
            }

            questionTitleLabels[displayQuestionIndex].text = authoredQuestionTitles[sourceQuestionIndex];
            questionSubtitleLabels[displayQuestionIndex].text = authoredQuestionSubtitles[sourceQuestionIndex];
            questionCardTitleLabels[displayQuestionIndex].text = authoredQuestionCardTitles[sourceQuestionIndex];
            questionCardSubtitleLabels[displayQuestionIndex].text = authoredQuestionCardSubtitles[sourceQuestionIndex];
            questionScenarioImages[displayQuestionIndex].sprite = authoredQuestionScenarioSprites[sourceQuestionIndex];

            homeQuestionTitleLabels[displayQuestionIndex].text = authoredHomeQuestionTitles[sourceQuestionIndex];
            homeQuestionSubtitleLabels[displayQuestionIndex].text = authoredHomeQuestionSubtitles[sourceQuestionIndex];
            homeQuestionIcons[displayQuestionIndex].sprite = authoredHomeQuestionSprites[sourceQuestionIndex];
            homeQuestionNumberLabels[displayQuestionIndex].text = (displayQuestionIndex + 1).ToString();

            for (int displayOptionIndex = 0; displayOptionIndex < AnswerOptionCount; displayOptionIndex++)
            {
                int sourceOptionIndex = GetSourceOptionIndex(sourceQuestionIndex, displayOptionIndex);
                answerOptionLabels[displayQuestionIndex][displayOptionIndex].text = isPostTestMode
                    ? OptionLetters[displayOptionIndex].ToString()
                    : authoredAnswerOptionLabels[displayQuestionIndex][displayOptionIndex];
                answerTextLabels[displayQuestionIndex][displayOptionIndex].text =
                    authoredAnswerTexts[sourceQuestionIndex][sourceOptionIndex];
            }
        }
    }

    private TMP_Text FindText(Transform parent, string relativePath, bool required)
    {
        Transform textTransform = parent.Find(relativePath);
        TMP_Text text = textTransform == null
            ? null
            : textTransform.GetComponent<TMP_Text>();
        if (text == null && required)
        {
            Debug.LogError(
                "ChecklistController could not find TMP_Text at '" +
                relativePath + "' below '" + parent.name + "'.",
                this);
        }

        return text;
    }

    private Button FindButton(Transform parent, string relativePath, bool required)
    {
        Transform buttonTransform = parent.Find(relativePath);
        Button button = buttonTransform == null
            ? null
            : buttonTransform.GetComponent<Button>();

        if (button == null && required)
        {
            Debug.LogError(
                "ChecklistController could not find Button at '" +
                relativePath + "' below '" + parent.name + "'.",
                this
            );
        }

        return button;
    }

    private GameObject FindGameObject(Transform parent, string relativePath, bool required)
    {
        Transform childTransform = parent.Find(relativePath);
        if (childTransform == null && required)
        {
            Debug.LogError(
                "ChecklistController could not find '" +
                relativePath + "' below '" + parent.name + "'.",
                this
            );
        }

        return childTransform == null ? null : childTransform.gameObject;
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class ProfileSelectManager : MonoBehaviour
{
    private const string LoginScenePath = "Assets/Scenes/LoginScene.unity";
    private const string CutsceneScenePath = "Assets/Scenes/Cutscene.unity";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
    private const string InitialProfileCheckpointId = "profile-created";
    private const string LegacyInitialProfileCheckpointId = "START";

    private enum SlotState
    {
        NewGame,
        Continue
    }

    [System.Serializable]
    private class ProfileSlot
    {
        [Header("Cards")]
        public GameObject continueCard;
        public GameObject newGameCard;

        [Header("Card Canvas Groups")]
        public CanvasGroup continueGroup;
        public CanvasGroup newGameGroup;

        [Header("Buttons")]
        public UnityEngine.UI.Button continueButton;
        public UnityEngine.UI.Button newGameButton;
        public UnityEngine.UI.Button deleteButton;

        [HideInInspector]
        public SlotState state;

        [NonSerialized] public RectTransform rowRoot;
        [NonSerialized] public Vector2 initialAnchoredPosition;
        [NonSerialized] public int databaseSlotNumber;
        [NonSerialized] public int profileUserId;
    }

    [Header("New Game Dialog")]
    [SerializeField] private NewGameDialog newGameDialog;
    [Header("Profile Slots")]
    [SerializeField] private ProfileSlot[] slots = new ProfileSlot[3];

    [Header("Scene Navigation")]
    [SerializeField] private SceneFadeTransition sceneFadeTransition;
    [SerializeField] private ProfileCompletionResultsController profileCompletionResultsController;

    [Header("Delete Confirmation")]
    [SerializeField] private GameObject deleteConfirmationRoot;
    [SerializeField] private CanvasGroup deleteConfirmationCanvasGroup;
    [SerializeField] private RectTransform deleteConfirmationRectTransform;
    [SerializeField] private TMP_Text deleteConfirmationErrorLabel;
    [SerializeField] private float deleteConfirmationDuration = 0.2f;
    [SerializeField] private float deleteConfirmationStartScale = 0.9f;

    [Header("Animation")]
    [SerializeField] private float fadeDuration = 0.25f;
    [SerializeField] private float scaleDuration = 0.25f;
    [SerializeField] private float transitionDelay = 0.05f;
    [SerializeField, Min(0f)] private float slotReflowDuration = 0.32f;

    private int pendingDeleteSlotIndex = -1;
    private bool isConfirmingDelete;
    private Coroutine deleteConfirmationCoroutine;
    private Coroutine slotReflowCoroutine;

    private void Awake()
    {
        if (slots == null || slots.Length != 3)
        {
            Debug.LogError(
                "ProfileSelectManager requires exactly 3 profile slots.",
                this
            );

            enabled = false;
            return;
        }

        InitializeSlotRows();
        InitializeDeleteConfirmationClosed();
    }

    private void InitializeSlotRows()
    {
        for (int slotIndex = 0; slotIndex < slots.Length; slotIndex++)
        {
            ProfileSlot slot = slots[slotIndex];
            if (slot == null || slot.continueCard == null || slot.newGameCard == null)
            {
                Debug.LogError("Profile slot row " + (slotIndex + 1) + " is missing its existing cards.", this);
                continue;
            }

            Transform continueParent = slot.continueCard.transform.parent;
            Transform newGameParent = slot.newGameCard.transform.parent;
            if (continueParent == null || continueParent != newGameParent)
            {
                Debug.LogError("Profile slot row " + (slotIndex + 1) + " cards must share one row parent.", this);
                continue;
            }

            slot.rowRoot = continueParent.GetComponent<RectTransform>();
            if (slot.rowRoot == null)
            {
                Debug.LogError("Profile slot row " + (slotIndex + 1) + " parent has no RectTransform.", this);
                continue;
            }

            slot.initialAnchoredPosition = slot.rowRoot.anchoredPosition;
            slot.databaseSlotNumber = slotIndex + 1;
        }
    }

    private ProfileSlot[] GetRowsInTopDownOrder()
    {
        ProfileSlot[] orderedRows = new ProfileSlot[slots.Length];
        Array.Copy(slots, orderedRows, slots.Length);

        for (int firstIndex = 0; firstIndex < orderedRows.Length - 1; firstIndex++)
        {
            int highestPositionIndex = firstIndex;
            for (int candidateIndex = firstIndex + 1; candidateIndex < orderedRows.Length; candidateIndex++)
            {
                ProfileSlot candidate = orderedRows[candidateIndex];
                ProfileSlot current = orderedRows[highestPositionIndex];
                if (candidate != null && current != null &&
                    candidate.initialAnchoredPosition.y > current.initialAnchoredPosition.y)
                {
                    highestPositionIndex = candidateIndex;
                }
            }

            if (highestPositionIndex != firstIndex)
            {
                ProfileSlot temporarySlot = orderedRows[firstIndex];
                orderedRows[firstIndex] = orderedRows[highestPositionIndex];
                orderedRows[highestPositionIndex] = temporarySlot;
            }
        }

        return orderedRows;
    }
    private IEnumerator Start()
    {
        while (DatabaseManager.Instance == null)
        {
            yield return null;
        }

        if (!DatabaseManager.Instance.IsDatabaseReady)
        {
            Debug.LogError(
                "Profile slots cannot be loaded because the database is not ready.",
                this
            );

            yield break;
        }

        DatabaseManager.Instance.StopPlayTimeTracking();
        if (!DatabaseManager.Instance.CompactActiveProfileSlots())
        {
            Debug.LogWarning("Profile slots could not be compacted on entry; displaying the current saved slot assignments.", this);
        }

        SetupInitialStates();
        RefreshAllSlots(false);
    }

    // ---------------------------------------------------------
    // INITIAL STATE
    // ---------------------------------------------------------

    private void SetupInitialStates()
    {
        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady)
        {
            Debug.LogError("DatabaseManager is not ready to populate profile slots.", this);
            return;
        }

        List<DatabaseUser> users = databaseManager.GetAllUsers();
        ProfileSlot[] topDownRows = GetRowsInTopDownOrder();
        if (users == null)
        {
            Debug.LogError("Active profile rows could not be loaded.", this);
            return;
        }

        if (users.Count > topDownRows.Length)
        {
            Debug.LogError("The database contains more active profiles than the available UI slots.", this);
            return;
        }

        for (int orderIndex = 0; orderIndex < topDownRows.Length; orderIndex++)
        {
            ProfileSlot slot = topDownRows[orderIndex];
            if (slot == null || slot.rowRoot == null)
            {
                Debug.LogError("Profile row " + (orderIndex + 1) + " is missing its RectTransform.", this);
                continue;
            }

            int databaseSlotNumber = orderIndex + 1;
            DatabaseUser user = FindProfileInSlot(users, databaseSlotNumber);
            slot.databaseSlotNumber = databaseSlotNumber;
            slot.profileUserId = user == null ? 0 : user.user_id;
            slot.state = user == null ? SlotState.NewGame : SlotState.Continue;
            UpdateSlotNumberLabels(slot, databaseSlotNumber);
        }
    }

    private void UpdateSlotNumberLabels(ProfileSlot slot, int slotNumber)
    {
        if (slot == null)
        {
            return;
        }

        string slotLabel = "Slot " + slotNumber;
        if (slot.newGameCard != null)
        {
            SetCardText(slotNumber, slot.newGameCard.transform, "SlotCard/SlotText", slotLabel);
        }

        if (slot.continueCard != null)
        {
            SetCardText(slotNumber, slot.continueCard.transform, "SlotCard/SlotText", slotLabel);
        }
    }

    private static DatabaseUser FindProfileInSlot(List<DatabaseUser> users, int databaseSlotNumber)
    {
        if (users == null)
        {
            return null;
        }

        for (int userIndex = 0; userIndex < users.Count; userIndex++)
        {
            DatabaseUser user = users[userIndex];
            if (user != null && user.slot_no == databaseSlotNumber)
            {
                return user;
            }
        }

        return null;
    }

    // ---------------------------------------------------------
    // REFRESH
    // ---------------------------------------------------------

    private void RefreshAllSlots(bool animated)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            RefreshSlot(i, animated);
        }
    }

    private void RefreshSlot(int index, bool animated)
    {
        if (index < 0 || index >= slots.Length || slots[index] == null)
        {
            return;
        }

        ProfileSlot slot = slots[index];
        UpdateSlotNumberLabels(slot, slot.databaseSlotNumber);
        SetCompletionButtonState(slot, false);

        if (slot.state == SlotState.Continue && slot.continueCard != null)
        {
            RefreshContinueCardDisplay(slot.databaseSlotNumber, slot);
        }

        GameObject activeCard = GetCardForState(slot);

        if (slot.continueCard != null)
        {
            slot.continueCard.SetActive(false);
        }

        if (slot.newGameCard != null)
        {
            slot.newGameCard.SetActive(false);
        }

        CanvasGroup activeGroup = GetGroupForState(slot);
        if (activeCard == null || activeGroup == null)
        {
            Debug.LogError("The profile card or CanvasGroup for slot " + (index + 1) + " is not assigned.", this);
            return;
        }

        // Show the correct card.
        activeCard.SetActive(true);

        if (!animated)
        {
            activeGroup.alpha = 1f;
            activeCard.transform.localScale = Vector3.one;
            return;
        }

        activeGroup.alpha = 0f;
        activeCard.transform.localScale =
            new Vector3(0.97f, 0.97f, 1f);

        StartCoroutine(
            AnimateCardIn(
                activeCard,
                activeGroup
            )
        );
    }

    private void RefreshContinueCardDisplay(int databaseSlotNumber, ProfileSlot slot)
    {
        if (slot.continueButton != null)
        {
            slot.continueButton.gameObject.SetActive(true);
        }

        SetCompletionButtonState(slot, false);

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null)
        {
            return;
        }

        DatabaseProfileSummary summary =
            databaseManager.GetProfileSummaryBySlot(databaseSlotNumber);

        if (summary == null)
        {
            Debug.LogWarning("Could not load display data for profile slot " + databaseSlotNumber + ".", this);
            return;
        }

        Transform cardRoot = slot.continueCard.transform;
        float progressPercent = Mathf.Clamp((float)summary.progress_percent, 0f, 100f);
        bool profileIsComplete = summary.progress_percent >= 100d;
        if (slot.continueButton != null)
        {
            slot.continueButton.gameObject.SetActive(!profileIsComplete);
        }

        SetCompletionButtonState(slot, profileIsComplete);

        string checkpoint = string.IsNullOrWhiteSpace(summary.checkpoint)
            ? InitialProfileCheckpointId
            : summary.checkpoint;

        SetCardText(databaseSlotNumber, cardRoot, "Nickname", summary.nickname);
        SetCardText(
            databaseSlotNumber,
            cardRoot,
            "LastPlayed/Text",
            FormatLastPlayed(summary.last_played)
        );
        SetCardText(
            databaseSlotNumber,
            cardRoot,
            "Checkpoint/Text",
            FormatCheckpointLabel(checkpoint, databaseManager.HasCompletedIntroCutscene(summary.user_id))
        );
        SetCardText(
            databaseSlotNumber,
            cardRoot,
            "Progress/Progress/ProgressPercent",
            Mathf.RoundToInt(progressPercent) + "%"
        );
        SetCardText(
            databaseSlotNumber,
            cardRoot,
            "PlayTime/Text",
            FormatPlayTime(summary.play_time)
        );

        const string progressSliderPath = "Progress/Progress/ProgressBar";
        Transform progressBar = cardRoot.Find(progressSliderPath);
        Slider progressSlider = progressBar != null
            ? progressBar.GetComponent<Slider>()
            : null;

        if (progressSlider == null)
        {
            Debug.LogWarning(
                "Profile slot " + databaseSlotNumber + " is missing the required Slider at '" +
                progressSliderPath + "'.",
                slot.continueCard
            );
            return;
        }

        progressSlider.interactable = false;
        progressSlider.value = progressPercent / 100f;
    }

    private static void SetCompletionButtonState(ProfileSlot slot, bool isAvailable)
    {
        if (slot == null || slot.continueCard == null)
        {
            return;
        }

        Transform buttonTransform = slot.continueCard.transform.Find("ProgressButton");
        Button completionButton = buttonTransform != null
            ? buttonTransform.GetComponent<Button>()
            : null;
        if (completionButton == null)
        {
            return;
        }

        CanvasGroup completionButtonGroup = buttonTransform.GetComponent<CanvasGroup>();
        if (completionButtonGroup != null)
        {
            completionButtonGroup.alpha = isAvailable ? 1f : 0f;
            completionButtonGroup.interactable = isAvailable;
            completionButtonGroup.blocksRaycasts = isAvailable;
        }

        completionButton.interactable = isAvailable;
        completionButton.gameObject.SetActive(isAvailable);
    }

    private static void SetCardText(
        int slotNumber,
        Transform cardRoot,
        string relativePath,
        string value)
    {
        Transform textTransform = cardRoot.Find(relativePath);
        TMP_Text text = textTransform != null
            ? textTransform.GetComponent<TMP_Text>()
            : null;

        if (text == null)
        {
            Debug.LogWarning(
                "Profile slot " + slotNumber + " is missing the required TMP_Text at '" +
                relativePath + "'.",
                cardRoot
            );
            return;
        }

        text.text = value;
    }

    private static string FormatCheckpointLabel(string checkpointId, bool introCutsceneCompleted)
    {
        if (!introCutsceneCompleted)
        {
            return "Welcome Aboard";
        }

        switch (checkpointId)
        {
            case InitialProfileCheckpointId:
                return "Welcome Aboard";

            case "desktop-tutorial":
                return "Getting Familiar";

            case "quickcheck-pretest":
                return "Quick Check";

            case "quickcheck-posttest":
                return "Final Check";

            case "email-scenario":
                return "New Mail";

            case "message-scenario":
                return "New Chat";

            case "phone-scenario":
                return "Incoming Call";

            default:
                string readableCheckpoint = string.IsNullOrWhiteSpace(checkpointId)
                    ? "Unknown"
                    : checkpointId.Replace('-', ' ');

                return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(readableCheckpoint);
        }
    }

    private static string FormatLastPlayed(string timestamp)
    {
        if (string.IsNullOrWhiteSpace(timestamp))
        {
            return "Never";
        }

        DateTime lastPlayed;
        bool parsed = DateTime.TryParse(
            timestamp,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out lastPlayed
        );

        if (!parsed)
        {
            return "Unknown";
        }

        if (lastPlayed.Kind == DateTimeKind.Utc)
        {
            lastPlayed = lastPlayed.ToLocalTime();
        }

        return lastPlayed.ToString(
            "MMM d, yyyy h:mm tt",
            CultureInfo.CurrentCulture
        );
    }

    private static string FormatPlayTime(double totalSeconds)
    {
        TimeSpan playTime = TimeSpan.FromSeconds(Math.Max(0d, totalSeconds));
        long totalHours = (long)playTime.TotalHours;
        return totalHours.ToString("00", CultureInfo.InvariantCulture) +
               "h " + playTime.Minutes.ToString("00", CultureInfo.InvariantCulture) + "m";
    }

    // ---------------------------------------------------------
    // GET CARD
    // ---------------------------------------------------------

    private GameObject GetCardForState(ProfileSlot slot)
    {
        if (slot == null)
        {
            return null;
        }

        switch (slot.state)
        {
            case SlotState.Continue:
                return slot.continueCard;

            case SlotState.NewGame:
                return slot.newGameCard;

            default:
                return null;
        }
    }

    private CanvasGroup GetGroupForState(ProfileSlot slot)
    {
        if (slot == null)
        {
            return null;
        }

        switch (slot.state)
        {
            case SlotState.Continue:
                return slot.continueGroup;

            case SlotState.NewGame:
                return slot.newGameGroup;

            default:
                return null;
        }
    }

    // ---------------------------------------------------------
    // NEW GAME
    // ---------------------------------------------------------

    public void CreateNewGame(int slotIndex)
    {
        if (!IsValidSlot(slotIndex) || slots[slotIndex] == null)
        {
            return;
        }

        ProfileSlot slot = slots[slotIndex];

        if (slot.state != SlotState.NewGame)
        {
            return;
        }

        if (newGameDialog == null)
        {
            Debug.LogError(
                "NewGameDialog is not assigned.",
                this
            );

            return;
        }

        Debug.Log(
            $"Opening New Game dialog for Slot {slot.databaseSlotNumber}"
        );

        newGameDialog.OpenDialog(slot.databaseSlotNumber - 1);
    }

    /// <summary>Fades from profile selection back to the main menu.</summary>
    public void ReturnToMainMenu()
    {
        if (sceneFadeTransition == null)
        {
            Debug.LogError("Assign the Profile Select SceneFadeTransition component.", this);
            return;
        }

        sceneFadeTransition.BeginFadeToScene(MainMenuScenePath);
    }

    // ---------------------------------------------------------
    // CONTINUE
    // ---------------------------------------------------------

    /// <summary>Opens completion results for a completed profile without selecting it as the active session.</summary>
    /// <param name="slotIndex">The zero-based profile slot index.</param>
    public void OpenCompletionResults(int slotIndex)
    {
        if (!IsValidSlot(slotIndex) || slots[slotIndex] == null ||
            slots[slotIndex].state != SlotState.Continue)
        {
            return;
        }

        ProfileSlot slot = slots[slotIndex];
        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady)
        {
            Debug.LogWarning("Completion results cannot be opened because the database is unavailable.", this);
            return;
        }

        if (profileCompletionResultsController == null ||
            !profileCompletionResultsController.isActiveAndEnabled)
        {
            Debug.LogWarning("Completion results are unavailable because their controller is not active.", this);
            return;
        }

        DatabaseProfileSummary summary = databaseManager.GetProfileSummaryBySlot(slot.databaseSlotNumber);
        if (summary == null || summary.user_id <= 0 ||
            summary.user_id != slot.profileUserId || summary.progress_percent < 100d)
        {
            Debug.LogWarning(
                "Completion results were not opened because the selected slot is empty, changed, or incomplete.",
                this);
            return;
        }

        profileCompletionResultsController.ShowForProfile(summary.user_id);
    }

    public void ContinueGame(int slotIndex)
    {
        if (!IsValidSlot(slotIndex) || slots[slotIndex] == null)
        {
            return;
        }

        ProfileSlot slot = slots[slotIndex];

        if (slot.state != SlotState.Continue)
        {
            return;
        }

        Debug.Log(
            $"Continue Slot {slot.databaseSlotNumber}"
        );

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null ||
            !databaseManager.TrySelectProfileBySlot(slot.databaseSlotNumber))
        {
            Debug.LogError(
                "Could not load the selected player profile."
            );

            return;
        }

        string destinationScenePath = databaseManager.HasCompletedIntroCutscene(databaseManager.CurrentUserId)
            ? LoginScenePath
            : CutsceneScenePath;

        if (sceneFadeTransition != null && sceneFadeTransition.isActiveAndEnabled)
        {
            sceneFadeTransition.BeginFadeToScene(destinationScenePath);
            return;
        }

        Debug.LogWarning(
            "Profile selection has no active SceneFadeTransition; loading the selected destination directly: " +
            destinationScenePath,
            this);
        SceneManager.LoadScene(destinationScenePath);
    }

    // ---------------------------------------------------------
    // DELETE
    // ---------------------------------------------------------

    /// <summary>Opens the confirmation to hide an active profile while retaining its saved data.</summary>
    public void RequestDeleteProfile(int slotIndex)
    {
        if (!IsValidSlot(slotIndex) || slots[slotIndex] == null ||
            slots[slotIndex].state != SlotState.Continue ||
            pendingDeleteSlotIndex >= 0)
        {
            return;
        }

        if (deleteConfirmationRoot == null ||
            deleteConfirmationCanvasGroup == null ||
            deleteConfirmationRectTransform == null)
        {
            Debug.LogError("Delete confirmation UI is not fully assigned.", this);
            return;
        }

        pendingDeleteSlotIndex = slotIndex;
        isConfirmingDelete = false;
        if (deleteConfirmationErrorLabel != null)
        {
            deleteConfirmationErrorLabel.text = string.Empty;
        }

        AnimateDeleteConfirmation(true);
    }

    /// <summary>Deactivates the profile selected in the confirmation popup while retaining its database records.</summary>
    public void ConfirmDeleteProfile()
    {
        if (isConfirmingDelete || !IsValidSlot(pendingDeleteSlotIndex) ||
            slots[pendingDeleteSlotIndex] == null ||
            slots[pendingDeleteSlotIndex].state != SlotState.Continue)
        {
            return;
        }

        isConfirmingDelete = true;
        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null ||
            !databaseManager.DeleteProfileBySlot(slots[pendingDeleteSlotIndex].databaseSlotNumber))
        {
            isConfirmingDelete = false;
            if (deleteConfirmationErrorLabel != null)
            {
                deleteConfirmationErrorLabel.text = "Could not hide profile. Try again.";
            }

            return;
        }

        int deletedProfileUserId = slots[pendingDeleteSlotIndex].profileUserId;
        pendingDeleteSlotIndex = -1;
        isConfirmingDelete = false;
        AnimateDeleteConfirmation(false);
        if (!RefreshSlotsAfterProfileDeletion(deletedProfileUserId))
        {
            Debug.LogError("The active profile list changed, but its UI rows could not be refreshed.", this);
        }
    }

    /// <summary>Closes the delete confirmation without changing the database.</summary>
    public void CancelDeleteConfirmation()
    {
        if (isConfirmingDelete)
        {
            return;
        }

        pendingDeleteSlotIndex = -1;
        if (deleteConfirmationErrorLabel != null)
        {
            deleteConfirmationErrorLabel.text = string.Empty;
        }

        AnimateDeleteConfirmation(false);
    }

    private void InitializeDeleteConfirmationClosed()
    {
        if (deleteConfirmationCanvasGroup != null)
        {
            deleteConfirmationCanvasGroup.alpha = 0f;
            deleteConfirmationCanvasGroup.interactable = false;
            deleteConfirmationCanvasGroup.blocksRaycasts = false;
        }

        if (deleteConfirmationRectTransform != null)
        {
            deleteConfirmationRectTransform.localScale =
                Vector3.one * Mathf.Max(0f, deleteConfirmationStartScale);
        }

        if (deleteConfirmationRoot != null)
        {
            deleteConfirmationRoot.SetActive(false);
        }
    }

    private void AnimateDeleteConfirmation(bool opening)
    {
        if (deleteConfirmationRoot == null ||
            deleteConfirmationCanvasGroup == null ||
            deleteConfirmationRectTransform == null)
        {
            return;
        }

        if (deleteConfirmationCoroutine != null)
        {
            StopCoroutine(deleteConfirmationCoroutine);
        }

        if (opening)
        {
            deleteConfirmationRoot.SetActive(true);
            deleteConfirmationCanvasGroup.interactable = true;
            deleteConfirmationCanvasGroup.blocksRaycasts = true;
        }
        else
        {
            deleteConfirmationCanvasGroup.interactable = false;
            deleteConfirmationCanvasGroup.blocksRaycasts = false;
        }

        if (deleteConfirmationDuration <= 0f)
        {
            deleteConfirmationCanvasGroup.alpha = opening ? 1f : 0f;
            deleteConfirmationRectTransform.localScale = opening
                ? Vector3.one
                : Vector3.one * Mathf.Max(0f, deleteConfirmationStartScale);
            if (!opening)
            {
                deleteConfirmationRoot.SetActive(false);
            }

            deleteConfirmationCoroutine = null;
            return;
        }

        deleteConfirmationCoroutine = StartCoroutine(
            AnimateDeleteConfirmationRoutine(opening)
        );
    }

    private IEnumerator AnimateDeleteConfirmationRoutine(bool opening)
    {
        float duration = Mathf.Max(0f, deleteConfirmationDuration);
        float startAlpha = deleteConfirmationCanvasGroup.alpha;
        float targetAlpha = opening ? 1f : 0f;
        Vector3 startScale = deleteConfirmationRectTransform.localScale;
        Vector3 targetScale = opening
            ? Vector3.one
            : Vector3.one * Mathf.Max(0f, deleteConfirmationStartScale);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
            float smoothProgress = progress * progress * (3f - 2f * progress);
            deleteConfirmationCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, smoothProgress);
            deleteConfirmationRectTransform.localScale = Vector3.Lerp(startScale, targetScale, smoothProgress);
            yield return null;
        }

        deleteConfirmationCanvasGroup.alpha = targetAlpha;
        deleteConfirmationRectTransform.localScale = targetScale;
        if (!opening)
        {
            deleteConfirmationRoot.SetActive(false);
        }

        deleteConfirmationCoroutine = null;
    }

    public void DeleteProfile(int slotIndex)
    {
        RequestDeleteProfile(slotIndex);
    }

    private bool RefreshSlotsAfterProfileDeletion(int deletedProfileUserId)
    {
        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || !databaseManager.IsDatabaseReady)
        {
            Debug.LogError("DatabaseManager is unavailable after profile deletion.", this);
            return false;
        }

        List<DatabaseUser> activeUsers = databaseManager.GetAllUsers();
        if (activeUsers == null || activeUsers.Count > slots.Length)
        {
            Debug.LogError("The compacted active profile list could not be read.", this);
            return false;
        }

        ProfileSlot[] fallbackRows = GetRowsInTopDownOrder();
        ProfileSlot[] targetRows = new ProfileSlot[slots.Length];
        int assignedRowCount = 0;
        for (int profileIndex = 0; profileIndex < activeUsers.Count; profileIndex++)
        {
            DatabaseUser user = activeUsers[profileIndex];
            if (user == null || user.user_id == deletedProfileUserId)
            {
                Debug.LogError("The compacted profile list contains an invalid or deleted user record.", this);
                return false;
            }

            ProfileSlot row = FindUnassignedRowForProfile(user.user_id, targetRows, assignedRowCount);
            if (row == null)
            {
                row = FindFirstUnassignedRow(fallbackRows, targetRows, assignedRowCount);
                if (row == null)
                {
                    Debug.LogError("No unique UI row could be assigned to profile " + user.user_id + ".", this);
                    return false;
                }

                Debug.LogWarning(
                    "Profile " + user.user_id + " had no matching row identity; assigning the next available row.",
                    this);
            }

            targetRows[profileIndex] = row;
            assignedRowCount++;
        }

        int nextEmptyRowIndex = activeUsers.Count;
        for (int rowIndex = 0; rowIndex < fallbackRows.Length; rowIndex++)
        {
            ProfileSlot row = fallbackRows[rowIndex];
            if (row == null || ContainsRow(targetRows, assignedRowCount, row))
            {
                continue;
            }

            targetRows[nextEmptyRowIndex++] = row;
            assignedRowCount++;
        }

        for (int targetIndex = 0; targetIndex < targetRows.Length; targetIndex++)
        {
            ProfileSlot row = targetRows[targetIndex];
            int serializedRowIndex = FindSerializedRowIndex(row);
            if (row == null || row.rowRoot == null || serializedRowIndex < 0)
            {
                Debug.LogError("A compacted profile row is missing its root or serialized slot reference.", this);
                return false;
            }

            DatabaseUser user = targetIndex < activeUsers.Count ? activeUsers[targetIndex] : null;
            row.databaseSlotNumber = targetIndex + 1;
            row.profileUserId = user == null ? 0 : user.user_id;
            row.state = user == null ? SlotState.NewGame : SlotState.Continue;
            UpdateSlotNumberLabels(row, targetIndex + 1);
            RefreshSlot(serializedRowIndex, false);
        }

        if (slotReflowCoroutine != null)
        {
            StopCoroutine(slotReflowCoroutine);
        }

        slotReflowCoroutine = StartCoroutine(AnimateSlotReflow(targetRows));
        return true;
    }

    private ProfileSlot FindUnassignedRowForProfile(
        int profileUserId,
        ProfileSlot[] assignedRows,
        int assignedRowCount)
    {
        for (int rowIndex = 0; rowIndex < slots.Length; rowIndex++)
        {
            ProfileSlot row = slots[rowIndex];
            if (row != null && row.profileUserId == profileUserId &&
                !ContainsRow(assignedRows, assignedRowCount, row))
            {
                return row;
            }
        }

        return null;
    }

    private static ProfileSlot FindFirstUnassignedRow(
        ProfileSlot[] candidateRows,
        ProfileSlot[] assignedRows,
        int assignedRowCount)
    {
        for (int rowIndex = 0; rowIndex < candidateRows.Length; rowIndex++)
        {
            ProfileSlot row = candidateRows[rowIndex];
            if (row != null && !ContainsRow(assignedRows, assignedRowCount, row))
            {
                return row;
            }
        }

        return null;
    }

    private static bool ContainsRow(ProfileSlot[] rows, int rowCount, ProfileSlot candidate)
    {
        for (int rowIndex = 0; rowIndex < rowCount; rowIndex++)
        {
            if (rows[rowIndex] == candidate)
            {
                return true;
            }
        }

        return false;
    }

    private int FindSerializedRowIndex(ProfileSlot targetRow)
    {
        for (int rowIndex = 0; rowIndex < slots.Length; rowIndex++)
        {
            if (slots[rowIndex] == targetRow)
            {
                return rowIndex;
            }
        }

        return -1;
    }

    private IEnumerator AnimateSlotReflow(ProfileSlot[] targetRows)
    {
        ProfileSlot[] positionRows = GetRowsInTopDownOrder();
        Vector2[] startPositions = new Vector2[targetRows.Length];
        Vector2[] targetPositions = new Vector2[targetRows.Length];
        CanvasGroup[] activeGroups = new CanvasGroup[targetRows.Length];
        GameObject[] activeCards = new GameObject[targetRows.Length];

        for (int orderIndex = 0; orderIndex < targetRows.Length; orderIndex++)
        {
            ProfileSlot row = targetRows[orderIndex];
            if (row == null || row.rowRoot == null || positionRows[orderIndex] == null)
            {
                Debug.LogError("A profile row cannot be animated because its RectTransform is missing.", this);
                yield break;
            }

            startPositions[orderIndex] = row.rowRoot.anchoredPosition;
            targetPositions[orderIndex] = positionRows[orderIndex].initialAnchoredPosition;
            activeGroups[orderIndex] = GetCurrentActiveGroup(row);
            activeCards[orderIndex] = GetCurrentActiveCard(row);
            if (activeGroups[orderIndex] != null)
            {
                activeGroups[orderIndex].interactable = false;
                activeGroups[orderIndex].blocksRaycasts = false;
                activeGroups[orderIndex].alpha = 0.72f;
            }

            if (activeCards[orderIndex] != null)
            {
                activeCards[orderIndex].transform.localScale = new Vector3(0.97f, 0.97f, 1f);
            }
        }

        float duration = Mathf.Max(0f, slotReflowDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
            float easedProgress = progress * progress * (3f - 2f * progress);

            for (int orderIndex = 0; orderIndex < targetRows.Length; orderIndex++)
            {
                ProfileSlot row = targetRows[orderIndex];
                row.rowRoot.anchoredPosition = Vector2.LerpUnclamped(
                    startPositions[orderIndex], targetPositions[orderIndex], easedProgress);
                if (activeGroups[orderIndex] != null)
                {
                    activeGroups[orderIndex].alpha = Mathf.Lerp(0.72f, 1f, easedProgress);
                }

                if (activeCards[orderIndex] != null)
                {
                    activeCards[orderIndex].transform.localScale = Vector3.Lerp(
                        new Vector3(0.97f, 0.97f, 1f), Vector3.one, easedProgress);
                }
            }

            yield return null;
        }

        for (int orderIndex = 0; orderIndex < targetRows.Length; orderIndex++)
        {
            ProfileSlot row = targetRows[orderIndex];
            row.rowRoot.anchoredPosition = targetPositions[orderIndex];
            if (activeGroups[orderIndex] != null)
            {
                activeGroups[orderIndex].alpha = 1f;
                activeGroups[orderIndex].interactable = true;
                activeGroups[orderIndex].blocksRaycasts = true;
            }

            if (activeCards[orderIndex] != null)
            {
                activeCards[orderIndex].transform.localScale = Vector3.one;
            }
        }

        slotReflowCoroutine = null;
    }

    private void RefreshSlotAnimated(int slotIndex)
    {
        StartCoroutine(
            TransitionSlot(slotIndex)
        );
    }

    private IEnumerator TransitionSlot(int slotIndex)
    {
        if (!IsValidSlot(slotIndex) || slots[slotIndex] == null)
        {
            yield break;
        }

        ProfileSlot slot = slots[slotIndex];
        GameObject oldCard = GetCurrentActiveCard(slot);
        CanvasGroup oldGroup = GetCurrentActiveGroup(slot);

        if (oldCard != null && oldGroup != null)
        {
            yield return FadeCanvasGroup(
                oldGroup,
                oldGroup.alpha,
                0f,
                fadeDuration
            );

            oldCard.SetActive(false);
        }

        if (transitionDelay > 0f)
        {
            yield return new WaitForSeconds(transitionDelay);
        }

        GameObject newCard = GetCardForState(slot);
        CanvasGroup newGroup = GetGroupForState(slot);
        if (newCard == null || newGroup == null)
        {
            Debug.LogError("The profile card or CanvasGroup for slot " + (slotIndex + 1) + " is not assigned.", this);
            yield break;
        }

        newCard.SetActive(true);
        newGroup.alpha = 0f;
        newCard.transform.localScale = new Vector3(0.97f, 0.97f, 1f);

        yield return AnimateCardIn(newCard, newGroup);
    }

    // ---------------------------------------------------------
    // FIND ACTIVE CARD
    // ---------------------------------------------------------

    private GameObject GetCurrentActiveCard(ProfileSlot slot)
    {
        if (slot == null)
        {
            return null;
        }

        if (slot.continueCard != null && slot.continueCard.activeSelf)
        {
            return slot.continueCard;
        }

        if (slot.newGameCard != null && slot.newGameCard.activeSelf)
        {
            return slot.newGameCard;
        }

        return null;
    }

    private CanvasGroup GetCurrentActiveGroup(ProfileSlot slot)
    {
        if (slot == null)
        {
            return null;
        }

        if (slot.continueCard != null && slot.continueCard.activeSelf)
        {
            return slot.continueGroup;
        }

        if (slot.newGameCard != null && slot.newGameCard.activeSelf)
        {
            return slot.newGameGroup;
        }

        return null;
    }

    // ---------------------------------------------------------
    // ANIMATION
    // ---------------------------------------------------------

    private IEnumerator AnimateCardIn(
        GameObject card,
        CanvasGroup group)
    {
        float elapsed = 0f;

        Vector3 startScale =
            new Vector3(0.97f, 0.97f, 1f);

        Vector3 endScale =
            Vector3.one;

        while (elapsed < scaleDuration)
        {
            elapsed += Time.deltaTime;

            float progress =
                Mathf.Clamp01(
                    elapsed / scaleDuration
                );

            // Smooth easing.
            float smoothProgress =
                progress * progress *
                (3f - 2f * progress);

            group.alpha =
                Mathf.Lerp(
                    0f,
                    1f,
                    smoothProgress
                );

            card.transform.localScale =
                Vector3.Lerp(
                    startScale,
                    endScale,
                    smoothProgress
                );

            yield return null;
        }

        group.alpha = 1f;
        card.transform.localScale = Vector3.one;
    }

    private IEnumerator FadeCanvasGroup(
        CanvasGroup group,
        float startAlpha,
        float targetAlpha,
        float duration)
    {
        if (duration <= 0f)
        {
            group.alpha = targetAlpha;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress =
                Mathf.Clamp01(
                    elapsed / duration
                );

            group.alpha =
                Mathf.Lerp(
                    startAlpha,
                    targetAlpha,
                    progress
                );

            yield return null;
        }

        group.alpha = targetAlpha;
    }

    // ---------------------------------------------------------
    // VALIDATION
    // ---------------------------------------------------------

    private bool IsValidSlot(int slotIndex)
    {
        return slots != null &&
               slotIndex >= 0 &&
               slotIndex < slots.Length;
    }
}
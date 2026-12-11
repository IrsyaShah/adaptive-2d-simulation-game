using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class NewGameDialog : MonoBehaviour
{
    [Header("Dialog")]
    [SerializeField] private GameObject dialogObject;
    [SerializeField] private CanvasGroup dialogCanvasGroup;
    [SerializeField] private RectTransform dialogTransform;

    [Header("Shadow")]
    [SerializeField] private CanvasGroup shadowCanvasGroup;

    [Header("Nickname")]
    [SerializeField] private TMP_InputField nicknameInput;
    [SerializeField] private TMP_Text errorMessage;

    private static readonly string MaximumNicknameLengthMessage = "Maximum " + DatabaseManager.MaximumNicknameLength + " characters allowed.";
    private const string NicknameAlreadyInUseMessage = "This nickname is already in use";

    [Header("Buttons")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button cancelButton;

    [Header("Animation")]
    [SerializeField] private float animationDuration = 0.22f;
    [SerializeField] private float startScale = 0.92f;

    [Header("Scene")]
    [Tooltip("Fade transition used when loading the next scene.")]
    [SerializeField] private SceneFadeTransition sceneFadeTransition;
    [Tooltip("Full scene asset path loaded after the new profile is created.")]
    [SerializeField] private string nextSceneName = "Assets/Scenes/Cutscene.unity";
    private int selectedSlotIndex = -1;

    private Vector3 normalScale;
    private Color normalTextColor;

    private Coroutine animationCoroutine;
    private bool isAnimating;
    private bool isDialogOpen;
    private bool hasStartedGame;

    private void Awake()
    {
        normalScale = dialogTransform.localScale;
        ClearNicknameError();

        if (nicknameInput != null)
        {
            nicknameInput.characterLimit = DatabaseManager.MaximumNicknameLength;
        }

        // Store normal nickname text color
        if (nicknameInput != null &&
            nicknameInput.textComponent != null)
        {
            normalTextColor =
                nicknameInput.textComponent.color;
        }

        // -----------------------------------------
        // INITIAL STATE
        // -----------------------------------------

        // IMPORTANT:
        // Do NOT disable dialogObject because this
        // script is attached to the dialog itself.
        dialogObject.SetActive(true);

        dialogCanvasGroup.alpha = 0f;
        dialogCanvasGroup.interactable = false;
        dialogCanvasGroup.blocksRaycasts = false;

        if (shadowCanvasGroup != null)
        {
            shadowCanvasGroup.alpha = 0f;
            shadowCanvasGroup.interactable = false;
            shadowCanvasGroup.blocksRaycasts = false;
        }

        // Start disabled because nickname is empty
        UpdateStartButton();

        // Listen for typing
        if (nicknameInput != null)
        {
            nicknameInput.onValueChanged.AddListener(
                OnNicknameChanged
            );
        }
    }

    private void Update()
    {
        if (!isDialogOpen)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            CloseDialog();
        }
    }

    // =========================================================
    // OPEN DIALOG
    // =========================================================

    public void OpenDialog(int slotIndex)
    {
        selectedSlotIndex = slotIndex;

        OpenDialog();
    }

    public void OpenDialog()
    {
        if (isAnimating)
            return;

        ResetDialog();
        isDialogOpen = true;

        dialogObject.SetActive(true);

        dialogTransform.localScale =
            normalScale * startScale;

        dialogCanvasGroup.alpha = 0f;
        dialogCanvasGroup.interactable = false;
        dialogCanvasGroup.blocksRaycasts = false;

        if (shadowCanvasGroup != null)
        {
            shadowCanvasGroup.alpha = 0f;
            shadowCanvasGroup.interactable = true;
            shadowCanvasGroup.blocksRaycasts = true;
        }

        if (animationCoroutine != null)
        {
            StopCoroutine(animationCoroutine);
        }

        animationCoroutine =
            StartCoroutine(OpenAnimation());
    }

    private IEnumerator OpenAnimation()
    {
        isAnimating = true;

        float elapsed = 0f;

        while (elapsed < animationDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / animationDuration
            );

            float smoothT =
                Mathf.SmoothStep(0f, 1f, t);

            // Fade in
            dialogCanvasGroup.alpha =
                Mathf.Lerp(0f, 1f, smoothT);

            // Pop-in scale
            dialogTransform.localScale =
                Vector3.Lerp(
                    normalScale * startScale,
                    normalScale,
                    smoothT
                );

            // Shadow fade
            if (shadowCanvasGroup != null)
            {
                shadowCanvasGroup.alpha =
                    Mathf.Lerp(0f, 0.65f, smoothT);
            }

            yield return null;
        }

        dialogCanvasGroup.alpha = 1f;
        dialogTransform.localScale = normalScale;

        if (shadowCanvasGroup != null)
        {
            shadowCanvasGroup.alpha = 0.65f;
        }

        // Now allow interaction
        dialogCanvasGroup.interactable = true;
        dialogCanvasGroup.blocksRaycasts = true;

        isAnimating = false;
        animationCoroutine = null;

        // Focus nickname
        if (nicknameInput != null)
        {
            nicknameInput.Select();
            nicknameInput.ActivateInputField();
        }
    }

    // =========================================================
    // CLOSE DIALOG
    // =========================================================

    public void CloseDialog()
    {
        if (!isDialogOpen)
        {
            return;
        }

        isDialogOpen = false;

        if (animationCoroutine != null)
        {
            StopCoroutine(animationCoroutine);
            animationCoroutine = null;
        }

        if (nicknameInput != null)
        {
            nicknameInput.DeactivateInputField();
        }

        animationCoroutine = StartCoroutine(CloseAnimation());
    }

    private IEnumerator CloseAnimation()
    {
        isAnimating = true;

        dialogCanvasGroup.interactable = false;
        dialogCanvasGroup.blocksRaycasts = false;

        float initialAlpha = dialogCanvasGroup.alpha;
        float initialShadowAlpha = shadowCanvasGroup != null ? shadowCanvasGroup.alpha : 0f;
        Vector3 initialScale = dialogTransform.localScale;
        Vector3 closeScale = normalScale * startScale;
        float duration = Mathf.Max(0.01f, animationDuration);

        if (shadowCanvasGroup != null)
        {
            shadowCanvasGroup.interactable = false;
            shadowCanvasGroup.blocksRaycasts = false;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            dialogCanvasGroup.alpha = Mathf.Lerp(initialAlpha, 0f, smoothT);
            dialogTransform.localScale = Vector3.Lerp(initialScale, closeScale, smoothT);

            if (shadowCanvasGroup != null)
            {
                shadowCanvasGroup.alpha = Mathf.Lerp(initialShadowAlpha, 0f, smoothT);
            }

            yield return null;
        }

        ResetDialog();
        selectedSlotIndex = -1;
        isAnimating = false;
        animationCoroutine = null;
    }

    // =========================================================
    // START GAME
    // =========================================================

    public void StartGame()
    {
        if (isAnimating || hasStartedGame)
            return;

        if (sceneFadeTransition == null || !sceneFadeTransition.isActiveAndEnabled)
        {
            Debug.LogError("NewGameDialog requires an active SceneFadeTransition before creating a profile.", this);
            return;
        }

        if (string.IsNullOrWhiteSpace(nextSceneName))
        {
            Debug.LogError("NewGameDialog requires a valid destination scene path.", this);
            return;
        }

        if (nicknameInput == null)
            return;

        string nickname = nicknameInput.text.Trim();

        if (string.IsNullOrWhiteSpace(nickname))
            return;

        if (nickname.Length > DatabaseManager.MaximumNicknameLength)
        {
            ShowNicknameError(MaximumNicknameLengthMessage);
            return;
        }

        if (selectedSlotIndex < 0 ||
            selectedSlotIndex > 2)
        {
            Debug.LogError(
                "No valid profile slot was selected."
            );

            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null)
        {
            Debug.LogError(
                "DatabaseManager was not found."
            );

            return;
        }

        if (databaseManager.DoesNicknameExist(nickname))
        {
            ShowNicknameError(NicknameAlreadyInUseMessage);
            return;
        }

        // Convert ProfileSelectManager's
        // 0-based index to database's 1-based slot.
        int databaseSlotIndex =
            selectedSlotIndex + 1;

        bool success =
            databaseManager.CreateNewGame(
                nickname,
                databaseSlotIndex
            );

        if (!success)
        {
            if (databaseManager.DoesNicknameExist(nickname))
            {
                ShowNicknameError(NicknameAlreadyInUseMessage);
            }

            Debug.LogError(
                "Failed to create new game."
            );

            return;
        }

        Debug.Log(
            "Starting game for player: " +
            nickname +
            " in Slot " +
            databaseSlotIndex
        );

        hasStartedGame = true;
        startButton.interactable = false;
        dialogCanvasGroup.interactable = false;
        dialogCanvasGroup.blocksRaycasts = false;
        sceneFadeTransition.BeginFadeToScene(nextSceneName);
    }

    private void ShowNicknameError(string message)
    {
        if (errorMessage != null)
        {
            errorMessage.text = message;
        }
        else
        {
            Debug.LogWarning("NewGameDialog could not find the ErrorMessage text.", this);
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.ErrorLoginPop();
        }
    }

    private void ClearNicknameError()
    {
        if (errorMessage != null)
        {
            errorMessage.text = string.Empty;
        }
    }

    // =========================================================
    // NICKNAME CHANGED
    // =========================================================

    private void OnNicknameChanged(string value)
    {
        UpdateStartButton();
    }

    // =========================================================
    // ENABLE / DISABLE START BUTTON
    // =========================================================

    private void UpdateStartButton()
    {
        if (startButton == null || nicknameInput == null)
            return;

        string nickname = nicknameInput.text.Trim();
        bool hasValidNickname =
            !string.IsNullOrWhiteSpace(nickname) &&
            nickname.Length <= DatabaseManager.MaximumNicknameLength;

        startButton.interactable = hasValidNickname;
    }

    // =========================================================
    // RESET
    // =========================================================

    private void ResetDialog()
    {
        ClearNicknameError();

        if (nicknameInput != null)
        {
            nicknameInput.text = "";
        }

        UpdateStartButton();

        dialogTransform.localScale =
            normalScale;

        dialogCanvasGroup.alpha = 0f;
        dialogCanvasGroup.interactable = false;
        dialogCanvasGroup.blocksRaycasts = false;

        if (shadowCanvasGroup != null)
        {
            shadowCanvasGroup.alpha = 0f;
            shadowCanvasGroup.interactable = false;
            shadowCanvasGroup.blocksRaycasts = false;
        }
    }
}
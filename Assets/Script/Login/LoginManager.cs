using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class LoginManager : MonoBehaviour
{
    private const string DesktopScenePath = "Assets/Scenes/DesktopScene.unity";
    private const string HintAcknowledgementKeyPrefix = "HintAcknowledged_Profile_";

    [Header("Login Fields")]
    [SerializeField] private TMP_InputField usernameInput;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private Button loginButton;
    [SerializeField] private TMP_Text nicknameDisplay;

    [Header("Login Messages")]
    [SerializeField] private CanvasGroup loginMessageGroup;
    [SerializeField] private GameObject emptyMessageImage;
    [SerializeField] private GameObject incorrectMessageImage;

    [Header("Scene Transition")]
    [SerializeField] private SceneFadeTransition sceneTransition;

    [Header("Credentials")]
    [SerializeField] private string correctUsername = "student01";
    [SerializeField] private string correctPassword = "Campus123";

    [Header("Message Settings")]
    [SerializeField] private float fadeInDuration = 0.25f;
    [SerializeField] private float messageDisplayDuration = 2f;
    [SerializeField] private float fadeOutDuration = 1f;

    /// <summary>
    /// Gets whether the selected positive database profile has acknowledged its hint.
    /// Returns false when no valid profile is currently selected.
    /// </summary>
    public bool IsHintAcknowledgedForCurrentProfile
    {
        get
        {
            DatabaseManager databaseManager = DatabaseManager.Instance;
            if (databaseManager == null || databaseManager.CurrentUserId <= 0)
            {
                return false;
            }

            return PlayerPrefs.GetInt(
                GetHintAcknowledgementKey(databaseManager.CurrentUserId),
                0
            ) == 1;
        }
    }

    private bool hasLoggedIn;
    private Coroutine messageCoroutine;

    private void Awake()
    {
        if (nicknameDisplay == null)
        {
            Transform nicknameTransform = transform.Find("LoginPanel/LoginCard/Nickname");
            if (nicknameTransform != null)
            {
                nicknameDisplay = nicknameTransform.GetComponent<TMP_Text>();
            }
        }

        if (sceneTransition == null)
        {
            sceneTransition = GetComponent<SceneFadeTransition>();
        }

        if (usernameInput == null ||
            passwordInput == null ||
            loginButton == null ||
            loginMessageGroup == null ||
            emptyMessageImage == null ||
            incorrectMessageImage == null ||
            sceneTransition == null)
        {
            Debug.LogError(
                "Assign all LoginManager references, including its Login Button and SceneFadeTransition, in the Inspector.",
                this
            );

            enabled = false;
            return;
        }

        SetLoginControlsInteractable(IsHintAcknowledgedForCurrentProfile);

        // Hide both login messages at startup.
        emptyMessageImage.SetActive(false);
        incorrectMessageImage.SetActive(false);

        RefreshNicknameDisplay();

        // Hide the entire message container.
        loginMessageGroup.alpha = 0f;
        loginMessageGroup.interactable = false;
        loginMessageGroup.blocksRaycasts = false;

        // Make password field behave as a password field.
        passwordInput.contentType =
            TMP_InputField.ContentType.Password;

        passwordInput.ForceLabelUpdate();
    }

    private void Update()
    {
        SetLoginControlsInteractable(
            IsHintAcknowledgedForCurrentProfile && !hasLoggedIn
        );
    }

    /// <summary>
    /// Records hint acknowledgement for the currently selected positive profile and unlocks login controls.
    /// Does nothing when no valid database profile is selected or login has already succeeded.
    /// </summary>
    public void AcknowledgeHintAndUnlockLogin()
    {
        if (hasLoggedIn)
        {
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || databaseManager.CurrentUserId <= 0)
        {
            SetLoginControlsInteractable(false);
            return;
        }

        PlayerPrefs.SetInt(
            GetHintAcknowledgementKey(databaseManager.CurrentUserId),
            1
        );
        PlayerPrefs.Save();

        SetLoginControlsInteractable(IsHintAcknowledgedForCurrentProfile);
    }

    private static string GetHintAcknowledgementKey(int userId)
    {
        return HintAcknowledgementKeyPrefix + userId;
    }

    private void SetLoginControlsInteractable(bool interactable)
    {
        usernameInput.interactable = interactable;
        passwordInput.interactable = interactable;
        loginButton.interactable = interactable;
    }

    private void RefreshNicknameDisplay()
    {
        if (nicknameDisplay == null)
        {
            Debug.LogWarning("LoginManager could not find the Nickname text label.", this);
            return;
        }

        DatabaseManager databaseManager = DatabaseManager.Instance;
        if (databaseManager == null || databaseManager.CurrentUserId <= 0 ||
            string.IsNullOrWhiteSpace(databaseManager.CurrentNickname))
        {
            nicknameDisplay.text = "Hello, Player!";
            return;
        }

        nicknameDisplay.text = $"Hello, {databaseManager.CurrentNickname}!";
    }

    /// <summary>
    /// Checks the entered username and password.
    /// </summary>
    public void TryLogin()
    {
        // Do nothing if the player has already logged in.
        if (hasLoggedIn)
        {
            return;
        }

        if (!IsHintAcknowledgedForCurrentProfile)
        {
            SetLoginControlsInteractable(false);
            return;
        }

        string enteredUsername = usernameInput.text.Trim();
        string enteredPassword = passwordInput.text;

        // -------------------------------------------------
        // EMPTY FIELD CHECK
        // -------------------------------------------------

        if (string.IsNullOrWhiteSpace(enteredUsername) ||
            string.IsNullOrWhiteSpace(enteredPassword))
        {
            ShowLoginMessage(emptyMessageImage);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.ErrorLoginPop();
            }

            return;
        }

        // -------------------------------------------------
        // CREDENTIAL CHECK
        // -------------------------------------------------

        bool credentialsAreCorrect =
            string.Equals(
                enteredUsername,
                correctUsername,
                StringComparison.Ordinal
            ) &&
            string.Equals(
                enteredPassword,
                correctPassword,
                StringComparison.Ordinal
            );

        // -------------------------------------------------
        // INCORRECT LOGIN
        // -------------------------------------------------

        if (!credentialsAreCorrect)
        {
            ShowLoginMessage(incorrectMessageImage);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.ErrorLoginPop();
            }

            // Clear password after incorrect login.
            usernameInput.text = string.Empty;
            passwordInput.text = string.Empty;

            // Put the cursor back into the password field.
            passwordInput.ActivateInputField();

            return;
        }

        // -------------------------------------------------
        // SUCCESSFUL LOGIN
        // -------------------------------------------------

        if (DatabaseManager.Instance == null ||
            DatabaseManager.Instance.CurrentUserId <= 0)
        {
            Debug.LogError(
                "Login cannot continue because no database profile is selected."
            );

            return;
        }

        if (!DatabaseManager.Instance.PrepareCurrentProfileForFreshChecklistSession())
        {
            Debug.LogError(
                "Login cannot continue because the selected profile could not be prepared for its fresh Checklist session."
            );

            return;
        }

        hasLoggedIn = true;

        // Stop any currently visible error message.
        StopLoginMessage();

        // Disable login fields and button after successful login.
        SetLoginControlsInteractable(false);

        Debug.Log("Login successful.");

        StartCoroutine(
            sceneTransition.FadeToScene(DesktopScenePath)
        );
    }

    /// <summary>
    /// Displays one login message and cancels any previous message.
    /// </summary>
    private void ShowLoginMessage(GameObject messageToShow)
    {
        // Cancel the previous message coroutine.
        if (messageCoroutine != null)
        {
            StopCoroutine(messageCoroutine);
            messageCoroutine = null;
        }

        // Immediately hide both messages.
        emptyMessageImage.SetActive(false);
        incorrectMessageImage.SetActive(false);

        // Reset the container.
        loginMessageGroup.alpha = 0f;

        // Start the new message.
        messageCoroutine = StartCoroutine(
            DisplayLoginMessage(messageToShow)
        );
    }

    /// <summary>
    /// Handles the message fade-in, display time and fade-out.
    /// </summary>
    private IEnumerator DisplayLoginMessage(
        GameObject messageToShow)
    {
        // Make absolutely sure only one message is active.
        emptyMessageImage.SetActive(false);
        incorrectMessageImage.SetActive(false);

        // Show the requested message.
        messageToShow.SetActive(true);

        // Fade in.
        yield return FadeCanvasGroup(
            loginMessageGroup,
            0f,
            1f,
            fadeInDuration
        );

        // Keep message visible.
        yield return new WaitForSeconds(
            messageDisplayDuration
        );

        // Fade out.
        yield return FadeCanvasGroup(
            loginMessageGroup,
            1f,
            0f,
            fadeOutDuration
        );

        // Hide message after fade.
        messageToShow.SetActive(false);

        loginMessageGroup.alpha = 0f;

        messageCoroutine = null;
    }

    /// <summary>
    /// Smoothly fades a CanvasGroup.
    /// </summary>
    private IEnumerator FadeCanvasGroup(
        CanvasGroup group,
        float startAlpha,
        float targetAlpha,
        float duration)
    {
        // Prevent instant movement if duration is zero.
        if (duration <= 0f)
        {
            group.alpha = targetAlpha;
            yield break;
        }

        float elapsed = 0f;

        group.alpha = startAlpha;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(
                elapsed / duration
            );

            group.alpha = Mathf.Lerp(
                startAlpha,
                targetAlpha,
                progress
            );

            yield return null;
        }

        group.alpha = targetAlpha;
    }

    /// <summary>
    /// Immediately stops and hides any login message.
    /// </summary>
    private void StopLoginMessage()
    {
        if (messageCoroutine != null)
        {
            StopCoroutine(messageCoroutine);
            messageCoroutine = null;
        }

        loginMessageGroup.alpha = 0f;

        emptyMessageImage.SetActive(false);
        incorrectMessageImage.SetActive(false);
    }
}
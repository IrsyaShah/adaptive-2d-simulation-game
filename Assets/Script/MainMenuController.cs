using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [Header("Main Menu Buttons")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button settingsButton;

    private const string DefaultProfileSelectScenePath = "Assets/Scenes/ProfileSelectScene.unity";
    private const string DefaultSettingsScenePath = "Assets/Scenes/Settings.unity";

    [Header("Scene")]
    [SerializeField] private SceneFadeTransition sceneFadeTransition;
    [SerializeField] private string profileSelectScenePath = DefaultProfileSelectScenePath;
    [SerializeField] private string settingsScenePath = DefaultSettingsScenePath;

    private void OnEnable()
    {
        if (settingsButton != null)
        {
            settingsButton.onClick.AddListener(OpenSettings);
        }
    }

    private void OnDisable()
    {
        if (settingsButton != null)
        {
            settingsButton.onClick.RemoveListener(OpenSettings);
        }
    }

    private IEnumerator Start()
    {
        // Wait until DatabaseManager exists
        // and the database has finished initializing.
        while (DatabaseManager.Instance == null ||
               !DatabaseManager.Instance.IsDatabaseReady)
        {
            yield return null;
        }

        UpdateMainMenu();
    }

    private void UpdateMainMenu()
    {
        bool hasUsers =
            DatabaseManager.Instance.HasAnyUsers();

        Debug.Log(
            "Main Menu - Existing users: " + hasUsers
        );

        if (hasUsers)
        {
            // User already exists
            // Show CONTINUE
            // Hide NEW GAME

            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(true);
            }

            if (newGameButton != null)
            {
                newGameButton.gameObject.SetActive(false);
            }
        }
        else
        {
            // No users exist
            // Show NEW GAME
            // Hide CONTINUE

            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(false);
            }

            if (newGameButton != null)
            {
                newGameButton.gameObject.SetActive(true);
            }
        }
    }

    // =========================================================
    // OPEN PROFILE SELECTION
    // =========================================================

    /// <summary>Fades from the main menu into profile selection.</summary>
    public void OpenProfileSelection()
    {
        if (sceneFadeTransition == null)
        {
            Debug.LogError("Assign the Main Menu SceneFadeTransition component.", this);
            return;
        }

        if (string.IsNullOrWhiteSpace(profileSelectScenePath))
        {
            Debug.LogError("Assign the Profile Select scene path.", this);
            return;
        }

        sceneFadeTransition.BeginFadeToScene(profileSelectScenePath);
    }

    /// <summary>Fades from the main menu into the Settings scene.</summary>
    public void OpenSettings()
    {
        if (sceneFadeTransition == null)
        {
            Debug.LogError("Assign the Main Menu SceneFadeTransition component.", this);
            return;
        }

        if (string.IsNullOrWhiteSpace(settingsScenePath))
        {
            Debug.LogError("Assign the Settings scene path.", this);
            return;
        }

        sceneFadeTransition.BeginFadeToScene(settingsScenePath);
    }

    /// <summary>Closes the standalone game or exits Play Mode in the Unity Editor.</summary>
    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
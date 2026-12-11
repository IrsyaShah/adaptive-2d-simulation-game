using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SettingsController : MonoBehaviour
{
    private const string DesktopScenePath = "Assets/Scenes/DesktopScene.unity";
    private const string SettingsScenePath = "Assets/Scenes/Settings.unity";
    private const string SettingRootPath = "/Canvas/Setting";
    private const string ShadowPath = "/Canvas/Shadow";
    private const string AudioTabPath = "/Canvas/Setting/SettingButton/AudioButton";
    private const string TutorialTabPath = "/Canvas/Setting/SettingButton/TutorialButton";
    private const string AudioContentPath = "/Canvas/Setting/SettingButton/AudioContent";
    private const string TutorialContentPath = "/Canvas/Setting/SettingButton/TutorialContent";
    private const string MasterSliderPath = "/Canvas/Setting/SettingButton/AudioContent/Master/Slider";
    private const string MasterPercentLabelPath = "/Canvas/Setting/SettingButton/AudioContent/Master/Percent/Text";
    private const string MusicSliderPath = "/Canvas/Setting/SettingButton/AudioContent/Music/Slider";
    private const string MusicPercentLabelPath = "/Canvas/Setting/SettingButton/AudioContent/Music/Percent/Text";
    private const string SfxSliderPath = "/Canvas/Setting/SettingButton/AudioContent/SFX/Slider";
    private const string SfxPercentLabelPath = "/Canvas/Setting/SettingButton/AudioContent/SFX/Percent/Text";
    private const string ResetButtonPath = "/Canvas/Setting/SettingButton/AudioContent/ResetButton";
    private const string CloseButtonPath = "/Canvas/Setting/CloseButton";
    private const string MainMenuButtonPath = "/Canvas/Setting/SettingButton/MainMenuButton";
    private const string ConfirmDialogPath = "/Canvas/Setting/SettingButton/ConfirmDialog";
    private const string CancelMainMenuButtonPath = "/Canvas/Setting/SettingButton/ConfirmDialog/Background/CancelButton";
    private const string ExitMainMenuButtonPath = "/Canvas/Setting/SettingButton/ConfirmDialog/Background/ExitButton";
    private const string LegacyAudioTabPath = "/Canvas/Setting/SettingButton/Audio";
    private const string LegacyTutorialTabPath = "/Canvas/Setting/SettingButton/Tutorial";
    private const string LegacyAudioContentPath = "/Canvas/Setting/SettingButton/Audio/Content";
    private const string LegacyTutorialContentPath = "/Canvas/Setting/SettingButton/Tutorial/Content";
    private const string LegacyMasterSliderPath = "/Canvas/Setting/SettingButton/Audio/Content/Master/Slider";
    private const string LegacyMasterPercentLabelPath = "/Canvas/Setting/SettingButton/Audio/Content/Master/Percent/Text";
    private const string LegacyMusicSliderPath = "/Canvas/Setting/SettingButton/Audio/Content/Music/Slider";
    private const string LegacyMusicPercentLabelPath = "/Canvas/Setting/SettingButton/Audio/Content/Music/Percent/Text";
    private const string LegacySfxSliderPath = "/Canvas/Setting/SettingButton/Audio/Content/SFX/Slider";
    private const string LegacySfxPercentLabelPath = "/Canvas/Setting/SettingButton/Audio/Content/SFX/Percent/Text";
    private const string LegacyResetButtonPath = "/Canvas/Setting/SettingButton/Audio/Content/ResetButton";
    private const string SceneFadeTransitionPath = "/TransitionFade";
    private const string DesktopSceneFadeTransitionPath = "/Canvas";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenuScene.unity";
    private const float DefaultVolume = 0.5f;
    private const int PercentScale = 100;
    private const string PercentSuffix = "%";

    private Button audioTabButton;
    private Button tutorialTabButton;
    private Button resetButton;
    private Button closeButton;
    private Button mainMenuButton;
    private Button cancelMainMenuButton;
    private Button exitMainMenuButton;
    private GameObject confirmDialog;
    private GameObject audioContent;
    private GameObject tutorialContent;
    private Slider masterVolumeSlider;
    private Slider musicVolumeSlider;
    private Slider sfxVolumeSlider;
    private TMP_Text masterVolumeLabel;
    private TMP_Text musicVolumeLabel;
    private TMP_Text sfxVolumeLabel;
    private SceneFadeTransition sceneFadeTransition;
    private bool hasWarnedAudioManagerMissing;

    private void Start()
    {
    }

    private void OnEnable()
    {
        Initialize();
    }

    private void OnDisable()
    {
        UnbindListeners();
    }

    /// <summary>Resolves the settings UI, loads saved values, and binds listeners without duplicates.</summary>
    public void Initialize()
    {
        UnbindListeners();
        ResolveReferences();
        SetContentActive(confirmDialog, false);
        SetContentActive(audioContent, true);
        SetContentActive(tutorialContent, false);

        AudioManager audioManager = GetAudioManager();
        if (audioManager == null)
        {
            SetSliderAndLabel(masterVolumeSlider, masterVolumeLabel, DefaultVolume);
            SetSliderAndLabel(musicVolumeSlider, musicVolumeLabel, DefaultVolume);
            SetSliderAndLabel(sfxVolumeSlider, sfxVolumeLabel, DefaultVolume);
        }
        else
        {
            hasWarnedAudioManagerMissing = false;
            SetSliderAndLabel(masterVolumeSlider, masterVolumeLabel, audioManager.GetMasterVolume());
            SetSliderAndLabel(musicVolumeSlider, musicVolumeLabel, audioManager.GetMusicVolume());
            SetSliderAndLabel(sfxVolumeSlider, sfxVolumeLabel, audioManager.GetSfxVolume());
        }

        BindListeners();
    }

    /// <summary>Displays the Audio settings content and hides the Tutorial content.</summary>
    public void ShowAudioContent()
    {
        SetContentActive(audioContent, true);
        SetContentActive(tutorialContent, false);
    }

    /// <summary>Displays the Tutorial content and hides the Audio settings content.</summary>
    public void ShowTutorialContent()
    {
        SetContentActive(audioContent, false);
        SetContentActive(tutorialContent, true);
    }

    /// <summary>Resets all audio sliders and saved audio volumes to 50 percent, then selects Audio.</summary>
    public void ResetAudioSettings()
    {
        SetSliderAndLabel(masterVolumeSlider, masterVolumeLabel, DefaultVolume);
        SetSliderAndLabel(musicVolumeSlider, musicVolumeLabel, DefaultVolume);
        SetSliderAndLabel(sfxVolumeSlider, sfxVolumeLabel, DefaultVolume);

        AudioManager audioManager = GetAudioManager();
        if (audioManager != null)
        {
            audioManager.SetMasterVolume(DefaultVolume);
            audioManager.SetMusicVolume(DefaultVolume);
            audioManager.SetSfxVolume(DefaultVolume);
        }

        ShowAudioContent();
    }

    /// <summary>Closes the Desktop dialog or fades from the standalone Settings scene to Main Menu.</summary>
    public void CloseSettings()
    {
        if (IsDesktopDialogMode())
        {
            CloseDesktopDialog();
            return;
        }

        if (SceneManager.GetActiveScene().path != SettingsScenePath)
        {
            Debug.LogWarning("SettingsController can only close the Desktop dialog or standalone Settings scene.", this);
            return;
        }

        if (sceneFadeTransition == null)
        {
            sceneFadeTransition = FindComponentAtPath<SceneFadeTransition>(SceneFadeTransitionPath);
        }

        if (sceneFadeTransition == null)
        {
            Debug.LogWarning($"SettingsController could not find SceneFadeTransition at '{SceneFadeTransitionPath}'.", this);
            return;
        }

        sceneFadeTransition.BeginFadeToScene(MainMenuScenePath);
    }

    /// <summary>Opens the confirmation dialog for returning from Desktop Settings to the Main Menu.</summary>
    public void OpenMainMenuConfirmation()
    {
        if (!IsDesktopDialogMode())
        {
            Debug.LogWarning("The Main Menu confirmation is only available from Desktop Settings.", this);
            return;
        }

        SetContentActive(confirmDialog, true);
    }

    /// <summary>Dismisses the Main Menu confirmation while leaving Desktop Settings open.</summary>
    public void CancelMainMenuConfirmation()
    {
        SetContentActive(confirmDialog, false);
    }

    /// <summary>Fades from Desktop Settings to the Main Menu scene.</summary>
    public void ReturnToMainMenu()
    {
        if (!IsDesktopDialogMode())
        {
            Debug.LogWarning("The Main Menu confirmation can only return from Desktop Settings.", this);
            return;
        }

        if (sceneFadeTransition == null)
        {
            sceneFadeTransition = FindComponentAtPaths<SceneFadeTransition>(
                DesktopSceneFadeTransitionPath,
                SceneFadeTransitionPath);
        }

        if (sceneFadeTransition == null)
        {
            Debug.LogWarning("SettingsController could not find a SceneFadeTransition for the Main Menu return.", this);
            return;
        }

        sceneFadeTransition.BeginFadeToScene(MainMenuScenePath);
    }

    private void CloseDesktopDialog()
    {
        GameObject settingRoot = FindGameObjectAtPath(SettingRootPath);
        GameObject shadow = FindGameObjectAtPath(ShadowPath);
        SetContentActive(settingRoot, false);
        SetContentActive(shadow, false);
    }

    private bool IsDesktopDialogMode()
    {
        return SceneManager.GetActiveScene().path == DesktopScenePath;
    }

    private void ResolveReferences()
    {
        audioTabButton = FindComponentAtPaths<Button>(AudioTabPath, LegacyAudioTabPath);
        tutorialTabButton = FindComponentAtPaths<Button>(TutorialTabPath, LegacyTutorialTabPath);
        resetButton = FindComponentAtPaths<Button>(ResetButtonPath, LegacyResetButtonPath);
        closeButton = FindComponentAtPath<Button>(CloseButtonPath);
        if (IsDesktopDialogMode())
        {
            mainMenuButton = FindComponentAtPath<Button>(MainMenuButtonPath);
            cancelMainMenuButton = FindComponentAtPath<Button>(CancelMainMenuButtonPath);
            exitMainMenuButton = FindComponentAtPath<Button>(ExitMainMenuButtonPath);
            confirmDialog = FindGameObjectAtPath(ConfirmDialogPath);
        }
        else
        {
            mainMenuButton = null;
            cancelMainMenuButton = null;
            exitMainMenuButton = null;
            confirmDialog = null;
        }

        audioContent = FindGameObjectAtPaths(AudioContentPath, LegacyAudioContentPath);
        tutorialContent = FindGameObjectAtPaths(TutorialContentPath, LegacyTutorialContentPath);
        masterVolumeSlider = FindComponentAtPaths<Slider>(MasterSliderPath, LegacyMasterSliderPath);
        musicVolumeSlider = FindComponentAtPaths<Slider>(MusicSliderPath, LegacyMusicSliderPath);
        sfxVolumeSlider = FindComponentAtPaths<Slider>(SfxSliderPath, LegacySfxSliderPath);
        masterVolumeLabel = FindComponentAtPaths<TMP_Text>(MasterPercentLabelPath, LegacyMasterPercentLabelPath);
        musicVolumeLabel = FindComponentAtPaths<TMP_Text>(MusicPercentLabelPath, LegacyMusicPercentLabelPath);
        sfxVolumeLabel = FindComponentAtPaths<TMP_Text>(SfxPercentLabelPath, LegacySfxPercentLabelPath);
        sceneFadeTransition = FindComponentAtPaths<SceneFadeTransition>(
            SceneFadeTransitionPath,
            DesktopSceneFadeTransitionPath);
    }

    private void BindListeners()
    {
        if (audioTabButton != null)
        {
            audioTabButton.onClick.AddListener(ShowAudioContent);
        }

        if (tutorialTabButton != null)
        {
            tutorialTabButton.onClick.AddListener(ShowTutorialContent);
        }

        if (resetButton != null)
        {
            resetButton.onClick.AddListener(ResetAudioSettings);
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(CloseSettings);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.AddListener(OpenMainMenuConfirmation);
        }

        if (cancelMainMenuButton != null)
        {
            cancelMainMenuButton.onClick.AddListener(CancelMainMenuConfirmation);
        }

        if (exitMainMenuButton != null)
        {
            exitMainMenuButton.onClick.AddListener(ReturnToMainMenu);
        }

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.onValueChanged.AddListener(HandleMasterVolumeChanged);
        }

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.onValueChanged.AddListener(HandleMusicVolumeChanged);
        }

        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.onValueChanged.AddListener(HandleSfxVolumeChanged);
        }
    }

    private void UnbindListeners()
    {
        if (audioTabButton != null)
        {
            audioTabButton.onClick.RemoveListener(ShowAudioContent);
        }

        if (tutorialTabButton != null)
        {
            tutorialTabButton.onClick.RemoveListener(ShowTutorialContent);
        }

        if (resetButton != null)
        {
            resetButton.onClick.RemoveListener(ResetAudioSettings);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(CloseSettings);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(OpenMainMenuConfirmation);
        }

        if (cancelMainMenuButton != null)
        {
            cancelMainMenuButton.onClick.RemoveListener(CancelMainMenuConfirmation);
        }

        if (exitMainMenuButton != null)
        {
            exitMainMenuButton.onClick.RemoveListener(ReturnToMainMenu);
        }

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.onValueChanged.RemoveListener(HandleMasterVolumeChanged);
        }

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.onValueChanged.RemoveListener(HandleMusicVolumeChanged);
        }

        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.onValueChanged.RemoveListener(HandleSfxVolumeChanged);
        }
    }

    private void HandleMasterVolumeChanged(float volume)
    {
        UpdatePercentLabel(masterVolumeLabel, volume);
        AudioManager audioManager = GetAudioManager();
        if (audioManager != null)
        {
            audioManager.SetMasterVolume(volume);
        }
    }

    private void HandleMusicVolumeChanged(float volume)
    {
        UpdatePercentLabel(musicVolumeLabel, volume);
        AudioManager audioManager = GetAudioManager();
        if (audioManager != null)
        {
            audioManager.SetMusicVolume(volume);
        }
    }

    private void HandleSfxVolumeChanged(float volume)
    {
        UpdatePercentLabel(sfxVolumeLabel, volume);
        AudioManager audioManager = GetAudioManager();
        if (audioManager != null)
        {
            audioManager.SetSfxVolume(volume);
        }
    }

    private AudioManager GetAudioManager()
    {
        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null && !hasWarnedAudioManagerMissing)
        {
            Debug.LogWarning("SettingsController could not find AudioManager.Instance; audio values cannot be saved.", this);
            hasWarnedAudioManagerMissing = true;
        }

        return audioManager;
    }

    private void SetSliderAndLabel(Slider slider, TMP_Text label, float volume)
    {
        float displayValue = Mathf.Clamp01(volume);
        if (slider != null)
        {
            slider.SetValueWithoutNotify(Mathf.Clamp(displayValue, slider.minValue, slider.maxValue));
            displayValue = slider.value;
        }

        UpdatePercentLabel(label, displayValue);
    }

    private static void UpdatePercentLabel(TMP_Text label, float volume)
    {
        if (label == null)
        {
            return;
        }

        int percent = Mathf.RoundToInt(Mathf.Clamp01(volume) * PercentScale);
        label.text = string.Concat(percent, PercentSuffix);
    }

    private static void SetContentActive(GameObject content, bool isActive)
    {
        if (content != null)
        {
            content.SetActive(isActive);
        }
    }

    private GameObject FindGameObjectAtPaths(params string[] paths)
    {
        for (int pathIndex = 0; pathIndex < paths.Length; pathIndex++)
        {
            Transform targetTransform = FindTransformAtPath(paths[pathIndex]);
            if (targetTransform != null)
            {
                return targetTransform.gameObject;
            }
        }

        Debug.LogWarning("SettingsController could not find any configured GameObject path: " + string.Join(", ", paths), this);
        return null;
    }

    private T FindComponentAtPaths<T>(params string[] paths) where T : Component
    {
        for (int pathIndex = 0; pathIndex < paths.Length; pathIndex++)
        {
            Transform targetTransform = FindTransformAtPath(paths[pathIndex]);
            if (targetTransform == null)
            {
                continue;
            }

            T component = targetTransform.GetComponent<T>();
            if (component != null)
            {
                return component;
            }
        }

        Debug.LogWarning(
            "SettingsController could not find component '" + typeof(T).Name + "' at any configured path: " +
            string.Join(", ", paths),
            this);
        return null;
    }


    private GameObject FindGameObjectAtPath(string path)
    {
        Transform targetTransform = FindTransformAtPath(path);
        if (targetTransform == null)
        {
            Debug.LogWarning($"SettingsController could not find GameObject '{path}'.", this);
            return null;
        }

        return targetTransform.gameObject;
    }

    private T FindComponentAtPath<T>(string path) where T : Component
    {
        Transform targetTransform = FindTransformAtPath(path);
        if (targetTransform == null)
        {
            Debug.LogWarning($"SettingsController could not find GameObject '{path}'.", this);
            return null;
        }

        T component = targetTransform.GetComponent<T>();
        if (component == null)
        {
            Debug.LogWarning($"SettingsController could not find component '{typeof(T).Name}' on '{path}'.", this);
        }

        return component;
    }

    private Transform FindTransformAtPath(string path)
    {
        string relativePath = path.TrimStart('/');
        string[] pathSegments = relativePath.Split('/');
        Scene activeScene = SceneManager.GetActiveScene();
        GameObject[] sceneRoots = activeScene.GetRootGameObjects();

        for (int rootIndex = 0; rootIndex < sceneRoots.Length; rootIndex++)
        {
            Transform sceneRoot = sceneRoots[rootIndex].transform;
            if (sceneRoot.name == pathSegments[0])
            {
                if (pathSegments.Length == 1)
                {
                    return sceneRoot;
                }

                string childPath = string.Join("/", pathSegments, 1, pathSegments.Length - 1);
                Transform child = sceneRoot.Find(childPath);
                if (child != null)
                {
                    return child;
                }
            }

            Transform relativeChild = sceneRoot.Find(relativePath);
            if (relativeChild != null)
            {
                return relativeChild;
            }
        }

        return null;
    }
}

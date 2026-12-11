using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public sealed class AudioManager : MonoBehaviour
{
    private const string MasterVolumePreferenceKey = "Audio.MasterVolume";
    private const string MusicVolumePreferenceKey = "Audio.MusicVolume";
    private const string SfxVolumePreferenceKey = "Audio.SfxVolume";
    private const float DefaultMasterVolume = 0.5f;
    private const float DefaultMusicVolume = 0.5f;
    private const float DefaultSfxVolume = 0.5f;
    private const float VolumeBaseline = 0.5f;
    private const float MinimumMixerVolumeDb = -80f;
    private const float MasterBaselineDb = 0f;
    private const float MusicBaselineDb = -0.041748047f;
    private const float SfxBaselineDb = -0.0960792f;
    private const float DecibelsPerAmplitudeDoubling = 6.0206f;
    private const string MasterMixerParameter = "MasterVolume";
    private const string MusicMixerParameter = "MusicVolume";
    private const string SfxMixerParameter = "SFXVolume";
    private const string MainMenuSceneName = "MainMenuScene";
    private const string ProfileSelectSceneName = "ProfileSelectScene";
    private const string LoginSceneName = "LoginScene";
    private const string DesktopSceneName = "DesktopScene";
    private const string SplashSceneName = "SplashScene";
    private const string BootSceneName = "BootScene";
    private const string IntroCutsceneSceneName = "IntroCutsceneScene";
    private const string CutsceneSceneName = "Cutscene";
    private const string CreditSceneName = "Credit";

    public static AudioManager Instance { get; private set; }

    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource sfxSource;

    [SerializeField] private AudioClip loginErrorSound;
    [SerializeField] private AudioClip mainmenuhoverSound;
    [SerializeField] private AudioClip buttonHoverSound;
    [SerializeField] private AudioClip buttonClickSound;
    [SerializeField] private AudioClip enterKeySound;
    [SerializeField] private AudioClip deleteKeySound;
    [SerializeField] private AudioClip spaceKeySound;
    [SerializeField] private AudioClip mainMenuMusic;
    [SerializeField] private AudioClip loginMusic;
    [SerializeField] private AudioClip desktopMusic;
    [SerializeField] private AudioClip splashCueSound;
    [SerializeField] private AudioClip bootStartupSound;

    private float masterVolume;
    private float musicVolume;
    private float sfxVolume;
    private float musicDuckMultiplier = 1f;
    private AudioMixerGroup musicMixerGroup;
    private AudioMixerGroup sfxMixerGroup;
    private bool hasStarted;
    private bool hasWarnedMissingMixer;
    private bool hasWarnedMissingMusicGroup;
    private bool hasWarnedMissingSfxGroup;
    private bool hasWarnedMissingMasterParameter;
    private bool hasWarnedMissingMusicParameter;
    private bool hasWarnedMissingSfxParameter;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureAudioSources();
        LoadVolumes();
        ResolveMixerGroups();
        RouteManagedAudioSources();
        AudioListener.volume = 1f;

        SceneManager.sceneLoaded += HandleSceneLoaded;
        HandleSceneAudio(SceneManager.GetActiveScene().name);
    }

    private void Start()
    {
        if (Instance != this)
        {
            return;
        }

        ResolveMixerGroups();
        RouteManagedAudioSources();
        hasStarted = true;
        ApplyVolumeSettings();
    }

    private void OnDestroy()
    {
        if (Instance != this)
        {
            return;
        }

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        Instance = null;
    }

    /// <summary>Returns the saved master volume from 0 to 1.</summary>
    public float GetMasterVolume()
    {
        return masterVolume;
    }

    /// <summary>Saves and applies the master volume from 0 to 1.</summary>
    public void SetMasterVolume(float volume)
    {
        masterVolume = NormalizeVolume(volume, DefaultMasterVolume);
        PlayerPrefs.SetFloat(MasterVolumePreferenceKey, masterVolume);
        PlayerPrefs.Save();
        ApplyVolumeSettings();
    }

    /// <summary>Returns the saved music volume from 0 to 1.</summary>
    public float GetMusicVolume()
    {
        return musicVolume;
    }

    /// <summary>Temporarily scales music output without changing the saved player volume.</summary>
    /// <param name="volumeMultiplier">A multiplier from 0 (silent) to 1 (unducked).</param>
    public void BeginMusicDucking(float volumeMultiplier)
    {
        musicDuckMultiplier = NormalizeVolume(volumeMultiplier, 1f);
        ApplyVolumeSettings();
    }

    /// <summary>Restores music output to the player's current saved volume.</summary>
    public void EndMusicDucking()
    {
        if (Mathf.Approximately(musicDuckMultiplier, 1f))
        {
            return;
        }

        musicDuckMultiplier = 1f;
        ApplyVolumeSettings();
    }

    /// <summary>Saves and applies the music volume from 0 to 1.</summary>
    public void SetMusicVolume(float volume)
    {
        musicVolume = NormalizeVolume(volume, DefaultMusicVolume);
        PlayerPrefs.SetFloat(MusicVolumePreferenceKey, musicVolume);
        PlayerPrefs.Save();
        ApplyVolumeSettings();
    }

    /// <summary>Returns the saved sound-effects volume from 0 to 1.</summary>
    public float GetSfxVolume()
    {
        return sfxVolume;
    }

    /// <summary>Saves and applies the sound-effects volume from 0 to 1.</summary>
    public void SetSfxVolume(float volume)
    {
        sfxVolume = NormalizeVolume(volume, DefaultSfxVolume);
        PlayerPrefs.SetFloat(SfxVolumePreferenceKey, sfxVolume);
        PlayerPrefs.Save();
        ApplyVolumeSettings();
    }

    /// <summary>Routes an audio source through the shared sound-effects mixer group.</summary>
    /// <param name="source">The audio source to route.</param>
    public void RouteAudioSourceToSfx(AudioSource source)
    {
        if (source == null)
        {
            return;
        }

        if (sfxMixerGroup == null)
        {
            ResolveMixerGroups();
        }

        if (sfxMixerGroup != null)
        {
            source.outputAudioMixerGroup = sfxMixerGroup;
        }
    }




    /// <summary>Plays the existing login-error sound effect.</summary>
    public void ErrorLoginPop()
    {
        PlaySfx(loginErrorSound);
    }

    /// <summary>Plays the existing Main Menu hover sound effect.</summary>
    public void MainMenuHover()
    {
        PlaySfx(mainmenuhoverSound);
    }

    /// <summary>Plays the splash cue when the logo animation begins.</summary>
    public void PlaySplashCue()
    {
        PlaySfx(splashCueSound);
    }

    /// <summary>Plays the startup sound when the Boot Scene logo begins to appear.</summary>
    public void PlayBootStartupSound()
    {
        PlaySfx(bootStartupSound);
    }

    /// <summary>Plays the reusable button hover sound effect.</summary>
    public void PlayButtonHover()
    {
        PlaySfx(buttonHoverSound);
    }

    /// <summary>Plays the reusable button click sound effect.</summary>
    public void PlayButtonClick()
    {
        PlaySfx(buttonClickSound);
    }

    /// <summary>Plays the sound used for Enter and ordinary typed characters.</summary>
    public void PlayEnterKeySound()
    {
        PlaySfx(enterKeySound);
    }

    /// <summary>Plays the sound used when deleting text.</summary>
    public void PlayDeleteKeySound()
    {
        PlaySfx(deleteKeySound);
    }

    /// <summary>Plays the sound used when entering a space.</summary>
    public void PlaySpaceKeySound()
    {
        PlaySfx(spaceKeySound);
    }

    private void EnsureAudioSources()
    {
        if (sfxSource == null)
        {
            sfxSource = audioSource;
        }

        if (sfxSource == null)
        {
            sfxSource = GetComponent<AudioSource>();
        }

        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
        }

        if (audioSource == null)
        {
            audioSource = sfxSource;
        }

        if (musicSource == null || musicSource == sfxSource)
        {
            AudioSource[] audioSources = GetComponents<AudioSource>();
            musicSource = null;

            for (int sourceIndex = 0; sourceIndex < audioSources.Length; sourceIndex++)
            {
                if (audioSources[sourceIndex] != sfxSource)
                {
                    musicSource = audioSources[sourceIndex];
                    break;
                }
            }

            if (musicSource == null)
            {
                musicSource = gameObject.AddComponent<AudioSource>();
            }
        }

        musicSource.playOnAwake = false;
        musicSource.loop = true;
        sfxSource.playOnAwake = false;
    }

    private void LoadVolumes()
    {
        masterVolume = NormalizeVolume(
            PlayerPrefs.GetFloat(MasterVolumePreferenceKey, DefaultMasterVolume),
            DefaultMasterVolume);
        musicVolume = NormalizeVolume(
            PlayerPrefs.GetFloat(MusicVolumePreferenceKey, DefaultMusicVolume),
            DefaultMusicVolume);
        sfxVolume = NormalizeVolume(
            PlayerPrefs.GetFloat(SfxVolumePreferenceKey, DefaultSfxVolume),
            DefaultSfxVolume);
    }

    private void ApplyVolumeSettings()
    {
        AudioListener.volume = 1f;
        if (!hasStarted)
        {
            return;
        }

        if (audioMixer == null)
        {
            WarnMissingMixer();
            return;
        }

        TrySetMixerParameter(
            MasterMixerParameter,
            GetVolumeDecibels(masterVolume, MasterBaselineDb),
            ref hasWarnedMissingMasterParameter);

        TrySetMixerParameter(
            MusicMixerParameter,
            GetVolumeDecibels(musicVolume * musicDuckMultiplier, MusicBaselineDb),
            ref hasWarnedMissingMusicParameter);

        TrySetMixerParameter(
            SfxMixerParameter,
            GetVolumeDecibels(sfxVolume, SfxBaselineDb),
            ref hasWarnedMissingSfxParameter);
    }

    private void ResolveMixerGroups()
    {
        if (audioMixer == null)
        {
            musicMixerGroup = null;
            sfxMixerGroup = null;
            WarnMissingMixer();
            return;
        }

        musicMixerGroup = FindMixerGroup("Music", ref hasWarnedMissingMusicGroup);
        sfxMixerGroup = FindMixerGroup("SFX", ref hasWarnedMissingSfxGroup);
    }

    private AudioMixerGroup FindMixerGroup(string groupName, ref bool hasWarnedMissingGroup)
    {
        AudioMixerGroup[] matchingGroups = audioMixer.FindMatchingGroups(groupName);
        for (int groupIndex = 0; groupIndex < matchingGroups.Length; groupIndex++)
        {
            AudioMixerGroup matchingGroup = matchingGroups[groupIndex];
            if (matchingGroup != null && matchingGroup.name == groupName)
            {
                return matchingGroup;
            }
        }

        if (!hasWarnedMissingGroup)
        {
            Debug.LogWarning($"AudioManager could not find the '{groupName}' group in mixer '{audioMixer.name}'.", this);
            hasWarnedMissingGroup = true;
        }

        return null;
    }

    private void RouteManagedAudioSources()
    {
        if (musicSource != null && musicMixerGroup != null)
        {
            musicSource.outputAudioMixerGroup = musicMixerGroup;
        }

        RouteAudioSourceToSfx(sfxSource);
    }

    private void TrySetMixerParameter(string parameterName, float decibels, ref bool hasWarnedMissingParameter)
    {
        if (audioMixer.SetFloat(parameterName, decibels))
        {
            return;
        }

        if (!hasWarnedMissingParameter)
        {
            Debug.LogWarning(
                $"AudioManager could not set exposed mixer parameter '{parameterName}' on '{audioMixer.name}'.",
                this);
            hasWarnedMissingParameter = true;
        }
    }

    private static float GetVolumeDecibels(float volume, float baselineDecibels)
    {
        if (volume <= 0f)
        {
            return MinimumMixerVolumeDb;
        }

        float amplitudeRatio = volume / VolumeBaseline;
        float relativeDecibels = DecibelsPerAmplitudeDoubling * Mathf.Log(amplitudeRatio, 2f);
        return Mathf.Max(MinimumMixerVolumeDb, baselineDecibels + relativeDecibels);
    }

    private void WarnMissingMixer()
    {
        if (hasWarnedMissingMixer)
        {
            return;
        }

        Debug.LogWarning("AudioManager has no AudioMixer assigned; mixer volume controls are unavailable.", this);
        hasWarnedMissingMixer = true;
    }

    private void PlaySfx(AudioClip clip)
    {
        if (sfxSource == null || clip == null)
        {
            return;
        }

        sfxSource.PlayOneShot(clip);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode loadMode)
    {
        HandleSceneAudio(scene.name);
    }

    private void HandleSceneAudio(string sceneName)
    {
        if (sceneName == SplashSceneName)
        {
            StopMusic();
            return;
        }

        if (sceneName == BootSceneName
            || sceneName == IntroCutsceneSceneName
            || sceneName == CutsceneSceneName
            || sceneName == CreditSceneName)
        {
            StopMusic();
            return;
        }

        if (sceneName == MainMenuSceneName || sceneName == ProfileSelectSceneName)
        {
            PlayMusic(mainMenuMusic);
            return;
        }

        if (sceneName == LoginSceneName)
        {
            PlayMusic(loginMusic);
            return;
        }

        if (sceneName == DesktopSceneName)
        {
            PlayMusic(desktopMusic);
        }
    }

    private void PlayMusic(AudioClip clip)
    {
        if (musicSource == null)
        {
            return;
        }

        if (clip == null)
        {
            StopMusic();
            return;
        }

        if (musicSource.isPlaying && musicSource.clip == clip)
        {
            return;
        }

        musicSource.clip = clip;
        musicSource.Play();
    }

    private void StopMusic()
    {
        if (musicSource == null)
        {
            return;
        }

        musicSource.Stop();
        musicSource.clip = null;
    }

    private static float NormalizeVolume(float volume, float fallback)
    {
        if (float.IsNaN(volume) || float.IsInfinity(volume))
        {
            return fallback;
        }

        return Mathf.Clamp01(volume);
    }
}

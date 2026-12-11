using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

/// <summary>
/// Plays the profile's intro cutscene and routes to the boot scene when it finishes.
/// </summary>
public sealed class IntroCutsceneController : MonoBehaviour
{
    private const string BootScenePath = "Assets/Scenes/BootScene.unity";

    [SerializeField] private VideoPlayer videoPlayer;

    private DatabaseManager databaseManager;
    private int selectedUserId;
    private bool hasStartedPlayback;
    private bool hasTransitioned;

    private void OnEnable()
    {
        if (videoPlayer == null)
        {
            return;
        }

        videoPlayer.prepareCompleted += OnPrepareCompleted;
        videoPlayer.loopPointReached += OnLoopPointReached;
        videoPlayer.errorReceived += OnVideoErrorReceived;
    }

    private void Start()
    {
        databaseManager = DatabaseManager.Instance;
        if (databaseManager == null)
        {
            Debug.LogError("Intro cutscene cannot start because DatabaseManager was not found.", this);
            LoadBootScene();
            return;
        }

        if (!databaseManager.IsDatabaseReady)
        {
            Debug.LogError("Intro cutscene cannot start because the database is not ready.", this);
            LoadBootScene();
            return;
        }

        selectedUserId = databaseManager.CurrentUserId;
        if (selectedUserId <= 0)
        {
            Debug.LogError("Intro cutscene cannot start because no player profile is selected.", this);
            LoadBootScene();
            return;
        }

        if (videoPlayer == null)
        {
            Debug.LogError("Intro cutscene cannot start because its VideoPlayer is not assigned.", this);
            LoadBootScene();
            return;
        }

        if (databaseManager.HasCompletedIntroCutscene(selectedUserId))
        {
            LoadBootScene();
            return;
        }

        try
        {
            videoPlayer.Prepare();
        }
        catch (Exception exception)
        {
            Debug.LogError("Intro cutscene preparation failed: " + exception, this);
            LoadBootScene();
        }
    }

    private void OnDisable()
    {
        if (videoPlayer == null)
        {
            return;
        }

        videoPlayer.prepareCompleted -= OnPrepareCompleted;
        videoPlayer.loopPointReached -= OnLoopPointReached;
        videoPlayer.errorReceived -= OnVideoErrorReceived;
    }

    private void OnPrepareCompleted(VideoPlayer source)
    {
        if (hasTransitioned || source != videoPlayer)
        {
            return;
        }

        try
        {
            hasStartedPlayback = true;
            videoPlayer.Play();
        }
        catch (Exception exception)
        {
            Debug.LogError("Intro cutscene playback failed: " + exception, this);
            LoadBootScene();
        }
    }

    private void OnLoopPointReached(VideoPlayer source)
    {
        if (hasTransitioned || source != videoPlayer || !hasStartedPlayback)
        {
            return;
        }

        if (!databaseManager.MarkIntroCutsceneCompleted(selectedUserId))
        {
            Debug.LogWarning("Intro cutscene finished, but profile completion could not be saved.", this);
        }

        LoadBootScene();
    }

    private void OnVideoErrorReceived(VideoPlayer source, string message)
    {
        if (hasTransitioned || source != videoPlayer)
        {
            return;
        }

        Debug.LogError("Intro cutscene video error: " + message, this);
        LoadBootScene();
    }

    private void LoadBootScene()
    {
        if (hasTransitioned)
        {
            return;
        }

        hasTransitioned = true;
        SceneManager.LoadScene(BootScenePath);
    }
}

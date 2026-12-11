using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays serialized decision and voice feedback clips in a deduplicated sequence.
/// </summary>
public sealed class DecisionFeedbackAudioController : MonoBehaviour
{
    private const float VoiceMusicDuckMultiplier = 0.5f;

    [SerializeField] private AudioClip correctDecisionSound;
    [SerializeField] private AudioClip correctVoice;
    [SerializeField] private AudioClip wrongDecisionSound;
    [SerializeField] private AudioClip wrongVoice;
    [SerializeField] private AudioSource audioSource;

    private readonly Queue<DecisionFeedbackRequest> queuedRequests = new Queue<DecisionFeedbackRequest>();
    private readonly HashSet<string> playedDecisionKeys = new HashSet<string>();
    private readonly HashSet<string> missingClipWarnings = new HashSet<string>();
    private bool isProcessingQueue;
    private bool missingAudioSourceWarningLogged;
    private bool isMusicDucked;

    private void OnEnable()
    {
        if (!isProcessingQueue && queuedRequests.Count > 0)
        {
            StartCoroutine(ProcessQueuedRequests());
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        queuedRequests.Clear();
        isProcessingQueue = false;
        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.loop = false;
        }

        EndMusicDucking();
    }


    /// <summary>
    /// Queues one decision-sound and matching voice pair for playback. Repeated decision keys
    /// are ignored for this controller's lifetime; distinct keys are played in request order.
    /// </summary>
    /// <param name="decisionKey">Stable profile, run, scenario, and action identifier.</param>
    /// <param name="isCorrect">Selects the correct or wrong feedback pair.</param>
    public void PlayDecisionFeedback(string decisionKey, bool isCorrect)
    {
        if (string.IsNullOrWhiteSpace(decisionKey))
        {
            Debug.LogWarning("Decision feedback was not queued because its decision key is empty.", this);
            return;
        }

        string normalizedDecisionKey = decisionKey.Trim();
        if (!playedDecisionKeys.Add(normalizedDecisionKey))
        {
            return;
        }

        queuedRequests.Enqueue(new DecisionFeedbackRequest(isCorrect));
        if (!isProcessingQueue && isActiveAndEnabled)
        {
            StartCoroutine(ProcessQueuedRequests());
        }
    }

    private IEnumerator ProcessQueuedRequests()
    {
        isProcessingQueue = true;
        while (queuedRequests.Count > 0)
        {
            DecisionFeedbackRequest request = queuedRequests.Dequeue();
            AudioClip decisionClip = request.IsCorrect ? correctDecisionSound : wrongDecisionSound;
            AudioClip voiceClip = request.IsCorrect ? correctVoice : wrongVoice;
            WarnMissingClip(decisionClip, request.IsCorrect ? "correct decision" : "wrong decision");
            WarnMissingClip(voiceClip, request.IsCorrect ? "correct voice" : "wrong voice");
            if (decisionClip == null && voiceClip == null)
            {
                continue;
            }

            AudioSource source = ResolveAudioSource();
            if (source == null || !source.isActiveAndEnabled)
            {
                WarnMissingAudioSource();
                continue;
            }

            if (decisionClip != null)
            {
                yield return PlayClipAndWait(source, decisionClip, false);
            }

            if (voiceClip != null)
            {
                yield return PlayClipAndWait(source, voiceClip, true);
            }
        }

        isProcessingQueue = false;
    }

    private IEnumerator PlayClipAndWait(AudioSource source, AudioClip clip, bool duckMusic)
    {
        source.Stop();
        source.loop = false;
        source.clip = clip;
        if (duckMusic)
        {
            BeginMusicDucking();
        }

        source.Play();
        while (source != null && source.isActiveAndEnabled && source.clip == clip && source.isPlaying)
        {
            yield return null;
        }

        if (duckMusic)
        {
            EndMusicDucking();
        }
    }

    private void BeginMusicDucking()
    {
        if (isMusicDucked)
        {
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            return;
        }

        audioManager.BeginMusicDucking(VoiceMusicDuckMultiplier);
        isMusicDucked = true;
    }

    private void EndMusicDucking()
    {
        if (!isMusicDucked)
        {
            return;
        }

        isMusicDucked = false;
        AudioManager.Instance?.EndMusicDucking();
    }

    private AudioSource ResolveAudioSource()
    {
        if (audioSource != null)
        {
            return audioSource;
        }

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            return null;
        }

        audioSource = canvas.GetComponent<AudioSource>();
        if (audioSource == null && canvas.rootCanvas != null)
        {
            audioSource = canvas.rootCanvas.GetComponent<AudioSource>();
        }

        return audioSource;
    }

    private void WarnMissingAudioSource()
    {
        if (missingAudioSourceWarningLogged)
        {
            return;
        }

        Debug.LogWarning("Decision feedback audio has no active AudioSource on this controller or its Canvas.", this);
        missingAudioSourceWarningLogged = true;
    }

    private void WarnMissingClip(AudioClip clip, string clipDescription)
    {
        if (clip != null || !missingClipWarnings.Add(clipDescription))
        {
            return;
        }

        Debug.LogWarning("Decision feedback is missing its " + clipDescription + " clip; available feedback will still play.", this);
    }

    private readonly struct DecisionFeedbackRequest
    {
        public readonly bool IsCorrect;

        public DecisionFeedbackRequest(bool isCorrect)
        {
            IsCorrect = isCorrect;
        }
    }
}

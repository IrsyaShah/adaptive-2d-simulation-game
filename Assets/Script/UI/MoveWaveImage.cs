using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Animates child UI bars from the spectrum of a specific phone-call narration clip.</summary>
public sealed class MoveWaveImage : MonoBehaviour
{
    private const int SpectrumSampleCount = 256;
    private const float DefaultRestingHeight = 2.5f;
    private const float DefaultMaximumHeight = 44f;
    private const float DefaultSpectrumSensitivity = 1000f;
    private const float DefaultSmoothingSpeed = 18f;

    [SerializeField] private AudioSource narrationAudioSource;
    [SerializeField] private AudioClip narrationClip;
    [SerializeField, Min(0f)] private float restingHeight = DefaultRestingHeight;
    [SerializeField, Min(0f)] private float maximumHeight = DefaultMaximumHeight;
    [SerializeField, Min(0f)] private float spectrumSensitivity = DefaultSpectrumSensitivity;
    [SerializeField, Min(0.01f)] private float smoothingSpeed = DefaultSmoothingSpeed;

    private readonly float[] spectrumSamples = new float[SpectrumSampleCount];
    private RectTransform[] bars = System.Array.Empty<RectTransform>();
    private Vector2[] authoredSizes = System.Array.Empty<Vector2>();
    private bool configurationWarningLogged;

    private void Awake()
    {
        CacheBars();
        SetBarsToRestingHeight();
        ValidateConfiguration();
    }

    private void Update()
    {
        if (narrationAudioSource == null || narrationClip == null || bars.Length == 0)
        {
            return;
        }

        if (!narrationAudioSource.isPlaying || narrationAudioSource.clip != narrationClip)
        {
            SmoothBarsToRestingHeight();
            return;
        }

        UpdateWaveformFromSpectrum();
    }

    private void OnDisable()
    {
        SetBarsToRestingHeight();
    }

    private void CacheBars()
    {
        Image[] images = GetComponentsInChildren<Image>(true);
        List<RectTransform> validBars = new List<RectTransform>(images.Length);
        List<Vector2> initialSizes = new List<Vector2>(images.Length);

        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] == null)
            {
                continue;
            }

            RectTransform bar = images[i].rectTransform;
            validBars.Add(bar);
            initialSizes.Add(bar.sizeDelta);
        }

        bars = validBars.ToArray();
        authoredSizes = initialSizes.ToArray();

        if (bars.Length == 0)
        {
            LogConfigurationWarning("No child UI Image bars were found under this SoundWave object.");
        }
    }

    private void UpdateWaveformFromSpectrum()
    {
        narrationAudioSource.GetSpectrumData(spectrumSamples, 0, FFTWindow.Hamming);

        float deltaTime = Time.unscaledDeltaTime;
        float smoothing = GetSmoothingFactor(deltaTime);
        float heightRange = Mathf.Max(0f, maximumHeight - restingHeight);

        for (int i = 0; i < bars.Length; i++)
        {
            RectTransform bar = bars[i];
            if (bar == null)
            {
                continue;
            }

            float magnitude = GetBandMagnitude(i);
            float amplitude = Mathf.Clamp01(magnitude * spectrumSensitivity);
            float targetHeight = restingHeight + amplitude * heightRange;
            Vector2 size = bar.sizeDelta;
            size.x = authoredSizes[i].x;
            size.y = Mathf.Lerp(size.y, targetHeight, smoothing);
            bar.sizeDelta = size;
        }
    }

    private float GetBandMagnitude(int barIndex)
    {
        float barCount = bars.Length;
        float startPosition = barIndex / barCount;
        float endPosition = (barIndex + 1f) / barCount;
        int lastBin = spectrumSamples.Length - 1;
        int startBin = Mathf.Clamp(
            1 + Mathf.FloorToInt(startPosition * startPosition * (lastBin - 1)),
            1,
            lastBin - 1);
        int endBin = Mathf.Clamp(
            1 + Mathf.CeilToInt(endPosition * endPosition * (lastBin - 1)),
            startBin + 1,
            spectrumSamples.Length);

        float peakMagnitude = 0f;
        for (int i = startBin; i < endBin; i++)
        {
            peakMagnitude = Mathf.Max(peakMagnitude, spectrumSamples[i]);
        }

        return peakMagnitude;
    }

    private void SmoothBarsToRestingHeight()
    {
        float smoothing = GetSmoothingFactor(Time.unscaledDeltaTime);
        float height = Mathf.Max(0f, restingHeight);

        for (int i = 0; i < bars.Length; i++)
        {
            RectTransform bar = bars[i];
            if (bar == null)
            {
                continue;
            }

            Vector2 size = bar.sizeDelta;
            size.x = authoredSizes[i].x;
            size.y = Mathf.Lerp(size.y, height, smoothing);
            bar.sizeDelta = size;
        }
    }

    private float GetSmoothingFactor(float deltaTime)
    {
        return 1f - Mathf.Exp(-Mathf.Max(0.01f, smoothingSpeed) * deltaTime);
    }

    private void SetBarsToRestingHeight()
    {
        float height = Mathf.Max(0f, restingHeight);
        for (int i = 0; i < bars.Length; i++)
        {
            RectTransform bar = bars[i];
            if (bar == null)
            {
                continue;
            }

            Vector2 size = bar.sizeDelta;
            size.x = authoredSizes[i].x;
            size.y = height;
            bar.sizeDelta = size;
        }
    }

    private void ValidateConfiguration()
    {
        if (narrationAudioSource == null)
        {
            LogConfigurationWarning("Assign the shared phone-call narration AudioSource.");
        }
        else if (narrationClip == null)
        {
            LogConfigurationWarning("Assign the narration AudioClip this waveform should follow.");
        }
        else if (bars.Length == 0)
        {
            LogConfigurationWarning("Add child UI Image bars under this SoundWave object.");
        }
    }

    private void LogConfigurationWarning(string message)
    {
        if (configurationWarningLogged)
        {
            return;
        }

        configurationWarningLogged = true;
        Debug.LogWarning("MoveWaveImage: " + message, this);
    }
}

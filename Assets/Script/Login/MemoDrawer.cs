using System.Collections;
using UnityEngine;

public sealed class MemoDrawer : MonoBehaviour
{
    [Header("Memo Tab")]
    [SerializeField] private CanvasGroup tabGroup;
    [SerializeField] private LoginManager loginManager;

    [Header("Hint Pulse")]
    [SerializeField, Range(0f, 1f)] private float pulseMinAlpha = 0.93f;
    [SerializeField, Range(0f, 1f)] private float pulseMaxAlpha = 1f;
    [SerializeField, Min(0.1f)] private float pulseCycleDuration = 3f;

    [Header("Memo Panel")]
    [SerializeField] private CanvasGroup memoPanelGroup;

    private bool isOpen;
    private Coroutine hintPulseCoroutine;

    private void Awake()
    {
        if (tabGroup == null || memoPanelGroup == null)
        {
            Debug.LogError(
                "Assign all MemoDrawer references in the Inspector.",
                this
            );

            enabled = false;
            return;
        }

        if (loginManager == null)
        {
            loginManager = transform.root.GetComponent<LoginManager>();
        }

        SetHintVisible(true);
        SetMemoVisible(false);
        memoPanelGroup.gameObject.SetActive(false);

        if (loginManager != null &&
            !loginManager.IsHintAcknowledgedForCurrentProfile)
        {
            hintPulseCoroutine = StartCoroutine(PulseHint());
        }
    }

    private void OnDisable()
    {
        StopHintPulse();

        if (tabGroup != null)
        {
            tabGroup.alpha = 1f;
        }
    }

    /// <summary>
    /// Opens the memo immediately and hides the hint button.
    /// </summary>
    public void OpenMemo()
    {
        if (isOpen)
        {
            return;
        }

        isOpen = true;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayButtonClick();
        }

        StopHintPulse();
        tabGroup.alpha = 1f;

        if (loginManager != null)
        {
            loginManager.AcknowledgeHintAndUnlockLogin();
        }

        memoPanelGroup.gameObject.SetActive(true);
        SetMemoVisible(true);
        SetHintVisible(false);
    }

    /// <summary>
    /// Closes the memo immediately and restores the hint button.
    /// </summary>
    public void CloseMemo()
    {
        if (!isOpen)
        {
            return;
        }

        isOpen = false;
        SetMemoVisible(false);
        memoPanelGroup.gameObject.SetActive(false);
        SetHintVisible(true);
    }

    private IEnumerator PulseHint()
    {
        float minimumAlpha = Mathf.Clamp01(pulseMinAlpha);
        float maximumAlpha = Mathf.Clamp(pulseMaxAlpha, minimumAlpha, 1f);
        float cycleDuration = Mathf.Max(0.1f, pulseCycleDuration);
        float elapsed = 0f;

        while (true)
        {
            elapsed += Time.unscaledDeltaTime;
            float cyclePosition = (elapsed / cycleDuration) * Mathf.PI * 2f;
            float pulse = (Mathf.Sin(cyclePosition) + 1f) * 0.5f;
            tabGroup.alpha = Mathf.Lerp(minimumAlpha, maximumAlpha, pulse);
            yield return null;
        }
    }

    private void StopHintPulse()
    {
        if (hintPulseCoroutine == null)
        {
            return;
        }

        StopCoroutine(hintPulseCoroutine);
        hintPulseCoroutine = null;
    }

    private void SetHintVisible(bool isVisible)
    {
        tabGroup.alpha = isVisible ? 1f : 0f;
        tabGroup.interactable = isVisible;
        tabGroup.blocksRaycasts = isVisible;
    }

    private void SetMemoVisible(bool isVisible)
    {
        memoPanelGroup.alpha = isVisible ? 1f : 0f;
        memoPanelGroup.interactable = isVisible;
        memoPanelGroup.blocksRaycasts = isVisible;
    }
}

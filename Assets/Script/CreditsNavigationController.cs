using UnityEngine;
using UnityEngine.UI;

public sealed class CreditsNavigationController : MonoBehaviour
{
    private const string DefaultCreditScenePath = "Assets/Scenes/Credit.unity";

    [SerializeField] private Button creditsButton;
    [SerializeField] private SceneFadeTransition sceneFadeTransition;
    [SerializeField] private string creditScenePath = DefaultCreditScenePath;

    private void Awake()
    {
        if (creditsButton == null)
        {
            Debug.LogError("Assign the Main Menu Credits Button.", this);
        }

        if (sceneFadeTransition == null)
        {
            Debug.LogError("Assign the Main Menu SceneFadeTransition component.", this);
        }

        if (creditsButton == null || sceneFadeTransition == null)
        {
            return;
        }

        creditsButton.onClick.RemoveListener(OpenCredits);
        creditsButton.onClick.AddListener(OpenCredits);
    }

    /// <summary>Starts the fade transition to the Credit scene.</summary>
    public void OpenCredits()
    {
        if (sceneFadeTransition == null)
        {
            Debug.LogError("Cannot open Credits because SceneFadeTransition is not assigned.", this);
            return;
        }

        if (string.IsNullOrWhiteSpace(creditScenePath))
        {
            Debug.LogError("Assign the Credit scene path in the Inspector.", this);
            return;
        }

        sceneFadeTransition.BeginFadeToScene(creditScenePath);
    }

    private void OnDestroy()
    {
        if (creditsButton != null)
        {
            creditsButton.onClick.RemoveListener(OpenCredits);
        }
    }
}

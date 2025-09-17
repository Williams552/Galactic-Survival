using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class EndGameUIManager : MonoBehaviour
{
    [SerializeField] private GameObject endGamePanel;
    [SerializeField] private TextMeshProUGUI endGameText;
    [SerializeField] private Button returnToLobbyButton;

    void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged += OnGameStateChanged;
        }
        if (endGamePanel != null) endGamePanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= OnGameStateChanged;
        }
    }

    private void OnGameStateChanged(GameState state)
    {
        if (state == GameState.Victory)
        {
            ShowEndGamePanel("Victory");
        }
        else if (state == GameState.Defeat)
        {
            ShowEndGamePanel("Defeat");
        }
        else if (state == GameState.Playing || state == GameState.MainMenu)
        {
            if (endGamePanel != null) endGamePanel.SetActive(false);
        }
    }

    private void ShowEndGamePanel(string message)
    {
        if (endGamePanel != null)
        {
            endGamePanel.SetActive(true);
            if (endGameText != null)
            {
                endGameText.text = message;
            }
            if (returnToLobbyButton != null)
            {
                returnToLobbyButton.onClick.RemoveAllListeners();
                returnToLobbyButton.onClick.AddListener(() => GameManager.Instance.RequestReturnToMenu());
            }
        }
    }
}
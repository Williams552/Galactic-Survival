using UnityEngine;
using UnityEngine.UI;

public class GameScreenController : MonoBehaviour
{
    [Header("Victory Screen")]
    public GameObject winScreen;
    public Button winReplayButton;
    public Button winMenuButton;
    
    [Header("Defeat Screen")]
    public GameObject defeatScreen;
    public Button defeatRetryButton;
    public Button defeatMenuButton;
    
    [Header("Animation (Optional)")]
    public Animator screenAnimator;

    private void OnEnable()
    {
        // Đăng ký lắng nghe thay đổi game state
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        }
    }

    private void OnDisable()
    {
        // Hủy đăng ký để tránh memory leak
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
        }
    }

    private void Start()
    {
        // Đảm bảo tất cả screens ẩn khi bắt đầu
        SetScreenActive(winScreen, false);
        SetScreenActive(defeatScreen, false);

        // Setup button listeners
        SetupButtons();
    }

    private void SetupButtons()
    {
        // Victory buttons
        if (winReplayButton != null)
            winReplayButton.onClick.AddListener(() => OnActionClicked("Replay"));
        if (winMenuButton != null)
            winMenuButton.onClick.AddListener(() => OnActionClicked("Menu"));

        // Defeat buttons  
        if (defeatRetryButton != null)
            defeatRetryButton.onClick.AddListener(() => OnActionClicked("Retry"));
        if (defeatMenuButton != null)
            defeatMenuButton.onClick.AddListener(() => OnActionClicked("Menu"));
    }

    private void HandleGameStateChanged(GameState newState)
    {
        // Ẩn tất cả screens trước
        SetScreenActive(winScreen, false);
        SetScreenActive(defeatScreen, false);

        // Hiển thị screen tương ứng
        switch (newState)
        {
            case GameState.Victory:
                SetScreenActive(winScreen, true);
                TriggerAnimation("Victory");
                Debug.Log("GameScreenController: Hiển thị màn hình chiến thắng");
                break;
                
            case GameState.Defeat:
                SetScreenActive(defeatScreen, true);
                TriggerAnimation("Defeat");
                Debug.Log("GameScreenController: Hiển thị màn hình thất bại");
                break;
                
            case GameState.Playing:
                // Ẩn tất cả screens khi đang chơi
                break;
        }
    }

    private void SetScreenActive(GameObject screen, bool active)
    {
        if (screen != null)
            screen.SetActive(active);
    }

    private void TriggerAnimation(string triggerName)
    {
        if (screenAnimator != null)
            screenAnimator.SetTrigger(triggerName);
    }

    private void OnActionClicked(string action)
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("GameScreenController: GameManager.Instance is null!");
            return;
        }

        switch (action)
        {
            case "Replay":
            case "Retry":
                // Restart thông qua GameManager để consistent
                GameManager.Instance.RestartLevel();
                break;
                
            case "Menu":
                // Về menu chính thông qua GameManager
                GameManager.Instance.RequestReturnToMenu();
                break;
                
            default:
                Debug.LogWarning($"GameScreenController: Unknown action '{action}'");
                break;
        }
        
        Debug.Log($"GameScreenController: Thực hiện {action}");
    }

    // Method for backward compatibility / manual calls
    public void ShowWinScreen()
    {
        Debug.Log("GameScreenController.ShowWinScreen() called - Consider using GameManager.TriggerVictory() instead");
        SetScreenActive(winScreen, true);
    }

    public void ShowDefeatScreen()
    {
        Debug.Log("GameScreenController.ShowDefeatScreen() called - Consider using GameManager.TriggerDefeat() instead");
        SetScreenActive(defeatScreen, true);
    }
}

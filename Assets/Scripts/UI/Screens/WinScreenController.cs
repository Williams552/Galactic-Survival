using UnityEngine;

public class WinScreenController : MonoBehaviour
{
    [Header("UI References")]
    public GameObject winScreen;           // Panel chứa UI victory
    public UnityEngine.UI.Button replayButton;    // Nút chơi lại (tùy chọn)
    public UnityEngine.UI.Button menuButton;      // Nút về menu (tùy chọn)

    [Header("Animation (Optional)")]
    public Animator winAnimator;           // Animator cho hiệu ứng victory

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
        // Đảm bảo winScreen ẩn khi bắt đầu
        if (winScreen != null)
        {
            winScreen.SetActive(false);
        }

        // Setup button listeners nếu có
        if (replayButton != null)
        {
            replayButton.onClick.AddListener(OnReplayClicked);
        }

        if (menuButton != null)
        {
            menuButton.onClick.AddListener(OnMenuClicked);
        }
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (winScreen == null) return;

        bool shouldShow = (newState == GameState.Victory);
        winScreen.SetActive(shouldShow);

        // Chạy animation nếu có
        if (shouldShow && winAnimator != null)
        {
            winAnimator.SetTrigger("ShowVictory");
        }

        Debug.Log($"WinScreen: {(shouldShow ? "Hiển thị" : "Ẩn")} màn hình chiến thắng");
    }

    private void OnReplayClicked()
    {
        // Restart level hiện tại
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }

    private void OnMenuClicked()
    {
        // Về menu chính
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RequestReturnToMenu();
        }
    }
}

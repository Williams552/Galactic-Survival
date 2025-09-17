using UnityEngine;

public class DefeatScreenController : MonoBehaviour
{
    [Header("UI References")]
    public GameObject defeatScreen;        // Panel chứa UI defeat
    public UnityEngine.UI.Button retryButton;     // Nút thử lại
    public UnityEngine.UI.Button menuButton;      // Nút về menu

    [Header("Animation (Optional)")]
    public Animator defeatAnimator;        // Animator cho hiệu ứng defeat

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
        // Đảm bảo defeatScreen ẩn khi bắt đầu
        if (defeatScreen != null)
        {
            defeatScreen.SetActive(false);
        }

        // Setup button listeners nếu có
        if (retryButton != null)
        {
            retryButton.onClick.AddListener(OnRetryClicked);
        }

        if (menuButton != null)
        {
            menuButton.onClick.AddListener(OnMenuClicked);
        }
    }

    private void HandleGameStateChanged(GameState newState)
    {
        if (defeatScreen == null) return;

        bool shouldShow = (newState == GameState.Defeat);
        defeatScreen.SetActive(shouldShow);

        // Chạy animation nếu có
        if (shouldShow && defeatAnimator != null)
        {
            defeatAnimator.SetTrigger("ShowDefeat");
        }

        Debug.Log($"DefeatScreen: {(shouldShow ? "Hiển thị" : "Ẩn")} màn hình thất bại");
    }

    private void OnRetryClicked()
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

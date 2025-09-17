using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HUDManager : BaseSingleton<HUDManager>
{
    [Header("Resource Display")]
    public TMP_Text inventoryText;  // Display inventory resources
    public TMP_Text warehouseText;  // Display warehouse resources

    [Header("Health Display")]
    public Image heathBar;          // Player health bar, managed by fillAmount
    public TMP_Text baseHPText;     // Display Base HP (e.g., "Base HP: 100/200")

    [Header("Wave Display")]
    public TMP_Text waveInfoText;   // Display current wave and remaining enemies
    public TMP_Text countdownText;  // Display countdown to next wave

    [Header("Event Channels")]
    public ResourceChangedEvent inventoryChangedEvent;
    public ResourceChangedEvent warehouseChangedEvent;
    public HealthChangedEvent healthChangedEvent;
    public WaveProgressEvent waveProgressEvent;
    public CountdownEvent countdownEvent;
    public GameActionEvent gameActionEvent;

    public void UpdateInventoryDisplay(int inventoryAmount)
    {
        inventoryText.text = "Inventory: " + inventoryAmount.ToString();  // Update inventory HUD
    }

    public void UpdateWarehouseDisplay(int warehouseAmount)
    {
        Debug.Log("Warehouse Amount: " + warehouseAmount);
        warehouseText.text = "Warehouse: " + warehouseAmount.ToString();  // Update warehouse HUD
    }

    public void UpdateBaseHPDisplay(int current, int max)
    {
        if (baseHPText != null)
        {
            baseHPText.text = $"Base HP: {current}";
        }
    }

    // Method to update the health bar's fill amount
    public void UpdateHealthBar(int currentHP, int maxHP)
    {
        // Calculate health percentage and update fill amount
        heathBar.fillAmount = (float)currentHP / maxHP;
    }

    // Method to update wave information display
    public void UpdateWaveInfo(int waveIndex, int remainingEnemies)
    {
        if (waveInfoText != null)
            waveInfoText.text = $"Wave {waveIndex} - Enemies: {remainingEnemies}";
    }

    // Method to update countdown display
    public void UpdateCountdown(float seconds)
    {
        if (countdownText != null)
        {
            // Chỉ hiển thị countdown khi có thời gian còn lại (giữa các wave)
            if (seconds > 0)
            {
                countdownText.gameObject.SetActive(true);
                countdownText.text = $"Next Wave In: {seconds:F1}s";
            }
            else
            {
                // Ẩn countdown khi đang spawn wave hoặc không có countdown
                countdownText.gameObject.SetActive(false);
            }
        }
    }

    // Method to hide countdown (called when wave starts spawning)
    public void HideCountdown()
    {
        if (countdownText != null)
            countdownText.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        if (inventoryChangedEvent != null) inventoryChangedEvent.OnEvent.AddListener(OnInventoryChanged);
        if (warehouseChangedEvent != null) warehouseChangedEvent.OnEvent.AddListener(OnWarehouseChanged);
        if (healthChangedEvent != null) healthChangedEvent.OnEvent.AddListener(OnHealthChanged);
        if (waveProgressEvent != null) waveProgressEvent.OnEvent.AddListener(OnWaveProgress);
        if (countdownEvent != null) countdownEvent.OnEvent.AddListener(OnCountdownUpdate);
        if (gameActionEvent != null) gameActionEvent.OnEvent.AddListener(OnGameAction);

        // Listen for building spawn so we can subscribe to Base's HP changes
    }

    private void OnDisable()
    {
        if (inventoryChangedEvent != null) inventoryChangedEvent.OnEvent.RemoveListener(OnInventoryChanged);
        if (warehouseChangedEvent != null) warehouseChangedEvent.OnEvent.RemoveListener(OnWarehouseChanged);
        if (healthChangedEvent != null) healthChangedEvent.OnEvent.RemoveListener(OnHealthChanged);
        if (waveProgressEvent != null) waveProgressEvent.OnEvent.RemoveListener(OnWaveProgress);
        if (countdownEvent != null) countdownEvent.OnEvent.RemoveListener(OnCountdownUpdate);
        if (gameActionEvent != null) gameActionEvent.OnEvent.RemoveListener(OnGameAction);

    }

    private void OnInventoryChanged(int newAmount)
    {
        UpdateInventoryDisplay(newAmount);
    }

    private void OnWarehouseChanged(int newAmount)
    {
        UpdateWarehouseDisplay(newAmount);
    }

    private void OnHealthChanged(int current, int max)
    {
        UpdateHealthBar(current, max);
    }

    private void OnWaveProgress(int waveIndex, int remaining)
    {
        // Update wave info display when wave progress changes
        UpdateWaveInfo(waveIndex, remaining);
        Debug.Log($"Wave {waveIndex} — remaining enemies: {remaining}");
    }

    private void OnCountdownUpdate(float seconds)
    {
        // Update countdown display via event instead of static call
        UpdateCountdown(seconds);
    }

    private void OnGameAction(GameAction action)
    {
        switch (action)
        {
            case GameAction.HideCountdown:
                HideCountdown();
                break;
                // Add more actions as needed
        }
    }
}

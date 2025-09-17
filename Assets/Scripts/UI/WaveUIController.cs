using UnityEngine;
using TMPro;

public class WaveUIController : MonoBehaviour
{
    [Header("Wave UI")]
    public TextMeshProUGUI waveInfoText;
    public TextMeshProUGUI countdownText;

    public void UpdateWaveInfo(int waveIndex, int remainingEnemies)
    {
        if (waveInfoText != null)
            waveInfoText.text = $"Wave {waveIndex} - Enemies: {remainingEnemies}";
    }

    public void UpdateCountdown(float seconds)
    {
        if (countdownText != null)
            countdownText.text = $"Next Wave In: {seconds:F1}s";
    }
}

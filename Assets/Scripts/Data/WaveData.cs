using UnityEngine;

[CreateAssetMenu(fileName = "WaveData", menuName = "Waves/Wave Data", order = 0)]
public class WaveData : ScriptableObject
{
    [Header("Enemy Spawn Settings")] 
    public GameObject enemyPrefab;   // Loại enemy của wave
    public int enemyCount = 5;       // Số lượng enemy spawn trong wave
    public float spawnInterval = 1f; // Thời gian giữa mỗi lần spawn
}

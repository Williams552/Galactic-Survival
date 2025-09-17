using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.Pun;
// Requires WaveData & WaveSet ScriptableObjects (Assets/Scripts/Data/Waves)
using UnityEngine.UI;

public class SpawnPoint : MonoBehaviour
{
    [Header("Wave Configuration (ScriptableObject)")]
    public WaveSet waveSet;                // Tập hợp các wave (SO)
    public PathfindingManager pathfindingManager; // Quản lý đường đi
    public WaveProgressEvent waveProgressEvent; // Event channel for wave progress
    public CountdownEvent countdownEvent;  // Event channel for countdown updates
    public GameActionEvent gameActionEvent; // Event channel for game actions
    [SerializeField] private float firstWaveDelay = 10f; // Delay khởi động wave đầu tiên sau khi vào phòng

    private int currentWaveIndex = 0;      // Chỉ số của wave hiện tại
    private int remainingEnemies;          // Số lượng enemy còn lại trong wave hiện tại
    private bool isSpawning = false;      // Cờ kiểm tra có đang sinh enemy hay không
    private float nextWaveTime;           // Thời gian bắt đầu wave tiếp theo
    private bool isWaitingForNextWave = false; // Cờ kiểm tra có đang đợi wave tiếp theo
    private int spawnedEnemies = 0;        // Số enemy đã spawn trong wave hiện tại

    private void Start()
    {
        // Ensure pathfindingManager is assigned
        if (pathfindingManager == null)
        {
            pathfindingManager = FindObjectOfType<PathfindingManager>();
            if (pathfindingManager == null)
            {
                Debug.LogError("SpawnPoint: pathfindingManager is null and not found in scene. Enemies will not have pathfinding.");
            }
        }

        // Only start countdown if offline (single-player) or if already in room and MasterClient
        if (!PhotonNetwork.IsConnected || (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient))
        {
            BeginFirstWaveCountdown();
        }
        else
        {
            Debug.Log("SpawnPoint: Waiting for network join before starting wave countdown.");
        }
    }

    // Public method to begin the first wave countdown (called by AutoConnectPhoton on join)
    public void BeginFirstWaveCountdown()
    {
        if (isWaitingForNextWave) return; // Already started
        nextWaveTime = Time.time + firstWaveDelay;
        isWaitingForNextWave = true;
        Debug.Log("SpawnPoint: Countdown to first wave started!");
    }

    private void OnValidate()
    {
        if (waveSet == null)
        {
            Debug.LogWarning("[SpawnPoint] Chưa gán WaveSet ScriptableObject.");
        }
    }

    private void StartNextWave()
    {
        if (waveSet == null || waveSet.waves == null || waveSet.waves.Length == 0)
        {
            Debug.LogWarning("SpawnPoint: WaveSet chưa được gán hoặc không có wave nào.");
            return;
        }

        if (currentWaveIndex >= waveSet.waves.Length)
        {
            // Nếu hoàn thành tất cả các wave, hiển thị màn hình chiến thắng
            WinGame();
            return;
        }
        WaveData currentWave = waveSet.waves[currentWaveIndex];
        remainingEnemies = currentWave.enemyCount;
        spawnedEnemies = 0; // Reset số enemy đã spawn
        isWaitingForNextWave = false; // Không còn đợi wave tiếp theo

        // UI sẽ được cập nhật qua WaveProgressEvent -> HUDManager
        if (waveProgressEvent != null) waveProgressEvent.Raise(currentWaveIndex + 1, remainingEnemies);

        // Ẩn countdown khi bắt đầu spawn wave via event
        if (gameActionEvent != null) gameActionEvent.Raise(GameAction.HideCountdown);

        StartCoroutine(SpawnEnemies(currentWave));
    }

    private IEnumerator SpawnEnemies(WaveData wave)
    {
        isSpawning = true;
        for (int i = 0; i < wave.enemyCount; i++)
        {
            SpawnEnemy(wave.enemyPrefab);
            spawnedEnemies++;
            // Cập nhật UI ngay khi spawn (chưa trừ remainingEnemies)
            if (waveProgressEvent != null) waveProgressEvent.Raise(currentWaveIndex + 1, remainingEnemies);
            yield return new WaitForSeconds(wave.spawnInterval);
        }
        isSpawning = false;

        // Không tự động chuyển wave, chờ tất cả enemies chết/đến base
        // CheckWaveCompletion() sẽ được gọi từ Enemy khi chúng chết/đến base
    }

    private void SpawnEnemy(GameObject enemyPrefab)
    {
        // Only MasterClient should spawn enemies
        if (PhotonNetwork.IsMasterClient)
        {
            string path = $"Enemies/{enemyPrefab.name}";
            Debug.Log($"SpawnEnemy: IsMasterClient={PhotonNetwork.IsMasterClient} prefabPath='{path}'");
            GameObject newEnemy = PhotonNetwork.Instantiate(path, transform.position, Quaternion.identity);
            if (newEnemy == null)
            {
                return;
            }
            Enemy enemyScript = newEnemy.GetComponent<Enemy>();
            Debug.Log($"SpawnEnemy: Instantiated {newEnemy.name} - PhotonView owner: {newEnemy.GetPhotonView()?.Owner}");
            if (enemyScript != null)
            {
                enemyScript.pathfindingManager = pathfindingManager;
                // Đăng ký SpawnPoint để Enemy có thể báo cáo khi chết/đến base
                enemyScript.spawnPoint = this;
            }

            // Quick scene count to help debug disappearing enemies
            Debug.Log("Active enemies in scene after spawn: " + FindObjectsOfType<Enemy>().Length);
        }
    }

    // Method để Enemy gọi khi chết hoặc đến base
    public void OnEnemyRemoved()
    {
        remainingEnemies--;

        // Cập nhật UI
        if (waveProgressEvent != null)
            waveProgressEvent.Raise(currentWaveIndex + 1, remainingEnemies);

        // Kiểm tra xem wave đã hoàn thành chưa
        CheckWaveCompletion();
    }

    private void CheckWaveCompletion()
    {
        // Kiểm tra nếu tất cả enemies trong wave hiện tại đã được xử lý
        if (remainingEnemies <= 0 && !isSpawning)
        {
            // Wave hoàn thành
            currentWaveIndex++;

            if (currentWaveIndex < waveSet.waves.Length)
            {
                // Còn wave tiếp theo, bắt đầu countdown
                nextWaveTime = Time.time + waveSet.waveInterval;
                isWaitingForNextWave = true;
            }
            else
            {
                // Hết tất cả wave, kích hoạt victory
                if (gameActionEvent != null) gameActionEvent.Raise(GameAction.HideCountdown);
                WinGame();
            }
        }
    }

    private void WinGame()
    {
        // Only MasterClient should trigger victory to avoid race conditions
        if (PhotonNetwork.IsMasterClient)
        {
            Debug.Log("SpawnPoint: MasterClient triggering victory!");
            if (GameManager.Instance != null)
            {
                GameManager.Instance.TriggerVictory(); // Không cần delay parameter
            }
            else
            {
                Debug.LogWarning("SpawnPoint: GameManager.Instance is null!");
            }
        }
        else
        {
            Debug.Log("SpawnPoint: Non-MasterClient detected win condition, but only MasterClient can trigger victory.");
        }

        // UI sẽ được quản lý bởi GameScreenController thông qua GameManager.OnGameStateChanged
        // User sẽ click button để về menu, không tự động
    }

    private void Update()
    {
        // Kiểm tra xem có đến lúc bắt đầu wave tiếp theo không
        if (isWaitingForNextWave && Time.time >= nextWaveTime)
        {
            // Chỉ MasterClient trong phòng mới được phép bắt đầu wave
            if (PhotonNetwork.IsConnectedAndReady && PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient)
            {
                isWaitingForNextWave = false;
                StartNextWave();
                return;
            }
            else
            {
                // Chưa sẵn sàng mạng hoặc chưa là Master -> tiếp tục chờ, không bắt đầu wave để tránh bỏ lỡ lượt spawn
                Debug.Log("SpawnPoint: Waiting for Photon room & MasterClient before starting wave...");
                return;
            }
        }

        // Chỉ hiển thị countdown khi đang đợi wave tiếp theo
        if (isWaitingForNextWave)
        {
            float timeUntilNextWave = nextWaveTime - Time.time;

            if (timeUntilNextWave > 0)
            {
                // Còn thời gian countdown, hiển thị via event
                if (countdownEvent != null) countdownEvent.Raise(timeUntilNextWave);
            }
            else
            {
                // Hết thời gian countdown, ẩn đi via event
                if (gameActionEvent != null) gameActionEvent.Raise(GameAction.HideCountdown);
            }
        }
        else
        {
            // Không đang đợi wave, ẩn countdown via event
            if (gameActionEvent != null) gameActionEvent.Raise(GameAction.HideCountdown);
        }
    }
}
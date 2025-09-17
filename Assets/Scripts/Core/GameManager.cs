using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.Pun;
using Photon.Realtime;

public enum GameState
{
    MainMenu,
    Playing,
    Victory,
    Defeat
}

[RequireComponent(typeof(PhotonView))]
public class GameManager : MonoBehaviourPunCallbacks
{
    public static GameManager Instance;

    public GameState State { get; private set; } = GameState.MainMenu;

    public event Action<GameState> OnGameStateChanged;

    [SerializeField] private Transform playerSpawn; // Assign spawn position in Inspector

    private PhotonView _photonView;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _photonView = GetComponent<PhotonView>();
            if (_photonView == null)
            {
                Debug.LogError("GameManager: PhotonView component missing!");
            }
            // Subscribe to scene loaded event
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // If we loaded a game scene (not menu), spawn player
        if (scene.name.Contains("Map") || scene.name.Contains("Game")) // Adjust condition as needed
        {
            SetState(GameState.Playing);
            SpawnPlayer();
        }
        else if (scene.name.Contains("Menu") || scene.name.Contains("Main"))
        {
            SetState(GameState.MainMenu);
        }
    }

    private void SpawnPlayer()
    {
        // Use assigned spawn point
        if (playerSpawn == null)
        {
            Debug.LogError("GameManager: PlayerSpawn not assigned in Inspector.");
            return;
        }

        Debug.Log($"Spawning player at {playerSpawn.position} for {PhotonNetwork.LocalPlayer.NickName}");
        var go = PhotonNetwork.Instantiate("Player/PlayerPrefab", playerSpawn.position, Quaternion.identity);
        if (go == null)
        {
            Debug.LogError("Failed to instantiate Player/PlayerPrefab. Check prefab path and Photon settings.");
            return;
        }
        Debug.Log($"Player instantiated: {go.name} with PhotonView ID {go.GetPhotonView()?.ViewID}");
        PhotonNetwork.LocalPlayer.TagObject = go;
        HookHealth(go);

        // Sync UI after spawn
        StartCoroutine(SyncUIAfterSpawn());

        // Re-enable message queue after spawning
        PhotonNetwork.IsMessageQueueRunning = true;
    }

    private void HookHealth(GameObject playerGo)
    {
        if (playerGo == null) return;
        var health = playerGo.GetComponent<PlayerHealthManager>();
        if (health == null) return;

        health.OnDied -= HandlePlayerDied;
        health.OnDied += HandlePlayerDied;
        health.ResetFullHealth();
    }

    private void HandlePlayerDied(PlayerHealthManager health)
    {
        if (health != null && health.photonView != null && health.photonView.IsMine)
        {
            RespawnPlayer();
        }
    }

    public void RespawnPlayer()
    {
        if (playerSpawn == null) return;
        StartCoroutine(RespawnFlow(playerSpawn));
    }

    private IEnumerator RespawnFlow(Transform playerSpawn)
    {
        var old = PhotonNetwork.LocalPlayer.TagObject as GameObject;
        if (old != null)
        {
            PhotonNetwork.Destroy(old);
        }

        yield return new WaitForSeconds(3f);

        var go = PhotonNetwork.Instantiate("Player/PlayerPrefab", playerSpawn.position, Quaternion.identity);
        PhotonNetwork.LocalPlayer.TagObject = go;
        HookHealth(go);
    }

    private IEnumerator SyncUIAfterSpawn()
    {
        yield return null;

        // Sync PlayerInventory -> HUD
        var localInv = PlayerInventory.GetLocal();
        if (localInv != null)
        {
            var invEvent = localInv.inventoryChangedEvent;
            if (invEvent != null)
            {
                invEvent.Raise(localInv.resourceInInventory);
            }
        }

        // Sync Warehouse -> HUD
        if (Warehouse.Instance != null)
        {
            var whEvent = Warehouse.Instance.warehouseChangedEvent;
            if (whEvent != null)
            {
                whEvent.Raise(Warehouse.Instance.totalResources);
            }
        }
    }

    public void SetState(GameState newState)
    {
        if (State == newState) return;
        State = newState;
        OnGameStateChanged?.Invoke(State);
    }

    // Public method to trigger victory flow; only MasterClient should call this
    public void TriggerVictory()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning("GameManager.TriggerVictory: Only MasterClient can trigger victory!");
            return;
        }

        // Broadcast victory to all clients
        if (_photonView != null)
        {
            _photonView.RPC("RPC_TriggerVictory", RpcTarget.AllBuffered);
        }
        else
        {
            // Fallback for offline mode
            TriggerVictoryLocal();
        }
    }

    // Public method to trigger defeat flow; only MasterClient should call this
    public void TriggerDefeat()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning("GameManager.TriggerDefeat: Only MasterClient can trigger defeat!");
            return;
        }

        // Broadcast defeat to all clients
        if (_photonView != null)
        {
            _photonView.RPC("RPC_TriggerDefeat", RpcTarget.AllBuffered);
        }
        else
        {
            // Fallback for offline mode
            TriggerDefeatLocal();
        }
    }

    // RPC method to handle victory on all clients
    [PunRPC]
    private void RPC_TriggerVictory()
    {
        TriggerVictoryLocal();
    }

    // RPC method to handle defeat on all clients
    [PunRPC]
    private void RPC_TriggerDefeat()
    {
        TriggerDefeatLocal();
    }

    // Local victory handling (called by RPC or offline mode)
    private void TriggerVictoryLocal()
    {
        SetState(GameState.Victory);
    }

    // Local defeat handling (called by RPC or offline mode)
    private void TriggerDefeatLocal()
    {
        SetState(GameState.Defeat);
    }

    // Public method to restart current level
    public void RestartLevel()
    {
        Debug.Log("GameManager: Restarting current level");
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // Public method to request return to menu
    public void RequestReturnToMenu(float delaySeconds = 0f)
    {
        StartCoroutine(ReturnToMenuAfterDelay(delaySeconds));
    }

    private IEnumerator ReturnToMenuAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        Debug.Log("GameManager: Returning to main menu");
        // Load main menu scene - change name if your scene has a different name
        SceneManager.LoadScene("Menu");
    }
}

using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;

public class AutoConnectPhoton : MonoBehaviourPunCallbacks
{
    [SerializeField] private string roomName = "TestRoom"; // Tên phòng để test
    [SerializeField] private byte maxPlayersPerRoom = 4;   // Số lượng người chơi tối đa trong phòng
    [SerializeField] private Transform playerSpawn;       // Vị trí cơ bản để spawn và respawn nhân vật

    void Start()
    {
        Debug.Log("Kết nối đến Photon...");
        PhotonNetwork.ConnectUsingSettings(); // Sử dụng các thiết lập từ PhotonServerSettings
    }

    public override void OnConnectedToMaster()
    {
        Debug.Log("Đã kết nối tới máy chủ Photon thành công!");
        JoinOrCreateRoom();
    }

    private void JoinOrCreateRoom()
    {
        Debug.Log($"Tham gia hoặc tạo phòng: {roomName}");
        RoomOptions roomOptions = new RoomOptions();
        roomOptions.MaxPlayers = maxPlayersPerRoom;
        PhotonNetwork.JoinOrCreateRoom(roomName, roomOptions, TypedLobby.Default);
    }

    public override void OnJoinedRoom()
    {
        Debug.Log($"Đã tham gia phòng: {PhotonNetwork.CurrentRoom.Name}");
        SpawnPlayer();
        // Sync HUD with current inventory/warehouse values after spawn/join
        StartCoroutine(SyncUIAfterJoin());

        // If MasterClient, start the wave countdown
        if (PhotonNetwork.IsMasterClient)
        {
            var spawnPoint = FindObjectOfType<SpawnPoint>();
            if (spawnPoint != null)
            {
                spawnPoint.BeginFirstWaveCountdown();
            }
            else
            {
                Debug.LogWarning("AutoConnectPhoton: No SpawnPoint found in scene to start wave countdown.");
            }
        }
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"Không thể tham gia phòng: {message}. Đang thử tạo phòng mới...");
        JoinOrCreateRoom();
    }

    private void SpawnPlayer()
    {
        if (playerSpawn == null)
        {
            Debug.LogError("Base position không được thiết lập. Đặt base position trong Inspector.");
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
    }

    public void RespawnPlayer()
    {
        if (playerSpawn == null) return;
        StartCoroutine(RespawnFlow());
    }

    private IEnumerator RespawnFlow()
    {
        // Destroy current player avatar
        var old = PhotonNetwork.LocalPlayer.TagObject as GameObject;
        if (old != null)
        {
            PhotonNetwork.Destroy(old);
        }

        yield return new WaitForSeconds(3f); // delay trước khi respawn

        var go = PhotonNetwork.Instantiate("Player/PlayerPrefab", playerSpawn.position, Quaternion.identity);
        PhotonNetwork.LocalPlayer.TagObject = go;
        HookHealth(go);
    }

    private void HookHealth(GameObject playerGo)
    {
        if (playerGo == null) return;
        var health = playerGo.GetComponent<PlayerHealthManager>();
        if (health == null) return;

        // Unsubscribe previous (safety) then subscribe
        health.OnDied -= HandlePlayerDied;
        health.OnDied += HandlePlayerDied;
        // Ensure HUD sync with full health on spawn
        health.ResetFullHealth();
    }

    private void HandlePlayerDied(PlayerHealthManager health)
    {
        // Only respawn local player's avatar
        if (health != null && health.photonView != null && health.photonView.IsMine)
        {
            RespawnPlayer();
        }
    }

    // Wait a frame so spawned objects (PlayerInventory) have time to initialize, then raise SO events to update HUD
    private IEnumerator SyncUIAfterJoin()
    {
        // wait one frame to allow player prefab Awake/Start to run
        yield return null;

        // Sync PlayerInventory -> HUD (local player's inventory)
        var localInv = PlayerInventory.GetLocal();
        if (localInv != null)
        {
            var invEvent = localInv.inventoryChangedEvent;
            if (invEvent != null)
            {
                invEvent.Raise(localInv.resourceInInventory);
                Debug.Log($"Synced Inventory UI: {localInv.resourceInInventory}");
            }
            else
            {
                Debug.LogWarning("AutoConnectPhoton: PlayerInventory.inventoryChangedEvent is not assigned.");
            }
        }
        else
        {
            Debug.LogWarning("AutoConnectPhoton: Local PlayerInventory not found when syncing UI.");
        }

        // Sync Warehouse -> HUD
        if (Warehouse.Instance != null)
        {
            var whEvent = Warehouse.Instance.warehouseChangedEvent;
            if (whEvent != null)
            {
                whEvent.Raise(Warehouse.Instance.totalResources);
                Debug.Log($"Synced Warehouse UI: {Warehouse.Instance.totalResources}");
            }
            else
            {
                Debug.LogWarning("AutoConnectPhoton: Warehouse.warehouseChangedEvent is not assigned.");
            }
        }
        else
        {
            Debug.LogWarning("AutoConnectPhoton: Warehouse.Instance is null when syncing UI.");
        }

        // Sync Base HP -> HUD
        var baseObj = FindObjectOfType<Base>();
        if (baseObj != null && HUDManager.Instance != null)
        {
            HUDManager.Instance.UpdateBaseHPDisplay(baseObj.CurrentHP, baseObj.data != null ? baseObj.data.maxHP : 1);
            Debug.Log($"Synced Base HP UI: {baseObj.CurrentHP}/{baseObj.data?.maxHP ?? 1}");
        }
        else
        {
            if (baseObj == null) Debug.LogWarning("AutoConnectPhoton: No Base found in scene to sync HP.");
            if (HUDManager.Instance == null) Debug.LogWarning("AutoConnectPhoton: HUDManager.Instance is null when syncing Base HP.");
        }
    }

    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"Tạo phòng thất bại: {message}");
    }
}

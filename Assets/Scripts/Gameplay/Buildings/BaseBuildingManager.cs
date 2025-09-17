using UnityEngine;
using Photon.Pun;
using UnityEngine.EventSystems;
using UnityEngine.Tilemaps;
using System;

public class BaseBuildingManager : MonoBehaviourPunCallbacks
{
    // Event dispatched when building mode changes. Subscribers should unsubscribe on disable.
    public static event Action<bool> OnBuildingModeChanged;

    public GameObject[] buildingPrefabs; // Mảng các công trình có thể xây dựng
    private Transform buildArea;      
    public Grid gridLayout;              // Lưới để căn chỉnh xây dựng
    public int selectedBuildingIndex = 0; // Công trình được chọn để xây
    public GameObject scrollView;         // ScrollView chứa các công trình
    public PathfindingManager pathfindingManager;
    public BuildingUIManager buildingUIManager;
    public Tilemap tilemap;
    [Header("Resources")]
    public string buildingResourcesFolder = "Building"; // folder under Resources where prefabs live

    private bool isBuildingMode = false;
    private bool isPointerOverUI = false;  // Trạng thái con trỏ chuột có đang ở UI không
    private GameObject currentPreview;     // Công trình preview hiện tại
    private GameObject currentGridOverlay; // Đối tượng lưới mờ hiện tại
    private LineRenderer rangeRenderer;    // LineRenderer để vẽ tầm bắn

    // Expose building mode state for UI to read
    public bool IsBuildingMode { get { return isBuildingMode; } }

    void Update()
    {
        // Toggle build mode (client side UI)
        if (Input.GetKeyDown(KeyCode.B))
        {
            if (buildingUIManager != null) buildingUIManager.ToggleBuildingMode();
            else SetBuildingMode(!isBuildingMode);
        }

        // Do not allow placement actions while pointer over UI
        bool pointerOverUI = buildingUIManager != null
            ? buildingUIManager.IsPointerOverUIElement()
            : (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject());

        if (pointerOverUI)
        {
            if (!isPointerOverUI)
            {
                isPointerOverUI = true;
                if (buildingUIManager != null) buildingUIManager.HidePreview();
                // else: no local preview when UI manager not present
            }
            // Allow WASD even when over UI, but block mouse actions
        }
        else if (isPointerOverUI)
        {
            isPointerOverUI = false;
            if (buildingUIManager != null) buildingUIManager.ShowPreview();
            // else: no local preview when UI manager not present
        }

        if (!isBuildingMode) return;

        Vector3 mousePosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        Vector3Int cellPosition = gridLayout.WorldToCell(mousePosition);
        // Prefer UI-managed preview if present
        if (buildingUIManager != null) buildingUIManager.UpdatePreviewPosition(cellPosition);

        // Only block mouse clicks if over UI, allow WASD always
        if (pointerOverUI)
        {
            return; // Block mouse placement/destroy when over UI
        }

        if (Input.GetMouseButtonDown(0))
        {
            TryRequestBuild(cellPosition);
        }
        else if (Input.GetMouseButtonDown(1))
        {
            TryRequestDestroy(cellPosition);
        }
    }

    private void TryRequestBuild(Vector3Int cellPosition)
    {
        // Only Master validates & performs build. Others send RPC request.
        if (PhotonNetwork.IsMasterClient)
        {
            ExecuteBuild(cellPosition, selectedBuildingIndex, PhotonNetwork.LocalPlayer);
        }
        else
        {
            if (photonView != null)
            {
                photonView.RPC("RPC_RequestBuild", RpcTarget.MasterClient, selectedBuildingIndex, cellPosition.x, cellPosition.y, cellPosition.z, PhotonNetwork.LocalPlayer.ActorNumber);
            }
            else
            {
                Debug.LogWarning("BaseBuildingManager.TryRequestBuild: photonView is null; cannot send RPC_RequestBuild.");
            }
        }
    }

    private void TryRequestDestroy(Vector3Int cellPosition)
    {
        if (PhotonNetwork.IsMasterClient)
        {
            ExecuteDestroy(cellPosition);
        }
        else
        {
            photonView.RPC("RPC_RequestDestroy", RpcTarget.MasterClient, cellPosition.x, cellPosition.y, cellPosition.z, PhotonNetwork.LocalPlayer.ActorNumber);
        }
    }

    private bool CanAfford(BuildingData data)
    {
        return Warehouse.Instance != null && Warehouse.Instance.totalResources >= data.cost;
    }

    private void Spend(BuildingData data)
    {
        Warehouse.Instance?.SpendResources(data.cost);
    }

    private void ExecuteBuild(Vector3Int cellPosition, int buildingIndex, Photon.Realtime.Player requestingPlayer)
    {
        if (tilemap.HasTile(cellPosition)) return; // grid occupancy by tilemap tile
        Vector3 buildPosition = gridLayout.GetCellCenterWorld(cellPosition);
        if (IsPositionOccupied(buildPosition)) return;
        // Validate buildingIndex and prefab
        if (buildingPrefabs == null || buildingIndex < 0 || buildingIndex >= buildingPrefabs.Length)
        {
            Debug.LogWarning($"BaseBuildingManager.ExecuteBuild: invalid buildingIndex {buildingIndex}");
            return;
        }

        var prefab = buildingPrefabs[buildingIndex];
        if (prefab == null)
        {
            Debug.LogWarning($"BaseBuildingManager.ExecuteBuild: prefab at index {buildingIndex} is null");
            return;
        }

        // Support either legacy Building or new BuildingCore prefabs
        BuildingData data = null;
        // Prefer BuildingCore; legacy Building is deprecated
        var coreComp = prefab.GetComponent<BuildingCore>();
        if (coreComp != null)
        {
            data = coreComp.data;
        }
        else
        {
            Debug.LogWarning($"BaseBuildingManager.ExecuteBuild: prefab '{prefab.name}' has no BuildingCore; legacy Building is deprecated and not supported for new builds.");
        }

        if (data == null)
        {
            Debug.LogWarning($"BaseBuildingManager.ExecuteBuild: BuildingData missing on prefab '{prefab.name}' (no Building or BuildingCore found)");
            return;
        }

        if (!CanAfford(data)) return;
        Spend(data); // Warehouse handles RPC & events

        // Network instantiate (room object) so late joiners get it automatically
        // PhotonNetwork.Instantiate looks up prefabs under Resources by path. Our prefabs are under Resources/{buildingResourcesFolder}/
        string resourcePath = string.IsNullOrEmpty(buildingResourcesFolder) ? prefab.name : (buildingResourcesFolder + "/" + prefab.name);
        var instance = PhotonNetwork.Instantiate(resourcePath, buildPosition, Quaternion.identity, 0);
        if (instance == null)
        {
            Debug.LogError($"BaseBuildingManager.ExecuteBuild: PhotonNetwork.Instantiate returned null for resourcePath '{resourcePath}'");
            return;
        }

        var pv = instance.GetComponent<Photon.Pun.PhotonView>();
        if (pv == null)
        {
            Debug.LogError($"BaseBuildingManager.ExecuteBuild: instantiated object '{instance.name}' has no PhotonView. Ensure prefab under Resources has a PhotonView component.");
            return;
        }

        // If the instantiated prefab uses the legacy Building component, set its gridPosition.
        var coreInst = instance.GetComponent<BuildingCore>();
        if (coreInst != null)
        {
            coreInst.GridPosition = cellPosition;
        }
        else
        {
            Debug.LogWarning($"BaseBuildingManager.ExecuteBuild: instantiated object '{instance.name}' has no BuildingCore; legacy Building is deprecated.");
        }

        // Broadcast pathfinding registration to all (including late joiners) via buffered RPC with viewID
        if (photonView != null)
        {
            photonView.RPC("RPC_RegisterObstacle", RpcTarget.AllBuffered, cellPosition.x, cellPosition.y, cellPosition.z, pv.ViewID);
        }
        else
        {
            Debug.LogWarning("BaseBuildingManager.ExecuteBuild: photonView is null; cannot RPC_RegisterObstacle. Registering locally if possible.");
            // Fallback: register locally on master (if running locally)
            if (pv != null)
            {
                // Call the local method directly to register
                RPC_RegisterObstacle(cellPosition.x, cellPosition.y, cellPosition.z, pv.ViewID);
            }
        }

    // Resources already synced by Warehouse
    }

    private void ExecuteDestroy(Vector3Int cellPosition)
    {
        Vector3 worldPos = gridLayout.GetCellCenterWorld(cellPosition);
        Collider2D[] colliders = Physics2D.OverlapCircleAll(worldPos, 0.1f);
        foreach (var c in colliders)
        {
            if (c.CompareTag("Building"))
            {
                var pv = c.GetComponent<Photon.Pun.PhotonView>();
                if (pv != null && pv.IsMine)
                {
                    PhotonNetwork.Destroy(c.gameObject);
                }
                else if (pv == null)
                {
                    // Fallback: local destroy (shouldn't happen if all are networked)
                    Destroy(c.gameObject);
                }
            }
        }
        if (photonView != null)
        {
            photonView.RPC("RPC_UnregisterObstacle", RpcTarget.AllBuffered, cellPosition.x, cellPosition.y, cellPosition.z);
        }
        else
        {
            Debug.LogWarning("BaseBuildingManager.ExecuteDestroy: photonView is null; cannot RPC_UnregisterObstacle. Removing locally.");
            RPC_UnregisterObstacle(cellPosition.x, cellPosition.y, cellPosition.z);
        }
    // Resources already synced by Warehouse
    }

    // Public setter used by UI to toggle build mode; UI manager owns visuals
    public void SetBuildingMode(bool enable)
    {
        isBuildingMode = enable;
        if (buildingUIManager != null)
        {
            if (isBuildingMode)
            {
                buildingUIManager.ShowPreview();
                buildingUIManager.ToggleScrollView(true);
            }
            else
            {
                buildingUIManager.HidePreview();
                buildingUIManager.ToggleScrollView(false);
            }
        }
        else
        {
            Debug.Log("BaseBuildingManager.SetBuildingMode: buildingUIManager not assigned; visuals handled externally.");
        }

        // Notify subscribers (null-check for safety)
        try
        {
            OnBuildingModeChanged?.Invoke(isBuildingMode);
        }
        catch (Exception ex)
        {
            Debug.LogError($"Error while invoking OnBuildingModeChanged: {ex}");
        }
    }

    // Kiểm tra nếu tại vị trí đó đã có công trình (kiểm tra va chạm)
    private bool IsPositionOccupied(Vector3 position)
    {
        Collider2D[] colliders = Physics2D.OverlapCircleAll(position, 0.1f);
        foreach (Collider2D collider in colliders)
        {
            if (collider.gameObject.CompareTag("Building"))
            {
                return true;
            }
        }
        return false;
    }

    // Đồng bộ việc xây dựng công trình qua Photon
    [PunRPC]
    void RPC_RequestBuild(int buildingIndex, int cellX, int cellY, int cellZ, int actorNumber)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        var player = PhotonNetwork.CurrentRoom?.GetPlayer(actorNumber);
        if (player == null) return;
        ExecuteBuild(new Vector3Int(cellX, cellY, cellZ), buildingIndex, player);
    }

    // Đồng bộ việc phá hủy công trình qua Photon
    [PunRPC]
    void RPC_RequestDestroy(int cellX, int cellY, int cellZ, int actorNumber)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        ExecuteDestroy(new Vector3Int(cellX, cellY, cellZ));
    }

    [PunRPC]
    void RPC_RegisterObstacle(int cellX, int cellY, int cellZ, int viewID)
    {
        var cell = new Vector3Int(cellX, cellY, cellZ);
        var pv = Photon.Pun.PhotonView.Find(viewID);
        if (pv == null) return;
        // Prefer BuildingCore (new modular type)
        var core = pv.GetComponent<BuildingCore>();
        if (core != null)
        {
            core.GridPosition = cell;
            pathfindingManager.AddObstacle(cell, core);
            return;
        }

        // If no BuildingCore found, log a warning (legacy Building support removed)
        Debug.LogWarning($"BaseBuildingManager.RPC_RegisterObstacle: no BuildingCore found on viewID={viewID}. Ensure prefab uses BuildingCore.");
    }

    [PunRPC]
    void RPC_UnregisterObstacle(int cellX, int cellY, int cellZ)
    {
        var cell = new Vector3Int(cellX, cellY, cellZ);
        pathfindingManager.RemoveObstacle(cell);
    }

    // Resource syncing now centralized in Warehouse singleton

    // Note: UI-specific helpers (pointer checks, preview visuals, scroll toggles) were moved to BuildingUIManager.
}
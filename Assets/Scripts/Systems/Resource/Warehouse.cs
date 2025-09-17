using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(PhotonView))]
public class Warehouse : BaseSingletonPun<Warehouse>
{
    [Header("State")] 
    public int totalResources = 0;  // Tổng số tài nguyên trong kho

    [Header("Events")] 
    public ResourceChangedEvent warehouseChangedEvent; // Event channel to notify HUD

    private PhotonView _pv; // cache

    // Override singleton base Awake (ensure base runs first if needed)
    protected override void Awake()
    {
        base.Awake();
        _pv = PhotonView.Get(this);
        if (_pv == null)
        {
            Debug.LogError("Warehouse: PhotonView missing. Add a PhotonView component to this GameObject.");
        }
    }

    private void Start()
    {
        // Đồng bộ UI ban đầu
        warehouseChangedEvent?.Raise(totalResources);
    }

    // Thêm tài nguyên vào kho và đồng bộ qua Photon
    public void AddResourcesToWarehouse(int amount)
    {
        if (amount <= 0) return; // ignore invalid
        if (_pv == null)
        {
            Debug.LogWarning("Warehouse: No PhotonView, applying AddResources locally.");
            UpdateWarehouseResources(amount); // fallback local
            return;
        }

        // If this instance is the authoritative owner (Master), apply and broadcast
        if (_pv.IsMine)
        {
            // Use a deterministic update RPC that sets the new total, so late-joiners get the final state
            int newTotal = totalResources + amount;
            _pv.RPC("RPC_SetWarehouseTotal", RpcTarget.AllBuffered, newTotal);
        }
        else
        {
            // If not owner, forward request to owner (which should be Master)
            _pv.RPC("RequestAddResources", _pv.Owner, amount, Photon.Pun.PhotonNetwork.LocalPlayer.ActorNumber);
        }
    }

    // Trừ tài nguyên từ kho khi xây dựng công trình và đồng bộ hóa qua Photon
    public bool SpendResources(int amount)
    {
        if (amount <= 0) return true;
        if (totalResources < amount)
        {
            Debug.Log("Not enough resources in the warehouse!");
            return false;
        }

        if (_pv == null)
        {
            Debug.LogWarning("Warehouse: No PhotonView, applying SpendResources locally.");
            DeductResourcesFromWarehouse(amount);
            return true;
        }

        if (_pv.IsMine)
        {
            int newTotal = Mathf.Max(0, totalResources - amount);
            _pv.RPC("RPC_SetWarehouseTotal", RpcTarget.AllBuffered, newTotal);
        }
        else
        {
            _pv.RPC("RequestSpendResources", _pv.Owner, amount, Photon.Pun.PhotonNetwork.LocalPlayer.ActorNumber);
        }
        return true;
    }

    // RPC để thêm tài nguyên vào kho
    [PunRPC]
    void UpdateWarehouseResources(int amount)
    {
        totalResources += amount;  // Cập nhật tổng số tài nguyên trong kho
        warehouseChangedEvent?.Raise(totalResources);
    }

    // RPC để trừ tài nguyên từ kho
    [PunRPC]
    void DeductResourcesFromWarehouse(int amount)
    {
        totalResources -= amount;  // Trừ tài nguyên
        if (totalResources < 0) totalResources = 0;
        warehouseChangedEvent?.Raise(totalResources);
    }

    // Deterministic setter RPC for authoritative total (AllBuffered) to keep everyone in sync
    [PunRPC]
    void RPC_SetWarehouseTotal(int newTotal)
    {
        totalResources = newTotal;
        warehouseChangedEvent?.Raise(totalResources);
    }

    // (Optional) RPC yêu cầu chủ sở hữu xử lý nếu client không phải owner gửi
    [PunRPC]
    void RequestAddResources(int amount, int requestingActor, PhotonMessageInfo info)
    {
        // Only the authoritative owner should process requests
        if (!_pv.IsMine) return;

        int newTotal = totalResources + amount;
        // Broadcast authoritative total to all (buffered for late joiners)
        _pv.RPC("RPC_SetWarehouseTotal", RpcTarget.AllBuffered, newTotal);
    }

    [PunRPC]
    void RequestSpendResources(int amount, int requestingActor, PhotonMessageInfo info)
    {
        if (!_pv.IsMine) return;
        int newTotal = Mathf.Max(0, totalResources - amount);
        _pv.RPC("RPC_SetWarehouseTotal", RpcTarget.AllBuffered, newTotal);
    }

    // Sử dụng OnTriggerEnter2D để phát hiện khi người chơi vào gần kho
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        var playerInventory = other.GetComponent<PlayerInventory>();
        if (playerInventory == null)
        {
            Debug.LogWarning("Warehouse: Player entered trigger but no PlayerInventory found on object.");
            return;
        }
        playerInventory.TransferResourcesToWarehouse();  // Chuyển tài nguyên từ người chơi vào kho
    }
}
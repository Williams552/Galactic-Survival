using UnityEngine;
using Photon.Pun;

// Per-player inventory component. Attach to PlayerPrefab. Use PlayerInventory.GetLocal() to access
// the local player's inventory instance (via PhotonNetwork.LocalPlayer.TagObject).
public class PlayerInventory : MonoBehaviour
{
    public int resourceInInventory = 0;  // Số tài nguyên trong túi đồ của người chơi
    public ResourceChangedEvent inventoryChangedEvent;

    // Helper: return the PlayerInventory component belonging to the local player, or null.
    public static PlayerInventory GetLocal()
    {
        var localObj = Photon.Pun.PhotonNetwork.LocalPlayer?.TagObject as GameObject;
        if (localObj == null) return null;
        return localObj.GetComponent<PlayerInventory>();
    }

    public void AddResource(int amount)
    {
        resourceInInventory += amount;
        if (inventoryChangedEvent != null) inventoryChangedEvent.Raise(resourceInInventory);
    }

    public void TransferResourcesToWarehouse()
    {
        if (resourceInInventory > 0)
        {
            Debug.Log("Transfer Resources To Warehouse");
            Warehouse.Instance.AddResourcesToWarehouse(resourceInInventory);  // Thêm tài nguyên vào kho
            resourceInInventory = 0;  // Xóa tài nguyên khỏi túi đồ sau khi đã chuyển
            if (inventoryChangedEvent != null) inventoryChangedEvent.Raise(resourceInInventory);
        }
    }
}

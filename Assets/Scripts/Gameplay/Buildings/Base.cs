using UnityEngine;
using Photon.Pun;

public class Base : BuildingCore
{
    // Hook into BuildingCore's modular events (constructed / destroyed)
    void OnEnable()
    {
        OnConstructed += OnBaseConstructed;
        OnDestroyed += OnBaseDestroyed;
    }

    void OnDisable()
    {
        OnConstructed -= OnBaseConstructed;
        OnDestroyed -= OnBaseDestroyed;
    }

    // Called when the base has finished construction
    private void OnBaseConstructed(BuildingCore core)
    {
        Debug.Log($"Base '{name}' constructed at {GridPosition}.");
        // Place any base-specific initialization here (UI, ownership flags, player registration, etc.)
        // Keep this module lightweight: do not assume GameManager APIs — check for null before calling.
    }

    // Called when the base is destroyed
    private void OnBaseDestroyed(BuildingCore core)
    {
        Debug.Log($"Base '{name}' đã bị phá hủy!");

        // If we're in a networked game, only the MasterClient should trigger global game defeat
        if (PhotonNetwork.IsConnected)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                if (GameManager.Instance != null)
                {
                    Debug.Log("Base: MasterClient triggering defeat due to base destruction!");
                    GameManager.Instance.TriggerDefeat();
                }
                else
                {
                    Debug.LogWarning("Base: GameManager.Instance is null on MasterClient while handling base destruction.");
                }
            }
            else
            {
                Debug.Log("Base: Non-MasterClient observed destruction; awaiting Master defeat signal.");
            }
        }
        else
        {
            // Offline single-player: trigger defeat directly if GameManager exists
            if (GameManager.Instance != null)
            {
                Debug.Log("Base: Offline defeat trigger.");
                GameManager.Instance.TriggerDefeat();
            }
            else
            {
                Debug.LogWarning("Base: GameManager.Instance is null when attempting offline defeat trigger.");
            }
        }
    }
}

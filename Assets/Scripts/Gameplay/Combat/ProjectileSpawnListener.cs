using Photon.Pun;
using UnityEngine;

/// <summary>
/// Listens for ProjectileSpawnEvent (assignable in the Inspector) and ensures projectiles
/// are spawned by the MasterClient via PhotonNetwork.Instantiate. Non-master clients
/// send an RPC request to the MasterClient.
///
/// Designed to be wired from the ProjectileSpawnEvent's UnityEvent in the inspector
/// by selecting the listener's OnProjectileSpawnRequested method.
/// </summary>
public class ProjectileSpawnListener : MonoBehaviourPun
{
    [Header("Event (assign in Inspector)")]
    public ProjectileSpawnEvent projectileSpawnEvent;

    [Tooltip("Folder under Resources where networked projectile prefabs live (optional)")]
    public string resourcesFolder = "Projectiles/Enemy";


    private void Awake()
    {
        Debug.Log($"[ProjectileSpawnListener] Awake on '{gameObject.name}'. Event assigned={(projectileSpawnEvent!=null)} resourcesFolder='{resourcesFolder}'");
    }

    private void OnEnable()
    {
        Debug.Log($"[ProjectileSpawnListener] OnEnable on '{gameObject.name}'. Event assigned={(projectileSpawnEvent!=null)}");
        if (projectileSpawnEvent != null)
        {
            // Auto-subscribe so we don't depend on Inspector wiring
            projectileSpawnEvent.OnEvent.AddListener(OnProjectileSpawnRequested);
            projectileSpawnEvent.RegisterRuntimeListener();
            Debug.Log("[ProjectileSpawnListener] Subscribed to ProjectileSpawnEvent.OnEvent");
        }
    }

    private void OnDisable()
    {
        if (projectileSpawnEvent != null)
        {
            projectileSpawnEvent.OnEvent.RemoveListener(OnProjectileSpawnRequested);
            projectileSpawnEvent.UnregisterRuntimeListener();
            Debug.Log("[ProjectileSpawnListener] Unsubscribed from ProjectileSpawnEvent.OnEvent");
        }
    }

    // This method signature matches the Raise(...) call used by Enemy.
    // Hook this method to the ProjectileSpawnEvent via the Inspector.
    public void OnProjectileSpawnRequested(Vector3 position, GameObject prefab, Vector3 dir, Transform target)
    {
        int targetViewId = -1;
        if (target != null)
        {
            var pv = target.GetComponent<PhotonView>();
            if (pv != null) targetViewId = pv.ViewID;
        }

        string prefabName = prefab != null ? prefab.name : string.Empty;
        Debug.Log($"[ProjectileSpawnListener] Spawn requested: prefab='{prefabName}', pos={position}, targetViewId={targetViewId}, isMaster={PhotonNetwork.IsMasterClient}");

        if (PhotonNetwork.IsMasterClient)
        {
            SpawnNetworked(prefabName, position, dir, targetViewId);
        }
        else
        {
            // Request the MasterClient to spawn the projectile
            Debug.Log($"[ProjectileSpawnListener] Sending RPC_SpawnProjectile request to MasterClient for '{prefabName}'");
            photonView.RPC(nameof(RPC_SpawnProjectile), RpcTarget.MasterClient, prefabName, position, dir, targetViewId);
        }
    }

    private void SpawnNetworked(string prefabName, Vector3 position, Vector3 dir, int targetViewId)
    {
        if (string.IsNullOrEmpty(prefabName))
        {
            Debug.LogWarning("[ProjectileSpawnListener] prefabName empty; cannot spawn projectile.");
            return;
        }

        string resourcePath = string.IsNullOrEmpty(resourcesFolder) ? prefabName : $"{resourcesFolder}/{prefabName}";

        // Try to instantiate from Resources via Photon
        if (Resources.Load(resourcePath) != null)
        {
            GameObject go = PhotonNetwork.Instantiate(resourcePath, position, Quaternion.identity);
            Transform tgt = targetViewId > 0 ? PhotonView.Find(targetViewId)?.transform : null;
            var bp = go.GetComponent<BaseProjectile>() ?? go.GetComponentInChildren<BaseProjectile>(true);
            if (bp != null)
            {
                bp.SetSourceIsEnemy(true);
                bp.Init(null, null, dir, tgt);
            }
            // Fallback data passing (broadcast to reach child scripts if needed)
            go.BroadcastMessage("SetDirection", dir, SendMessageOptions.DontRequireReceiver);
            go.BroadcastMessage("SetTargetViewId", targetViewId, SendMessageOptions.DontRequireReceiver);
            go.BroadcastMessage("SetSourceIsEnemy", true, SendMessageOptions.DontRequireReceiver);
        }
        else if (Resources.Load(prefabName) != null)
        {
            // Some projects keep the prefab at Resources root
            GameObject go = PhotonNetwork.Instantiate(prefabName, position, Quaternion.identity);
            Transform tgt = targetViewId > 0 ? PhotonView.Find(targetViewId)?.transform : null;
            var bp = go.GetComponent<BaseProjectile>() ?? go.GetComponentInChildren<BaseProjectile>(true);
            if (bp != null)
            {
                bp.SetSourceIsEnemy(true);
                bp.Init(null, null, dir, tgt);
            }
            go.BroadcastMessage("SetDirection", dir, SendMessageOptions.DontRequireReceiver);
            go.BroadcastMessage("SetTargetViewId", targetViewId, SendMessageOptions.DontRequireReceiver);
            go.BroadcastMessage("SetSourceIsEnemy", true, SendMessageOptions.DontRequireReceiver);
        }
        else
        {
            Debug.LogWarning($"[ProjectileSpawnListener] Resource '{resourcePath}' not found. Cannot spawn projectile '{prefabName}'.");
        }
    }

    [PunRPC]
    private void RPC_SpawnProjectile(string prefabName, Vector3 position, Vector3 dir, int targetViewId, PhotonMessageInfo info)
    {
        // Only MasterClient should actually spawn networked projectiles
        if (!PhotonNetwork.IsMasterClient) return;
    Debug.Log($"[ProjectileSpawnListener] MasterClient received spawn RPC for '{prefabName}' from {info.Sender}");
    SpawnNetworked(prefabName, position, dir, targetViewId);
    }
}

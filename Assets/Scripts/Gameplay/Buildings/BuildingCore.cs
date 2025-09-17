using System;
using System.Collections;
using Photon.Pun;
using UnityEngine;

// Core bắt buộc: chịu trách nhiệm HP, xây dựng, phá huỷ, raise events, và sync HP qua RPC
public class BuildingCore : MonoBehaviourPun, IDamageable
{
    [Header("Data")]
    public BuildingData data; // dùng 1 ScriptableObject grouping theo module
    [SerializeField] private int currentHP; // hiển thị trong Inspector
    public int CurrentHP { get { return currentHP; } private set { currentHP = value; } }
    public bool IsConstructed { get; private set; }
    public Vector3Int GridPosition { get; set; }

    [Header("Audio")]
    public AudioClip buildFinishSFX;
    public AudioClip destroySFX;
    public AudioSource audioSource;

    // Events cho modules/UI
    public event Action<BuildingCore> OnConstructed;
    public event Action<BuildingCore> OnDestroyed;
    public event Action<int, int> OnHPChanged; // (current, max)
    public event Action<int> OnDamaged;        // current hp

    IEnumerator Start()
    {
        if (!audioSource) audioSource = GetComponent<AudioSource>();
        yield return StartCoroutine(ConstructRoutine());
    }

    IEnumerator ConstructRoutine()
    {
        // Visual: mờ trong thời gian xây dựng
        var sr = GetComponent<SpriteRenderer>();
        if (sr) sr.color = new Color(1, 1, 1, 0.5f);

        float constructTime = data != null ? data.constructionTime : 0f;
        if (constructTime > 0f)
            yield return new WaitForSeconds(constructTime);

        IsConstructed = true;
        int maxHP = data != null ? data.maxHP : 1;
        CurrentHP = Mathf.Max(1, maxHP);

        if (sr) sr.color = new Color(1, 1, 1, 1);

        // SFX
        if (buildFinishSFX)
        {
            if (AudioService.Instance) AudioService.Instance.PlaySFX(buildFinishSFX);
            else if (audioSource) audioSource.PlayOneShot(buildFinishSFX);
        }

        OnConstructed?.Invoke(this);
        OnHPChanged?.Invoke(CurrentHP, maxHP);

        // Register obstacle after construction so pathfinding knows this cell is blocked
        TryRegisterObstacle();
    }

    // Master-only mutation
    public void TakeDamage(int dmg)
    {
        if (!IsConstructed || dmg <= 0) return;
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;

        int maxHP = data != null ? data.maxHP : 1;
        CurrentHP = Mathf.Clamp(CurrentHP - dmg, 0, Mathf.Max(1, maxHP));
        OnDamaged?.Invoke(CurrentHP);
        OnHPChanged?.Invoke(CurrentHP, maxHP);

        // Sync HP tới tất cả client (buffered để late join thấy trạng thái mới nhất)
        photonView.RPC(nameof(RPC_SetHP), RpcTarget.AllBuffered, CurrentHP);

        if (CurrentHP <= 0)
            DestroySelf();
        else
            UpdateVisualByHP();
    }

    [PunRPC]
    public void RPC_SetHP(int newHP)
    {
        int maxHP = data != null ? data.maxHP : 1;
        CurrentHP = Mathf.Clamp(newHP, 0, Mathf.Max(1, maxHP));
        OnHPChanged?.Invoke(CurrentHP, maxHP);

        if (CurrentHP <= 0)
            DestroySelf();
        else
            UpdateVisualByHP();
    }

    public void RepairFull()
    {
        if (!IsConstructed) return;
        int maxHP = data != null ? data.maxHP : 1;
        CurrentHP = Mathf.Max(1, maxHP);
        OnHPChanged?.Invoke(CurrentHP, maxHP);
        UpdateVisualByHP();
    }

    public void UpgradeHP(int add)
    {
        if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;
        if (data == null) return;
        data.maxHP += add; // lưu ý: nếu không muốn mutate SO, hãy dùng runtime stats riêng
        int maxHP = data.maxHP;
        CurrentHP = Mathf.Min(CurrentHP, maxHP);
        photonView.RPC(nameof(RPC_SetHP), RpcTarget.AllBuffered, CurrentHP);
    }

    void UpdateVisualByHP()
    {
        var sr = GetComponent<SpriteRenderer>();
        int maxHP = data != null ? data.maxHP : 1;
        if (!sr || maxHP <= 0) return;
        float pct = (float)CurrentHP / Mathf.Max(1, maxHP);
        sr.color = new Color(1f, Mathf.Lerp(0.4f, 1f, pct), Mathf.Lerp(0.4f, 1f, pct));
    }

    void DestroySelf()
    {
        OnDestroyed?.Invoke(this);

        // Ensure we unregister obstacle before object is removed from scene
        TryUnregisterObstacle();

        if (destroySFX)
        {
            if (AudioService.Instance) AudioService.Instance.PlaySFX(destroySFX);
            else if (audioSource) audioSource.PlayOneShot(destroySFX);
        }

        // Network destruction
        if (!PhotonNetwork.IsConnected || photonView.IsMine)
            PhotonNetwork.Destroy(gameObject);
        else
            Destroy(gameObject);
    }

    // ----------------------- Obstacle registration helpers & RPCs -----------------------
    // Call this after construction to inform pathfinding about this building
    public void TryRegisterObstacle()
    {
        if (data == null || data.blockingLevel <= 0) return;
        var cell = GridPosition;

        if (PhotonNetwork.IsConnected)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                // Master broadcasts buffered so late joiners get it
                photonView.RPC(nameof(RPC_RegisterObstacle), RpcTarget.AllBuffered, cell.x, cell.y, cell.z, photonView.ViewID);
            }
            else
            {
                // Ask master to register on our behalf
                photonView.RPC(nameof(RPC_RequestRegisterObstacle), RpcTarget.MasterClient, cell.x, cell.y, cell.z, photonView.ViewID);
            }
        }
        else
        {
            // Offline/singleplayer: register locally
            var pm = FindObjectOfType<PathfindingManager>();
            pm?.AddObstacle(cell, this);
        }
    }

    // Call this before destruction to remove obstacle
    public void TryUnregisterObstacle()
    {
        var cell = GridPosition;
        if (PhotonNetwork.IsConnected)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC(nameof(RPC_UnregisterObstacle), RpcTarget.AllBuffered, cell.x, cell.y, cell.z, photonView.ViewID);
            }
            else
            {
                photonView.RPC(nameof(RPC_RequestUnregisterObstacle), RpcTarget.MasterClient, cell.x, cell.y, cell.z, photonView.ViewID);
            }
        }
        else
        {
            var pm = FindObjectOfType<PathfindingManager>();
            pm?.RemoveObstacle(cell);
        }
    }

    [PunRPC]
    void RPC_RegisterObstacle(int x, int y, int z, int viewID)
    {
        var cell = new Vector3Int(x, y, z);
        var pv = PhotonView.Find(viewID);
        BuildingCore core = null;
        if (pv != null) core = pv.GetComponent<BuildingCore>();
        if (core == null) core = this; // fallback to local

        var pm = FindObjectOfType<PathfindingManager>();
        if (pm != null)
        {
            pm.AddObstacle(cell, core);
        }
    }

    [PunRPC]
    void RPC_UnregisterObstacle(int x, int y, int z, int viewID)
    {
        var cell = new Vector3Int(x, y, z);
        var pm = FindObjectOfType<PathfindingManager>();
        pm?.RemoveObstacle(cell);
    }

    [PunRPC]
    void RPC_RequestRegisterObstacle(int x, int y, int z, int viewID, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        var pv = PhotonView.Find(viewID);
        if (pv == null) return;
        pv.RPC(nameof(RPC_RegisterObstacle), RpcTarget.AllBuffered, x, y, z, viewID);
    }

    [PunRPC]
    void RPC_RequestUnregisterObstacle(int x, int y, int z, int viewID, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        var pv = PhotonView.Find(viewID);
        if (pv == null)
        {
            photonView.RPC(nameof(RPC_UnregisterObstacle), RpcTarget.AllBuffered, x, y, z, viewID);
            return;
        }
        pv.RPC(nameof(RPC_UnregisterObstacle), RpcTarget.AllBuffered, x, y, z, viewID);
    }

    // ----------------------- Damage RPCs (network-safe) -----------------------
    // Some code (projectiles) will call RPC_TakeDamage on the target's PhotonView. Ensure we
    // handle it here: apply damage on MasterClient/owner side and sync HP.
    [PunRPC]
    public void RPC_TakeDamage(int damage, PhotonMessageInfo info)
    {
        // If not connected, apply immediately
        if (!PhotonNetwork.IsConnected)
        {
            TakeDamage(damage);
            return;
        }

        // If this instance is owned by the local client and MasterClient policies require owner-handling,
        // ensure MasterClient applies authoritative damage where configured. We'll route to MasterClient when
        // connected to avoid conflicting state.
        if (PhotonNetwork.IsMasterClient)
        {
            // Master applies damage directly
            TakeDamage(damage);
            return;
        }

        // If we're not master: if this PV is owned by the master or the sender is the owner, let the owner/master handle it.
        // Forward request to MasterClient for authoritative application.
        if (!PhotonNetwork.IsMasterClient)
        {
            // Only forward if this request wasn't already from MasterClient
            photonView.RPC(nameof(RPC_RequestTakeDamage), RpcTarget.MasterClient, damage, photonView.ViewID, info.Sender.ActorNumber);
        }
    }

    [PunRPC]
    void RPC_RequestTakeDamage(int damage, int targetViewID, int senderActor, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        var pv = PhotonView.Find(targetViewID);
        if (pv == null) return;

        // Master applies damage on the authoritative BuildingCore instance
        var core = pv.GetComponent<BuildingCore>();
        if (core != null)
        {
            core.TakeDamage(damage);
        }
    }
}

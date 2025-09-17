// LEGACY: This class is legacy. Prefer `BuildingCore` + modules for new development.
using System;
using UnityEngine;
using System.Collections;
using Photon.Pun;

[System.Obsolete("Building is legacy. Use BuildingCore + modules instead.")]
public class Building : MonoBehaviour, IDamageable
{
    public BuildingData buildingData; // Dữ liệu từ Scriptable Object
    protected int currentHP;            // HP hiện tại của công trình
    protected bool isConstructed = false; // Cờ để kiểm tra nếu công trình đã hoàn thành xây dựng
    public AudioClip buildingFinish;
    public AudioClip buildingDestroy;
    public AudioSource audioSource;

    private SpriteRenderer spriteRenderer;
    public bool IsDestroyed => currentHP <= 0;
    protected PhotonView photonView;

    // Sự kiện để thông báo khi công trình bị phá hủy
    public static event System.Action<Building> OnBuildingDestroyed;

    // Event fired when a building is ready (constructed/spawned)
    public static event Action<Building> OnBuildingSpawned;

    // Instance event for modules to subscribe
    public event Action<Building> OnDestroyed;

    // Event for HP changes (current, max)
    public event Action<int, int> OnHPChanged;

    public Vector3Int gridPosition { get; set; }
    void Start()
    {
    photonView = GetComponent<PhotonView>();
        if(audioSource == null)
        {
            audioSource = gameObject.GetComponent<AudioSource>();
        }
        spriteRenderer = GetComponent<SpriteRenderer>();
        StartCoroutine(BuildConstruction());
    }

    // Public getter for current HP so UI or other systems can query
    public int GetCurrentHP()
    {
        return currentHP;
    }

    // Coroutine để đếm ngược thời gian xây dựng
    IEnumerator BuildConstruction()
    {
        Debug.Log(buildingData.buildingName + " đang được xây dựng...");
        spriteRenderer.color = new Color(1f, 1f, 1f, 0.5f);

        yield return new WaitForSeconds(buildingData.constructionTime);

        Debug.Log(buildingData.buildingName + " đã hoàn thành!");
        isConstructed = true;
        currentHP = buildingData.maxHP;
        spriteRenderer.color = new Color(1f, 1f, 1f, 1f);
        // Use centralized AudioService for non-positional SFX
        if (AudioService.Instance != null)
            AudioService.Instance.PlaySFX(buildingFinish);
        else if (audioSource != null)
            audioSource.PlayOneShot(buildingFinish);

    // Notify listeners that this building has finished construction / spawned
    OnBuildingSpawned?.Invoke(this);
    // Notify HP UI or modules
    OnHPChanged?.Invoke(currentHP, buildingData.maxHP);
    }

    // Gọi phương thức TakeDamage để giảm HP khi công trình bị tấn công
    public virtual void TakeDamage(int damage)
    {
        if (!isConstructed) return; // Không thể bị tấn công khi chưa xây xong
        if (damage <= 0) return;

        // Only MasterClient mutates HP when online
        if (Photon.Pun.PhotonNetwork.IsConnected && !Photon.Pun.PhotonNetwork.IsMasterClient) return;

    currentHP -= damage;
    if (currentHP < 0) currentHP = 0;
    Debug.Log(buildingData.buildingName + " bị tấn công! HP còn lại: " + currentHP);

    // Notify local listeners immediately
    OnHPChanged?.Invoke(currentHP, buildingData.maxHP);

    // Broadcast new HP to all clients (buffered so late joiners get latest)
    photonView?.RPC("RPC_SetHP", Photon.Pun.RpcTarget.AllBuffered, currentHP);

        if (currentHP <= 0)
        {
            DestroyBuilding(); // Hủy công trình nếu HP về 0
            Debug.Log(buildingData.buildingName + " đã bị phá hủy!");
        }
        else
        {
            UpdateBuildingAppearance(); // Cập nhật hình ảnh khi bị hư hại
        }
    }

    [Photon.Pun.PunRPC]
    private void RPC_SetHP(int newHP)
    {
        currentHP = newHP;
        if (currentHP <= 0)
        {
            // Ensure destruction visual occurs if remote gets zero
            DestroyBuilding();
        }
        else
        {
            UpdateBuildingAppearance();
        }
    // Notify listeners about HP update from network
    OnHPChanged?.Invoke(currentHP, buildingData.maxHP);
    }

    // Sửa chữa công trình
    public void Repair()
    {
        if (isConstructed && currentHP < buildingData.maxHP)
        {
            currentHP = buildingData.maxHP;
            UpdateBuildingAppearance();
            Debug.Log(buildingData.buildingName + " đã được sửa chữa!");
        }
        else
        {
            Debug.Log(buildingData.buildingName + " không cần sửa chữa.");
        }
    }

    // Nâng cấp công trình
    public void Upgrade()
    {
        if (!isConstructed) return;

        buildingData.maxHP += buildingData.upgradeHPIncrease;
        currentHP = buildingData.maxHP;
        Debug.Log(buildingData.buildingName + " đã được nâng cấp!");
        UpdateBuildingAppearance();
    }

    // Phá hủy công trình khi hết máu
    private void DestroyBuilding()
    {
        Debug.Log(buildingData.buildingName + " đã bị phá hủy.");
        if (AudioService.Instance != null)
            AudioService.Instance.PlaySFX(buildingDestroy);
        else if (audioSource != null)
            audioSource.PlayOneShot(buildingDestroy);
        // Kích hoạt sự kiện thông báo công trình bị phá hủy
        OnBuildingDestroyed?.Invoke(this);
        OnDestroyed?.Invoke(this);

        // Unregister obstacle if gridPosition is set
        if (gridPosition != Vector3Int.zero)
        {
            photonView?.RPC("RPC_UnregisterObstacle", RpcTarget.AllBuffered, gridPosition.x, gridPosition.y, gridPosition.z);
        }

        Destroy(gameObject);
    }

    // Cập nhật hình ảnh dựa trên tình trạng HP
    private void UpdateBuildingAppearance()
    {
        if (!isConstructed) return;

        float hpPercentage = (float)currentHP / buildingData.maxHP;
        spriteRenderer.color = new Color(1f, hpPercentage, hpPercentage);
    }
}
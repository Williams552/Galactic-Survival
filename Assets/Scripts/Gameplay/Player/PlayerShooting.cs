using Photon.Pun;
using UnityEngine;
using System.Collections;
using UnityEngine.EventSystems;

// LEGACY: merged into PlayerController. Keep for reference. Auto-disables if PlayerController exists on the same GameObject.
public class PlayerShooting : MonoBehaviourPun, IPunObservable
{
    [SerializeField] private GameObject weaponRifle;
    [SerializeField] private Transform firePoint;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private float fireRate = 0.1f;
    private bool isInBuildingMode = false; // local flag updated via event

    private Camera mainCamera;
    private bool facingRight = true;
    private float weaponRotation;
    private Coroutine shootingCoroutine;

    private float networkedWeaponRotation;
    private float rotationLerpRate = 10f;

    private bool isPointerOverUI = false; // Biến theo dõi trạng thái con trỏ chuột trên UI

    void Start()
    {
        // Legacy guard: if new PlayerController exists, disable this script
        var controller = GetComponent("PlayerController");
        if (controller != null)
        {
            Debug.LogWarning("PlayerShooting (Legacy) is disabled because PlayerController is present.", this);
            enabled = false;
            return;
        }
        if (photonView.IsMine)
        {
            mainCamera = Camera.main;
        }
        else
        {
            Destroy(GetComponentInChildren<Camera>());
        }

        weaponRifle.SetActive(false);
    }

    void OnEnable()
    {
        BaseBuildingManager.OnBuildingModeChanged += HandleBuildingModeChanged;
    }

    void OnDisable()
    {
        BaseBuildingManager.OnBuildingModeChanged -= HandleBuildingModeChanged;
    }

    private void HandleBuildingModeChanged(bool isBuilding)
    {
        isInBuildingMode = isBuilding;
        if (isInBuildingMode)
        {
            // Immediately stop shooting when entering building mode
            StopShooting();
            isPointerOverUI = true; // prevent input in the same logic path
        }
        else
        {
            isPointerOverUI = false;
        }
    }

    void Update()
    {
        if (photonView.IsMine)
        {
            // If building mode active, don't allow shooting or rotation
            if (isInBuildingMode)
            {
                if (!isPointerOverUI)
                {
                    isPointerOverUI = true;
                    StopShooting();
                }
                return;
            }

            // Kiểm tra xem chuột có đang nằm trên UI không
            if (IsPointerOverUIElement())
            {
                if (!isPointerOverUI)
                {
                    isPointerOverUI = true;  // Đánh dấu rằng chuột đang trên UI
                    StopShooting();          // Ngừng bắn khi chuột trên UI
                }
            }
            else
            {
                if (isPointerOverUI)
                {
                    isPointerOverUI = false; // Đánh dấu rằng chuột đã rời khỏi UI
                }

                // Chỉ cho phép bắn nếu chuột không nằm trên UI
                if (Input.GetButtonDown("Fire1"))
                {
                    photonView.RPC("StartShooting", RpcTarget.All);
                }

                if (Input.GetButtonUp("Fire1"))
                {
                    photonView.RPC("StopShooting", RpcTarget.All);
                }

                RotateRifle(); // Xoay vũ khí theo hướng chuột
            }
        }
        else
        {
            weaponRotation = Mathf.Lerp(weaponRotation, networkedWeaponRotation, Time.deltaTime * rotationLerpRate);
            UpdateRotateRifle(weaponRotation);
        }
    }

    [PunRPC]
    void StartShooting()
    {
        weaponRifle.SetActive(true);

        if (shootingCoroutine == null)
        {
            shootingCoroutine = StartCoroutine(ShootContinuously());
        }
    }

    [PunRPC]
    void StopShooting()
    {
        weaponRifle.SetActive(false);

        if (shootingCoroutine != null)
        {
            StopCoroutine(shootingCoroutine);
            shootingCoroutine = null;
        }
    }

    IEnumerator ShootContinuously()
    {
        while (true)
        {
            FireBullet();
            yield return new WaitForSeconds(fireRate);
        }
    }

    void RotateRifle()
    {
        Vector3 mousePos = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        mousePos.z = 0f;

        Vector3 direction = mousePos - weaponRifle.transform.position;

        float targetWeaponRotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        weaponRotation = Mathf.LerpAngle(weaponRotation, targetWeaponRotation, Time.deltaTime * rotationLerpRate);

        UpdateRotateRifle(weaponRotation);
    }

    void UpdateRotateRifle(float _weaponRotation)
    {
        weaponRifle.transform.rotation = Quaternion.Euler(new Vector3(0, 0, _weaponRotation));

        if ((_weaponRotation > 90 || _weaponRotation < -90) && !facingRight)
        {
            weaponRifle.transform.localScale = new Vector3(-1, -1, 1);
        }
        else if (facingRight)
        {
            weaponRifle.transform.localScale = new Vector3(1, 1, 1);
        }
    }

    void FireBullet()
    {
        var proj = BulletPool.Instance.GetProjectile<StraightProjectile>(firePoint.position, firePoint.rotation);
        if (proj == null) return;
        // Use pooled projectile and let prefab's ProjectileData determine damage/speed/lifetime
        proj.Init(BulletPool.Instance, null, firePoint.right);
    }

    public void SetFacingDirection(bool isFacingRight)
    {
        facingRight = isFacingRight;
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(weaponRotation);
        }
        else
        {
            networkedWeaponRotation = (float)stream.ReceiveNext();
            UpdateRotateRifle(networkedWeaponRotation);
        }
    }

    // Kiểm tra xem con trỏ chuột có đang nằm trên một phần tử UI hay không
    private bool IsPointerOverUIElement()
    {
        return EventSystem.current.IsPointerOverGameObject();
    }
}

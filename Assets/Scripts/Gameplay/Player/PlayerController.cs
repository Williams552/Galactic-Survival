using System.Collections;
using Photon.Pun;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
[RequireComponent(typeof(PhotonView))]
public class PlayerController : MonoBehaviourPun, IPunObservable
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private Animator playerAnimator;

    [Header("Shooting")]
    [SerializeField] private GameObject weaponRifle;
    [SerializeField] private Transform firePoint;
    [SerializeField] private Animator weaponAnimator;
    [SerializeField] private float fireRate = 0.1f;

    private Vector2 movement;
    private bool isMoving;
    private bool isShooting;
    private bool isPointerOverUI;
    private bool isInBuildingMode;

    private Camera mainCamera;
    private bool facingRight = true;

    // Movement interpolation
    private Vector2 networkedPosition;
    private Vector2 networkedVelocity;
    private float lerpRate = 10f;

    // Weapon rotation interpolation
    private float weaponRotation;
    private float networkedWeaponRotation;
    private float rotationLerpRate = 10f;
    private Coroutine shootingCoroutine;
    private bool readyToSendSync = false;
    [Header("Debug")]
    [SerializeField] private bool debugRemoteVisibility = true; // temporary diagnostic for remote players

    [field: SerializeField]
    public bool isMovingAndShoot { get; private set; }

    private void Awake()
    {
        // If this GameObject still has legacy components, disable them to avoid double control
        var legacyMove = GetComponent<PlayerMovement>();
        if (legacyMove)
        {
            legacyMove.enabled = false;
            Debug.LogWarning("PlayerMovement (Legacy) disabled: PlayerController is present.", this);
        }
        var legacyShoot = GetComponent<PlayerShooting>();
        if (legacyShoot)
        {
            legacyShoot.enabled = false;
            Debug.LogWarning("PlayerShooting (Legacy) disabled: PlayerController is present.", this);
        }

        // Log basic PV info; ObservedComponents are configured on the prefab (no runtime mutation to keep order stable)
        var pv = GetComponent<PhotonView>();
        if (pv != null)
        {
            if (pv.ViewID == 0)
            {
                Debug.Log("PlayerController: PhotonView.ViewID == 0 (prefab not yet instantiated).", this);
            }
            else
            {
                Debug.Log($"PlayerController: PhotonView ready. ViewID={pv.ViewID}, Owner={(pv.Owner != null ? pv.Owner.NickName : "null")}, IsMine={pv.IsMine}", this);
            }
        }
    }

    private void OnDestroy()
    {
        // Stop any shooting coroutine & remove RPCs for this view to avoid leftover RPC warnings
        try
        {
            if (shootingCoroutine != null)
            {
                StopCoroutine(shootingCoroutine);
                shootingCoroutine = null;
            }

            var pv = GetComponent<PhotonView>();
            if (pv != null)
            {
                try
                {
                    if (pv.IsMine)
                    {
                        PhotonNetwork.RemoveRPCs(pv);
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"PlayerController: RemoveRPCs failed: {ex.Message}");
                }
            }
        }
        catch { }
    }

    private void OnEnable()
    {
        BaseBuildingManager.OnBuildingModeChanged += HandleBuildingModeChanged;
    }

    private void OnDisable()
    {
        BaseBuildingManager.OnBuildingModeChanged -= HandleBuildingModeChanged;
    }

    private void Start()
    {
        if (photonView.IsMine)
        {
            mainCamera = Camera.main;
            var cameraFollow = mainCamera ? mainCamera.GetComponent<CameraFollow>() : null;
            if (cameraFollow)
            {
                cameraFollow.SetTarget(transform);
            }
            // small delay before owner sends sync RPCs to avoid racing with remote instantiate
            StartCoroutine(EnableSyncSenderAfterDelay(0.25f));
        }
        else
        {
            // For remote players: remove only the Camera component (not the whole GameObject),
            // to avoid deleting visuals if the camera shares a GameObject with renderers.
            var extraCam = GetComponentInChildren<Camera>(true);
            if (extraCam)
            {
                Destroy(extraCam);
            }

            if (debugRemoteVisibility)
            {
                // Log immediately and once more after a short delay to catch late activations
                DumpRemoteVisibility("Start");
                StartCoroutine(LogRemoteVisibilityAfterDelay(0.3f));
            }
        }

        if (weaponRifle)
        {
            weaponRifle.SetActive(false);
        }
    }

    private void HandleBuildingModeChanged(bool isBuilding)
    {
        isInBuildingMode = isBuilding;

        // Clear the pointer-over-UI flag when exiting build mode so input gating resets.
        if (!isInBuildingMode)
        {
            isPointerOverUI = false;
        }
    }

    private void Update()
    {
        if (!photonView.IsMine)
        {
            // Remote: lerp rotation; position/velocity lerped in FixedUpdate
            weaponRotation = Mathf.Lerp(weaponRotation, networkedWeaponRotation, Time.deltaTime * rotationLerpRate);
            UpdateRotateRifle(weaponRotation);
            return;
        }

        // Local input gate
        if (!readyToSendSync)
        {
            // small grace period after spawn to avoid racing other clients' instantiation
            return;
        }

        // We do not auto-stop shooting just because building mode is enabled.
        // Shooting will be blocked only when the pointer is over UI (checked below).

        bool pointerCurrentlyOverUI = IsPointerOverUIElement();

        // If build mode is active and the cursor is over UI, block actions and zero movement
        if (isInBuildingMode && pointerCurrentlyOverUI)
        {
            if (!isPointerOverUI)
            {
                isPointerOverUI = true;
            }

            // Stop any shooting and clear movement to avoid stale input carrying over
            StopShootingRPC();
            movement = Vector2.zero;
            isMoving = false;
            if (playerAnimator)
            {
                playerAnimator.SetFloat("MoveX", 0f);
                playerAnimator.SetFloat("MoveY", 0f);
                playerAnimator.SetFloat("Speed", 0f);
            }
        }
        else
        {
            // Normal input path: clear the UI-flag when leaving the blocked state
            if (isPointerOverUI)
            {
                isPointerOverUI = false;
            }

            HandleMovementInput();
            HandleShootingInput();
            RotateRifleTowardsMouse();
        }

        HandleFlip();
        UpdateMovementAndShootingState();

        // Periodic hard sync removed: OnPhotonSerializeView already handles continuous sync.
        // Explicit RPC syncs can race with remote instantiation and cause warnings.
    }

    private IEnumerator EnableSyncSenderAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        readyToSendSync = true;
    }

    private void FixedUpdate()
    {
        if (!photonView.IsMine)
        {
            rb.position = Vector2.Lerp(rb.position, networkedPosition, Time.fixedDeltaTime * lerpRate);
            rb.velocity = Vector2.Lerp(rb.velocity, networkedVelocity, Time.fixedDeltaTime * lerpRate);
        }
        else
        {
            rb.MovePosition(rb.position + movement * moveSpeed * Time.fixedDeltaTime);
        }
    }

    private IEnumerator LogRemoteVisibilityAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        DumpRemoteVisibility($"+{delay:0.00}s");
    }

    private void DumpRemoteVisibility(string label)
    {
        if (photonView == null || photonView.IsMine) return;
        string owner = photonView.Owner != null ? $"{photonView.Owner.NickName}(#{photonView.OwnerActorNr})" : "null";
        Debug.Log($"[PlayerController][RemoteDiag] ViewID={photonView.ViewID} Owner={owner} Label={label} GO={gameObject.name}", this);

        // Renderers
        var renderers = GetComponentsInChildren<Renderer>(true);
        foreach (var r in renderers)
        {
            var go = r.gameObject;
            string path = GetTransformPath(go.transform);
            string layerName = LayerMask.LayerToName(go.layer);
            string extra = string.Empty;
            var sr = r as SpriteRenderer;
            if (sr != null)
            {
                extra = $", sortingLayer={sr.sortingLayerName}, order={sr.sortingOrder}";
            }
            Debug.Log($"[PlayerController][RemoteDiag][Renderer] active={go.activeInHierarchy} enabled={r.enabled} layer={go.layer}({layerName}) path={path}{extra}");
        }

        // 2D Colliders
        var colliders2D = GetComponentsInChildren<Collider2D>(true);
        foreach (var c in colliders2D)
        {
            var go = c.gameObject;
            string path = GetTransformPath(go.transform);
            string layerName = LayerMask.LayerToName(go.layer);
            Debug.Log($"[PlayerController][RemoteDiag][Collider2D] active={go.activeInHierarchy} enabled={c.enabled} isTrigger={c.isTrigger} layer={go.layer}({layerName}) path={path}");
        }
    }

    private string GetTransformPath(Transform t)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        while (t != null)
        {
            if (sb.Length == 0) sb.Insert(0, t.name);
            else sb.Insert(0, t.name + "/");
            if (t.parent == null || t.parent == t) break;
            t = t.parent;
        }
        return sb.ToString();
    }

    private void HandleMovementInput()
    {
        movement.x = Input.GetAxisRaw("Horizontal");
        movement.y = Input.GetAxisRaw("Vertical");

        isMoving = movement.sqrMagnitude > 0;
        if (playerAnimator)
        {
            playerAnimator.SetFloat("MoveX", movement.x);
            playerAnimator.SetFloat("MoveY", movement.y);
            playerAnimator.SetFloat("Speed", movement.sqrMagnitude);
        }
    }

    private void HandleShootingInput()
    {
        if (Input.GetButtonDown("Fire1"))
        {
            // invoke locally; remote clients will reflect via state serialization
            StartShooting();
        }
        if (Input.GetButtonUp("Fire1"))
        {
            StopShootingRPC();
        }
    }

    private void HandleFlip()
    {
        if (isMoving && !isShooting)
        {
            if (movement.x > 0 && !facingRight) Flip(true);
            else if (movement.x < 0 && facingRight) Flip(false);
        }
        else
        {
            if (!mainCamera) return;
            Vector3 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
            Vector3 lookDir = mousePosition - transform.position;
            if (lookDir.x > 0 && !facingRight) Flip(true);
            else if (lookDir.x < 0 && facingRight) Flip(false);
        }
    }

    private void Flip(bool faceRight)
    {
        facingRight = faceRight;
        transform.localScale = faceRight ? new Vector3(-1, 1, 1) : new Vector3(1, 1, 1);
        // weapon scale mirrors body orientation 
        UpdateRotateRifle(weaponRotation);
    }

    private void UpdateMovementAndShootingState()
    {
        // Update combined state and sync animators
        isMovingAndShoot = isMoving && isShooting;
        if (playerAnimator)
        {
            playerAnimator.SetBool("IsMovingAndShooting", isMovingAndShoot);
        }
        if (weaponAnimator)
        {
            weaponAnimator.SetBool("IsMovingAndShooting", isMovingAndShoot);
        }
    }

    private void RotateRifleTowardsMouse()
    {
        if (!mainCamera || !weaponRifle) return;

        Vector3 mousePos = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        mousePos.z = 0f;
        Vector3 direction = mousePos - weaponRifle.transform.position;
        float targetWeaponRotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        weaponRotation = Mathf.LerpAngle(weaponRotation, targetWeaponRotation, Time.deltaTime * rotationLerpRate);
        UpdateRotateRifle(weaponRotation);
    }

    private void UpdateRotateRifle(float rot)
    {
        if (!weaponRifle) return;
        weaponRifle.transform.rotation = Quaternion.Euler(0, 0, rot);
        if ((rot > 90 || rot < -90) && !facingRight)
            weaponRifle.transform.localScale = new Vector3(-1, -1, 1);
        else if (facingRight)
            weaponRifle.transform.localScale = new Vector3(1, 1, 1);
    }

    private void StartShooting()
    {
        if (!weaponRifle) return;
        SetShootingState(true);
    }

    private void StopShooting()
    {
        StopShootingRPC();
    }

    private void StopShootingRPC()
    {
        SetShootingState(false);
    }

    private void SetShootingState(bool newState)
    {
        if (isShooting == newState) return;
        isShooting = newState;
        if (weaponRifle) weaponRifle.SetActive(isShooting);
        if (isShooting)
        {
            if (shootingCoroutine == null)
            {
                shootingCoroutine = StartCoroutine(ShootContinuously());
            }
        }
        else
        {
            if (shootingCoroutine != null)
            {
                StopCoroutine(shootingCoroutine);
                shootingCoroutine = null;
            }
        }
    }

    private IEnumerator ShootContinuously()
    {
        while (true)
        {
            FireBullet();
            yield return new WaitForSeconds(fireRate);
        }
    }

    private void FireBullet()
    {
        var proj = BulletPool.Instance.GetProjectile<StraightProjectile>(firePoint.position, firePoint.rotation);
        if (proj == null) return;
        proj.Init(BulletPool.Instance, null, firePoint.right);
    }

    // Serialization
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(rb.position);
            stream.SendNext(rb.velocity);
            stream.SendNext(facingRight);
            stream.SendNext(weaponRotation);
            stream.SendNext(isShooting);
        }
        else
        {
            networkedPosition = (Vector2)stream.ReceiveNext();
            networkedVelocity = (Vector2)stream.ReceiveNext();
            bool flip = (bool)stream.ReceiveNext();
            if (facingRight != flip) Flip(flip);
            networkedWeaponRotation = (float)stream.ReceiveNext();
            UpdateRotateRifle(networkedWeaponRotation);
            bool netShooting = (bool)stream.ReceiveNext();
            // reflect remote shooting state
            SetShootingState(netShooting);
        }
    }

    private void SyncPosition(Vector2 pos, Vector2 vel, bool flip)
    {
        rb.position = pos;
        rb.velocity = vel;
        if (facingRight != flip) Flip(flip);
    }

    // public void RequestSync()
    // {
    //     // Removed: rely on OnPhotonSerializeView for continuous sync. Using RPC here can cause
    //     // 'PhotonView does not exist' warnings if receivers haven't instantiated the view yet.
    // }

    private bool IsPointerOverUIElement()
    {
        return EventSystem.current && EventSystem.current.IsPointerOverGameObject();
    }
}

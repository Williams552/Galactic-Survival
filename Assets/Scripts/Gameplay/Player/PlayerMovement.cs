using UnityEngine;
using Photon.Pun;
using UnityEngine.EventSystems;

// LEGACY: merged into PlayerController. Keep for reference. Auto-disables if PlayerController exists on the same GameObject.
public class PlayerMovement : MonoBehaviourPun, IPunObservable
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private Animator playerAnimator;
    [SerializeField] private Animator weaponAnimator;
    [SerializeField] private PlayerShooting playerShooting; // Used to update facing direction
    private Vector2 movement;
    private bool isMoving;
    private bool isShooting;
    private Camera mainCamera; // To track the mouse position in the world
    private bool facingRight = true; // To track the character's facing direction

    // Interpolation variables
    private Vector2 networkedPosition;
    private Vector2 networkedVelocity;
    private float lerpRate = 10f;

    [field: SerializeField]
    public bool isMovingAndShoot { get; private set; }

    private bool isPointerOverUI = false; // Trạng thái con trỏ chuột có đang ở trên UI hay không

    void Start()
    {
        // Legacy guard: if new PlayerController exists, disable this script
        var controller = GetComponent("PlayerController");
        if (controller != null)
        {
            Debug.LogWarning("PlayerMovement (Legacy) is disabled because PlayerController is present.", this);
            enabled = false;
            return;
        }
        if (photonView.IsMine)
        {
            mainCamera = Camera.main; // Assign the main camera to follow the player
            CameraFollow cameraFollow = mainCamera.GetComponent<CameraFollow>(); // Get CameraFollow script
            if (cameraFollow != null)
            {
                cameraFollow.SetTarget(transform); // Set camera to follow this player
            }
        }
        else
        {
            Destroy(GetComponentInChildren<Camera>()); // Destroy extra camera if it's not local player
        }
    }

    void Update()
    {
        if (!photonView.IsMine) return; // Only control the local player

        // Kiểm tra trạng thái con trỏ chuột có nằm trên UI không
        if (IsPointerOverUIElement())
        {
            if (!isPointerOverUI)
            {
                isPointerOverUI = true;  // Đánh dấu rằng chuột đang ở trên UI
                StopShooting();          // Ngừng bắn khi chuột ở UI
            }
        }
        else
        {
            if (isPointerOverUI)
            {
                isPointerOverUI = false; // Đánh dấu rằng chuột đã rời khỏi UI
            }

            // Chỉ cho phép bắn khi con trỏ chuột không nằm trên UI
            HandleMovement();
            HandleShooting();
        }

        // Handle flipping the character
        HandleFlip();

        // Update the state of movement and shooting
        UpdateMovementAndShootingState();

        // Periodic sync to prevent desync
        if (Time.time % 5f < Time.deltaTime) // Every 5 seconds
        {
            RequestSync();
        }
    }

    void FixedUpdate()
    {
        if (!photonView.IsMine)
        {
            // Interpolate position and velocity for remote players
            rb.position = Vector2.Lerp(rb.position, networkedPosition, Time.fixedDeltaTime * lerpRate);
            rb.velocity = Vector2.Lerp(rb.velocity, networkedVelocity, Time.fixedDeltaTime * lerpRate);
        }
        else
        {
            // Move the local player based on input
            rb.MovePosition(rb.position + movement * moveSpeed * Time.fixedDeltaTime);
        }
    }

    void HandleMovement()
    {
        // Get movement input from keyboard
        movement.x = Input.GetAxisRaw("Horizontal");
        movement.y = Input.GetAxisRaw("Vertical");

        UpdateAnimation();
    }

    void HandleShooting()
    {
        if (Input.GetButtonDown("Fire1"))
        {
            isShooting = true;
        }

        if (Input.GetButtonUp("Fire1"))
        {
            StopShooting();
        }
    }

    void StopShooting()
    {
        isShooting = false;
    }

    void UpdateAnimation()
    {
        isMoving = movement.sqrMagnitude > 0;

        playerAnimator.SetFloat("MoveX", movement.x);
        playerAnimator.SetFloat("MoveY", movement.y);
        playerAnimator.SetFloat("Speed", movement.sqrMagnitude);
    }

    public void UpdateMovementAndShootingState()
    {
        // Update the state if the player is moving and shooting
        isMovingAndShoot = isMoving && isShooting;
        playerAnimator.SetBool("IsMovingAndShooting", isMovingAndShoot);
        weaponAnimator.SetBool("IsMovingAndShooting", isMovingAndShoot);
    }

    void HandleFlip()
    {
        if (isMoving && !isShooting)
        {
            // Flip character based on movement direction
            if (movement.x > 0 && !facingRight)
            {
                Flip(true); // Face right
            }
            else if (movement.x < 0 && facingRight)
            {
                Flip(false); // Face left
            }
        }
        else
        {
            // Flip character based on mouse position
            Vector3 mousePosition = mainCamera.ScreenToWorldPoint(Input.mousePosition);
            Vector3 lookDir = mousePosition - transform.position;

            // Flip the character based on the mouse's X position
            if (lookDir.x > 0 && !facingRight)
            {
                Flip(true); // Face right
            }
            else if (lookDir.x < 0 && facingRight)
            {
                Flip(false); // Face left
            }
        }
    }

    void Flip(bool faceRight)
    {
        facingRight = faceRight;

        // Flip the character by changing the local scale
        if (faceRight)
        {
            transform.localScale = new Vector3(-1, 1, 1);
        }
        else
        {
            transform.localScale = new Vector3(1, 1, 1);
        }

        // Notify PlayerShooting of the new facing direction
        playerShooting.SetFacingDirection(facingRight);
    }

    // Synchronize position and state over the network
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // Send data to other players
            stream.SendNext(rb.position);    // Send position
            stream.SendNext(rb.velocity);    // Send velocity
            stream.SendNext(facingRight);    // Send facing direction
        }
        else
        {
            // Receive data from other players
            networkedPosition = (Vector2)stream.ReceiveNext(); // Receive position
            networkedVelocity = (Vector2)stream.ReceiveNext(); // Receive velocity
            bool receivedFlip = (bool)stream.ReceiveNext();    // Receive facing direction

            // If necessary, update the flip direction of the character
            if (facingRight != receivedFlip)
            {
                Flip(receivedFlip);
            }
        }
    }

    // RPC to force sync position if desync detected
    [PunRPC]
    void SyncPosition(Vector2 pos, Vector2 vel, bool flip)
    {
        rb.position = pos;
        rb.velocity = vel;
        if (facingRight != flip)
        {
            Flip(flip);
        }
    }

    // Call this periodically or on demand to sync
    public void RequestSync()
    {
        if (photonView.IsMine)
        {
            photonView.RPC("SyncPosition", RpcTarget.Others, rb.position, rb.velocity, facingRight);
        }
    }

    // Kiểm tra xem con trỏ chuột có đang nằm trên một phần tử UI hay không
    private bool IsPointerOverUIElement()
    {
        return EventSystem.current.IsPointerOverGameObject();
    }
}

using Photon.Realtime;
using Photon.Pun;
using System.Collections.Generic;
using UnityEngine;

public class Enemy : MonoBehaviourPun, IDamageable, IPunObservable
{
    public EnemyData enemyData;
    public List<Vector3> path;
    public int currentWaypointIndex;
    public PathfindingManager pathfindingManager;
    public SpawnPoint spawnPoint; // Reference để báo cáo khi chết/đến base
    public Rigidbody2D rb;
    public int currentHP;
    public bool attackingBuilding = false;
    public GameObject projectilePrefab;
    public float lastAttackTime;
    public float waypointSwitchThreshold = 0.5f;

    [Header("Optional Event Channels - Leave null for fallback")]
    [SerializeField] private BaseDamageEvent baseDamageEvent;
    [SerializeField] private ProjectileSpawnEvent projectileSpawnEvent;
    [SerializeField] private AudioEvent audioEvent;
    [Header("Smoothing")]
    public float moveSmoothing = 0.15f; // 0..1 lerp factor for velocity smoothing (higher = snappier)
    public float rotationSpeed = 720f; // degrees per second for smooth turning
    public BuildingCore currentAttackTarget;
    public AudioClip attackSound; // Âm thanh tấn công
    public AudioSource audioSource; // AudioSource để phát âm thanh
    public Transform player;
    public bool followingPlayer = false;
    public bool attackingPlayer = false;
    public LayerMask environmentLayer;
    public LayerMask buildingLayer;
    [Header("Detection")]
    [SerializeField] private LayerMask playerDetectionLayer; // Layer để quét player; để trống sẽ quét tất cả rồi lọc theo Tag
    [SerializeField] private bool debugDetection = false;

    private void Start()
    {
        InitializeLayers();
        InitializePathfinding();
        InitializeEnemyData();
        InitializeAudio();
        InitializeProjectile();
    }

    private void FixedUpdate()
    {
        if (!IsValidForUpdate()) return;

        // Only MasterClient controls AI logic
        if (!PhotonNetwork.IsMasterClient) return;

        DetectAndChasePlayer();

        // Priority system: Player > Buildings > Path
        if (followingPlayer)
        {
            HandlePlayerPriority();
        }
        else
        {
            HandleBuildingOrPathPriority();
        }

        // Final rotation update
        RotateBasedOnState();
    }

    private void InitializeLayers()
    {
        // Gán mặc định nếu chưa set trong Inspector
        if (environmentLayer == 0) environmentLayer = LayerMask.GetMask("Environment");
        if (buildingLayer == 0) buildingLayer = LayerMask.GetMask("Building");
    }

    private void InitializePathfinding()
    {
        // Ensure pathfindingManager is assigned (fallback to FindObjectOfType if not set by SpawnPoint)
        if (pathfindingManager == null)
        {
            pathfindingManager = FindObjectOfType<PathfindingManager>();
            if (pathfindingManager == null)
            {
                Debug.LogError($"[Enemy] pathfindingManager is null and not found in scene for '{gameObject.name}'. Enemy will not move.");
                return;
            }
        }

        path = pathfindingManager.GetPath();
        currentWaypointIndex = 0;
        pathfindingManager.OnPathUpdated += UpdatePath;
    }

    private void InitializeEnemyData()
    {
        // Guard against missing EnemyData (can happen if prefab lost reference or Resources not included in build)
        if (enemyData == null)
        {
            // Try to auto-load a matching EnemyData by name from Resources/Enemies
            var guessName = gameObject.name.Replace("(Clone)", "").Trim();
            var loaded = Resources.Load<EnemyData>($"Enemies/{guessName}");
            if (loaded != null)
            {
                enemyData = loaded;
                Debug.LogWarning($"[Enemy] Auto-loaded EnemyData '{loaded.name}' for '{gameObject.name}'. Consider assigning in prefab to avoid runtime lookup.");
            }
            else
            {
                Debug.LogError($"[Enemy] EnemyData is null and auto-load failed for '{gameObject.name}'. Enemy will not function correctly.");
                return;
            }
        }

        currentHP = enemyData.maxHP;
    }

    private void InitializeAudio()
    {
        if (!audioSource)
        {
            audioSource = gameObject.GetComponent<AudioSource>();
        }
    }

    private void InitializeProjectile()
    {
        // If projectilePrefab not assigned on the Enemy prefab, attempt to auto-load
        if (projectilePrefab == null)
        {
            projectilePrefab = LoadDefaultProjectilePrefab();
            if (projectilePrefab == null)
            {
                Debug.LogWarning($"[Enemy] No projectilePrefab assigned and auto-load failed for enemy '{gameObject.name}'.");
            }
            else
            {
                Debug.Log($"[Enemy] Auto-loaded projectile prefab '{projectilePrefab.name}' for enemy '{gameObject.name}'.");
            }
        }
        else
        {
            Debug.Log($"[Enemy] Using assigned projectile prefab '{projectilePrefab.name}' for enemy '{gameObject.name}'.");
        }
    }

    private GameObject LoadDefaultProjectilePrefab()
    {
        // Common lookup paths under Resources/Projectiles/Enemy (then fallback to global Projectiles)
        string[] candidates;

        string enemyDataName = enemyData != null && !string.IsNullOrEmpty(enemyData.enemyName) ? enemyData.enemyName : null;
        string enemyDataProjectileName = enemyData != null && !string.IsNullOrEmpty(enemyData.projectilePrefabName) ? enemyData.projectilePrefabName : null;
        string goName = gameObject != null ? gameObject.name : null;

        // If a dedicated projectile name is set on the EnemyData, try it first under Projectiles/Enemy
        if (!string.IsNullOrEmpty(enemyDataProjectileName))
        {
            candidates = new string[] {
                $"Projectiles/Enemy/{enemyDataProjectileName}",
                $"Projectiles/Enemy/{enemyDataProjectileName}Projectile",
                $"Projectiles/Enemy/{enemyDataProjectileName} Projectile"
            };
        }
        else if (!string.IsNullOrEmpty(enemyDataName))
        {
            candidates = new string[] {
                $"Projectiles/Enemy/{enemyDataName}Projectile",
                $"Projectiles/Enemy/{enemyDataName}",
                $"Projectiles/Enemy/{enemyDataName} Projectile",
                $"Projectiles/Enemy/{enemyDataName.ToLower()}Projectile",
                $"Projectiles/Enemy/{enemyDataName.ToLower()}"
            };
        }
        else if (!string.IsNullOrEmpty(goName))
        {
            candidates = new string[] {
                $"Projectiles/Enemy/{goName}Projectile",
                $"Projectiles/Enemy/{goName}",
                $"Projectiles/Enemy/{goName} Projectile",
                $"Projectiles/Enemy/{goName.ToLower()}Projectile",
                $"Projectiles/Enemy/{goName.ToLower()}"
            };
        }
        else
        {
            return null;
        }

        foreach (var path in candidates)
        {
            var loaded = Resources.Load<GameObject>(path);
            if (loaded != null)
            {
                return loaded;
            }
        }

        // Fallback: try Projectiles/Enemy variants explicitly, then global names
        if (!string.IsNullOrEmpty(enemyDataName))
        {
            var l = Resources.Load<GameObject>($"Projectiles/Enemy/{enemyDataName}Projectile");
            if (l != null) return l;
            l = Resources.Load<GameObject>($"Projectiles/Enemy/{enemyDataName}");
            if (l != null) return l;
        }
        if (!string.IsNullOrEmpty(goName))
        {
            var l = Resources.Load<GameObject>($"Projectiles/Enemy/{goName}Projectile");
            if (l != null) return l;
            l = Resources.Load<GameObject>($"Projectiles/Enemy/{goName}");
            if (l != null) return l;
        }

        // Finally try global names without folder
        if (!string.IsNullOrEmpty(enemyDataName))
        {
            var l = Resources.Load<GameObject>($"{enemyDataName}Projectile");
            if (l != null) return l;
            l = Resources.Load<GameObject>($"{enemyDataName}");
            if (l != null) return l;
        }
        if (!string.IsNullOrEmpty(goName))
        {
            var l = Resources.Load<GameObject>($"{goName}Projectile");
            if (l != null) return l;
            l = Resources.Load<GameObject>($"{goName}");
            if (l != null) return l;
        }

        return null;
    }

    private bool IsValidForUpdate()
    {
        return path != null && currentWaypointIndex < path.Count;
    }

    private void HandlePlayerPriority()
    {
        // If currently attacking player, don't chase; only attack
        if (attackingPlayer)
        {
            CheckPlayerInAttackRange();
        }
        else
        {
            // Chase while not yet in attack range
            MoveTowardsTargetPosition(player.position);
            CheckPlayerInAttackRange();
        }
        // Don't check buildings when chasing/attacking player - player has priority
    }

    private void HandleBuildingOrPathPriority()
    {
        // Only check buildings when not chasing player
        CheckNearbyBuildings();

        // If we have a building target, handle movement and attack logic like player
        if (currentAttackTarget != null)
        {
            float distToBuilding = Vector3.Distance(transform.position, currentAttackTarget.transform.position);
            bool hasLOS = HasClearLineOfSight(currentAttackTarget.transform);

            if (distToBuilding <= enemyData.atkRange && hasLOS)
            {
                // In attack range: stop moving and attack if cooldown ready
                attackingBuilding = true;
                if (Time.time - lastAttackTime >= enemyData.attackCooldown)
                {
                    ShootProjectile(currentAttackTarget.gameObject);
                    lastAttackTime = Time.time;
                }
            }
            else
            {
                // Not in range: move towards building
                attackingBuilding = false;
                MoveTowardsTargetPosition(currentAttackTarget.transform.position);
            }
        }
        else
        {
            // No building target: follow path as before
            RotateBasedOnState();
            MoveAlongPath();
            CheckNextWaypoint();
        }
    }
    private void DetectAndChasePlayer()
    {
        // Use OverlapCircleAll to find all objects within detection range
        Collider2D[] hits = (playerDetectionLayer.value != 0)
            ? Physics2D.OverlapCircleAll(transform.position, enemyData.detectionRange, playerDetectionLayer)
            : Physics2D.OverlapCircleAll(transform.position, enemyData.detectionRange);

        if (debugDetection)
        {
            Debug.Log($"[Enemy] DetectAndChasePlayer: hits={hits.Length}, range={enemyData.detectionRange}");
        }

        // Check if any of the colliders are the player
        foreach (Collider2D hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                if (!HasClearLineOfSight(hit.transform))
                {
                    if (debugDetection) Debug.Log("[Enemy] LOS blocked -> skip target");
                    continue;
                }

                player = hit.transform;

                // Start following the player and use smoothed movement toward the player's current position
                followingPlayer = true;
                // Reset attacking flag; will be set in CheckPlayerInAttackRange when within atkRange
                attackingPlayer = false;
                // Clear any building attack state when prioritizing player
                attackingBuilding = false;
                currentAttackTarget = null;

                // If player already within attack range, set attackingPlayer so enemy will stop moving and attack
                float dist = Vector3.Distance(transform.position, player.position);
                if (dist <= enemyData.atkRange)
                {
                    attackingPlayer = true;
                    if (debugDetection) Debug.Log("[Enemy] Player detected within atkRange -> attackingPlayer = true");
                }
                else
                {
                    MoveTowardsTargetPosition(player.position);
                    if (debugDetection) Debug.Log("[Enemy] Player detected -> followingPlayer = true (chasing)");
                }


                return; // Stop searching once we've found the player
            }
            else if (debugDetection)
            {
                Debug.Log($"[Enemy] Hit collider '{hit.name}' but tag != 'Player' (tag='{hit.tag}')");
            }
        }

        // If no player is detected within range and was previously following, return to the main path
        if (followingPlayer)
        {
            followingPlayer = false;
            player = null;
            UpdatePath(pathfindingManager.GetPath());
            if (debugDetection) Debug.Log("[Enemy] Lost player -> resume path");
        }
    }

    private void CheckPlayerInAttackRange()
    {
        if (player == null) return;
        if (!HasClearLineOfSight(player)) return;

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);

        // Check if the player is within attack range and attack cooldown is ready
        if (distanceToPlayer <= enemyData.atkRange)
        {
            // Enter attack state
            attackingPlayer = true;
            // Only fire when cooldown ready
            if (Time.time - lastAttackTime >= enemyData.attackCooldown)
            {
                ShootProjectile(player.gameObject);
                lastAttackTime = Time.time;
            }
        }
        else
        {
            // Player moved out of atk range — resume chasing
            attackingPlayer = false;
        }
    }

    private void UpdatePath(List<Vector3> newPath)
    {
        int closestWaypointIndex = FindClosestWaypointIndex(newPath);
        Vector3 closestWaypoint = newPath[closestWaypointIndex];

        List<Vector3> subPath = pathfindingManager.FindPath(transform.position, closestWaypoint);

        path = new List<Vector3>(subPath);
        path.AddRange(newPath.GetRange(closestWaypointIndex, newPath.Count - closestWaypointIndex));
        currentWaypointIndex = 0;
        attackingBuilding = false;
    }

    private int FindClosestWaypointIndex(List<Vector3> newPath)
    {
        int closestIndex = 0;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < newPath.Count; i++)
        {
            float distance = Vector3.Distance(transform.position, newPath[i]);
            if (distance < closestDistance)
            {
                closestIndex = i;
                closestDistance = distance;
            }
        }
        return closestIndex;
    }

    private void MoveAlongPath()
    {
        // Don't move along path if actively chasing player
        if (followingPlayer && player != null)
        {
            // Player movement is handled in DetectAndChasePlayer
            return;
        }

        // Safety guards: ensure path exists and index is valid
        if (path == null || path.Count == 0)
            return;

        if (currentWaypointIndex < 0)
            currentWaypointIndex = 0;

        if (currentWaypointIndex >= path.Count)
        {
            // Clamp to last valid waypoint to avoid exceptions
            currentWaypointIndex = path.Count - 1;
        }

        Vector3 targetPosition = path[currentWaypointIndex];
        MoveTowardsTargetPosition(targetPosition);
    }

    private void RotateBasedOnState()
    {
        // Priority: Player > Buildings > Path
        if (followingPlayer && player != null)
        {
            // When chasing player, always face player
            RotateTowardsTarget(player.position);
        }
        else if (attackingBuilding && currentAttackTarget != null)
        {
            // When attacking building (and not chasing player)
            RotateTowardsTarget(currentAttackTarget.transform.position);
        }
        else
        {
            // Default: face movement direction
            RotateTowardsPath();
        }
    }

    private void RotateTowardsPath()
    {
        // Safety guards: avoid invalid path/index access
        if (path == null || path.Count == 0)
            return;

        if (currentWaypointIndex < 0) currentWaypointIndex = 0;
        if (currentWaypointIndex >= path.Count) currentWaypointIndex = path.Count - 1;

        Vector3 targetPosition = path[currentWaypointIndex];
        RotateTowardsPosition(targetPosition);
    }

    private void RotateTowardsTarget(Vector3 targetPosition)
    {
        RotateTowardsPosition(targetPosition);
    }

    // smoothing state
    private Vector2 currentVelocity = Vector2.zero;

    // Smooth movement helper used for both path following and player chasing
    private void MoveTowardsTargetPosition(Vector3 targetPosition)
    {
        Vector2 targetPos2 = new Vector2(targetPosition.x, targetPosition.y);
        Vector2 dir = (targetPos2 - rb.position);
        if (dir.sqrMagnitude < 0.0001f) return;

        Vector2 desiredVelocity = dir.normalized * enemyData.moveSpeed;
        // Exponential smoothing factor tuned per fixed update
        float alpha = Mathf.Clamp01(1f - Mathf.Exp(-moveSmoothing * Time.fixedDeltaTime * 60f));
        currentVelocity = Vector2.Lerp(currentVelocity, desiredVelocity, alpha);

        Vector2 futurePosition = rb.position + currentVelocity * Time.fixedDeltaTime;
        rb.MovePosition(futurePosition);

        // Smooth rotation towards movement direction
        RotateTowardsPosition(new Vector3(rb.position.x + currentVelocity.x, rb.position.y + currentVelocity.y, 0f));
    }

    private void RotateTowardsPosition(Vector3 targetPosition)
    {
        Vector2 target2 = new Vector2(targetPosition.x, targetPosition.y);
        Vector2 d = (target2 - rb.position);
        if (d.sqrMagnitude < 0.00001f) return;

        float targetAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f;
        float angle = Mathf.MoveTowardsAngle(rb.rotation, targetAngle, rotationSpeed * Time.fixedDeltaTime);
        rb.rotation = angle;
    }

    private void CheckNextWaypoint()
    {
        // Safety guards: ensure path/index valid before checking
        if (path == null || path.Count == 0) return;

        if (currentWaypointIndex < 0) currentWaypointIndex = 0;
        if (currentWaypointIndex >= path.Count) return;

        Vector3 targetPosition = path[currentWaypointIndex];

        if (Vector3.Distance(transform.position, targetPosition) < waypointSwitchThreshold)
        {
            currentWaypointIndex++;

            if (currentWaypointIndex >= path.Count)
            {
                ReachBase();
            }
        }
    }

    private void CheckNearbyBuildings()
    {
        // Use the configured buildingLayer so this can be overridden in the inspector
        Collider2D[] buildingsInRange = Physics2D.OverlapCircleAll(transform.position, enemyData.atkRange, buildingLayer);

        BuildingCore nearestBuilding = null;
        float closestDistance = float.MaxValue;

        foreach (Collider2D collider in buildingsInRange)
        {
            BuildingCore building = collider.GetComponent<BuildingCore>();
            // Consider only constructed, alive building cores
            if (building != null && building.IsConstructed && building.CurrentHP > 0)
            {
                float distance = Vector3.Distance(transform.position, building.transform.position);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    nearestBuilding = building;
                }
            }
        }

        if (nearestBuilding != null)
        {
            // Unsubscribe previous target if any
            if (currentAttackTarget != null)
                currentAttackTarget.OnDestroyed -= OnBlockingBuildingDestroyed;

            currentAttackTarget = nearestBuilding;
            // Subscribe so we can react if the building dies while we're targeting it
            currentAttackTarget.OnDestroyed += OnBlockingBuildingDestroyed;
        }
        else
        {
            if (currentAttackTarget != null)
            {
                currentAttackTarget.OnDestroyed -= OnBlockingBuildingDestroyed;
                currentAttackTarget = null;
            }
        }
    }
    private void ShootProjectile(GameObject target)
    {
        if (target == null) return;
        Debug.Log($"[Enemy] ShootProjectile called by '{gameObject.name}'. target='{target.name}', hasEvent={(projectileSpawnEvent != null)}, hasPrefab={(projectilePrefab != null)}");

        // Use event-driven approach instead of direct BulletPool access
        bool useEvent = projectileSpawnEvent != null && projectileSpawnEvent.HasListeners();
        if (useEvent)
        {
            Vector3 dir = (target.transform.position - transform.position).normalized;
            Debug.Log($"[Enemy] Raising ProjectileSpawnEvent at pos={transform.position}, prefab='{projectilePrefab?.name}', dir={dir}, target='{target.name}'");
            projectileSpawnEvent.Raise(transform.position, projectilePrefab, dir, target.transform);
        }
        else
        {
            // Fallback to legacy behaviour if event not set
            Debug.Log($"[Enemy] Using FallbackProjectileSpawn for '{gameObject.name}' -> prefab='{projectilePrefab?.name}' (useEvent={useEvent})");
            FallbackProjectileSpawn(target);
        }

        // Play attack sound via event instead of direct AudioService access
        if (attackSound != null && audioEvent != null)
        {
            audioEvent.Raise(attackSound);
        }
    }

    private void FallbackProjectileSpawn(GameObject target)
    {
        // Minimal, deterministic fallback: avoid shared BulletPool to prevent cross-team prefab mix-ups.
        // Spawn the assigned enemy projectile prefab with a small forward offset and set basic params.
        Transform tgtTransform = target.transform;
        Vector3 dir = (tgtTransform.position - transform.position).normalized;
        Vector3 spawnPos = transform.position + dir * 0.3f; // offset to avoid self-collision

        GameObject projectileInstance = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        // Try to pass common init data without hard dependencies
        projectileInstance.BroadcastMessage("SetDirection", dir, SendMessageOptions.DontRequireReceiver);
        projectileInstance.BroadcastMessage("SetTarget", target.transform, SendMessageOptions.DontRequireReceiver);
        projectileInstance.BroadcastMessage("SetSourceIsEnemy", true, SendMessageOptions.DontRequireReceiver);

        // Fallback audio handling
        if (attackSound != null)
        {
            if (AudioService.Instance != null)
                AudioService.Instance.PlaySFX(attackSound);
            else if (audioSource != null)
                audioSource.PlayOneShot(attackSound);
        }
    }

    // Method to check if there is a clear line of sight to the target
    private bool HasClearLineOfSight(Transform targetTransform)
    {
        Vector2 directionToTarget = targetTransform.position - transform.position;
        float distanceToTarget = Vector2.Distance(transform.position, targetTransform.position);

        // Combine environment and building layers into one LayerMask
        LayerMask combinedLayerMask = environmentLayer | buildingLayer;

        // Cast all hits along the ray and ignore the target's own collider(s)
        RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, directionToTarget, distanceToTarget, combinedLayerMask);

        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;

            // Ignore colliders that belong to the target (or its children)
            if (hit.transform == targetTransform || hit.transform.IsChildOf(targetTransform))
                continue;

            // Ignore self colliders
            if (hit.transform == transform || hit.transform.IsChildOf(transform))
                continue;

            // Any other collider blocks LOS
            return false;
        }

        // No blocking colliders found
        return true;
    }

    private void ReachBase()
    {
        // Use event-driven approach instead of FindObjectOfType
        if (baseDamageEvent != null)
        {
            baseDamageEvent.Raise(enemyData.baseDamage);
        }
        else
        {
            // Fallback to direct call if event not set
            Base baseObject = FindObjectOfType<Base>();
            if (baseObject != null)
            {
                baseObject.TakeDamage(enemyData.baseDamage);
            }
        }

        // Thông báo cho SpawnPoint rằng enemy đã đến base
        if (spawnPoint != null)
        {
            spawnPoint.OnEnemyRemoved();
        }

        // Network destruction
        if (photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }

    public void TakeDamage(int damage)
    {
        currentHP -= damage;
        if (currentHP <= 0)
        {
            Die();
        }
    }

    // Network-safe RPC wrapper so other peers (or projectiles) can ask this enemy's owner
    // to apply damage. Only apply on the owner side.
    [PunRPC]
    public void RPC_TakeDamage(int damage, PhotonMessageInfo info)
    {
        // Ensure only the owning client applies and persists HP changes
        if (!photonView.IsMine)
            return;

        TakeDamage(damage);
    }

    private void Die()
    {
        // Thông báo cho SpawnPoint rằng enemy đã chết
        if (spawnPoint != null)
        {
            spawnPoint.OnEnemyRemoved();
        }

        // Network destruction
        if (photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }

    private void OnBlockingBuildingDestroyed(BuildingCore destroyedBuilding)
    {
        // Refresh path when a blocking building is removed
        UpdatePath(pathfindingManager.GetPath());

        // If we were targeting this building, clear the target state
        if (currentAttackTarget == destroyedBuilding)
        {
            attackingBuilding = false;
            currentAttackTarget = null;
        }
    }

    private void OnDestroy()
    {
        if (pathfindingManager != null)
        {
            pathfindingManager.OnPathUpdated -= UpdatePath;
        }

        if (currentAttackTarget != null)
        {
            currentAttackTarget.OnDestroyed -= OnBlockingBuildingDestroyed;
            currentAttackTarget = null;
        }
    }

    // Editor Gizmos for visualization
    private void OnDrawGizmosSelected()
    {
        if (enemyData == null) return;

        // Detection Range (Player Chase) - Blue
        Gizmos.color = Color.blue;
        DrawWireCircle(transform.position, enemyData.detectionRange);

        // Attack Range - Red
        Gizmos.color = Color.red;
        DrawWireCircle(transform.position, enemyData.atkRange);

        // Line of sight to player (if chasing)
        if (followingPlayer && player != null)
        {
            Gizmos.color = HasClearLineOfSight(player) ? Color.green : Color.yellow;
            Gizmos.DrawLine(transform.position, player.position);
        }

        // Current target indicator
        if (attackingBuilding && currentAttackTarget != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawLine(transform.position, currentAttackTarget.transform.position);
        }
    }

    private void OnDrawGizmos()
    {
        if (enemyData == null) return;

        // Draw attack range (always visible in Scene view)
        Gizmos.color = new Color(1f, 0f, 0f, 0.25f);
        DrawWireCircle(transform.position, enemyData.atkRange);

        // Draw detection range (always visible in Scene view)
        Gizmos.color = new Color(0f, 0f, 1f, 0.18f);
        DrawWireCircle(transform.position, enemyData.detectionRange);

        // If chasing a player at runtime, draw line of sight (keeps previous behavior)
        if (Application.isPlaying && followingPlayer && player != null)
        {
            Gizmos.color = HasClearLineOfSight(player) ? Color.green : Color.yellow;
            Gizmos.DrawLine(transform.position, player.position);
        }
    }

    // Helper method to draw wire circles since Gizmos doesn't have DrawWireCircle
    private void DrawWireCircle(Vector3 center, float radius)
    {
        int segments = 32;
        float angle = 0f;
        Vector3 lastPoint = center + new Vector3(radius, 0, 0);

        for (int i = 1; i <= segments; i++)
        {
            angle = (float)i / segments * 2 * Mathf.PI;
            Vector3 newPoint = center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0);
            Gizmos.DrawLine(lastPoint, newPoint);
            lastPoint = newPoint;
        }
    }

    // IPunObservable implementation for networking
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // Send data to other players
            stream.SendNext(transform.position);
            stream.SendNext(transform.rotation);
            stream.SendNext(currentHP);
            stream.SendNext(followingPlayer);
            stream.SendNext(attackingBuilding);
        }
        else
        {
            // Receive data from other players
            Vector3 networkPosition = (Vector3)stream.ReceiveNext();
            Quaternion networkRotation = (Quaternion)stream.ReceiveNext();
            int networkHP = (int)stream.ReceiveNext();
            bool networkFollowingPlayer = (bool)stream.ReceiveNext();
            bool networkAttackingBuilding = (bool)stream.ReceiveNext();

            // Only apply if this is not the master client (owner)
            if (!photonView.IsMine)
            {
                transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 10f);
                transform.rotation = Quaternion.Lerp(transform.rotation, networkRotation, Time.deltaTime * 10f);
                currentHP = networkHP;
                followingPlayer = networkFollowingPlayer;
                attackingBuilding = networkAttackingBuilding;
            }
        }
    }
}
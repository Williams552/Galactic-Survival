// LEGACY: Turret inherits legacy Building. New turrets should use BuildingCore + AttackModule.
using UnityEngine;
using Photon.Pun;

[System.Obsolete("Turret is legacy. Use BuildingCore + AttackModule instead.")]
public class Turret : Building
{
    private float fireCooldown = 0f; // Time between shots
    private Transform target; // Current target of the turret
    public GameObject projectilePrefab; // (legacy) Projectile prefab - no longer used in hitscan mode
    public Transform cannon; // Reference to the cannon part of the turret
    public Transform firePoint; // Fire origin
    public AudioClip fireSound; // Firing sound
    public LayerMask environmentLayer; // Layer for environment objects

    void Update()
    {
        // Only MasterClient runs turret logic to avoid duplicate AI & projectiles
        if (Photon.Pun.PhotonNetwork.IsConnected && !Photon.Pun.PhotonNetwork.IsMasterClient) return;
        if (!isConstructed) return; // Only operates when the turret is fully constructed

        // Reduce cooldown for the next shot
        fireCooldown -= Time.deltaTime;

        // Detect targets within range
        DetectTarget();

        // Rotate the cannon and fire if target is clear
        if (target != null)
        {
            RotateCannonTowardsTarget();

            // Fire if cooldown is ready and there’s a clear line of sight to the target
            if (fireCooldown <= 0f && HasClearLineOfSight())
            {
                FireAtTarget();
                fireCooldown = 1f / buildingData.fireRate; // Get fire rate from BuildingData
            }
        }
    }

    // Method to detect enemies within range
    void DetectTarget()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, buildingData.range); // Get range from BuildingData
        float closestDistance = Mathf.Infinity;
        Transform closestEnemy = null;

        foreach (Collider2D hit in hits)
        {
            if (hit.CompareTag("Enemy"))
            {
                float distanceToEnemy = Vector2.Distance(transform.position, hit.transform.position);
                if (distanceToEnemy < closestDistance)
                {
                    closestDistance = distanceToEnemy;
                    closestEnemy = hit.transform;
                }
            }
        }

        target = closestEnemy; // Assign the closest enemy as the target
    }

    // Method to rotate the cannon towards the target
    void RotateCannonTowardsTarget()
    {
    if (!HasClearLineOfSight()) return; // Check for clear line of sight

    // The cannon sprite points up in the prefab. Calculate angle so that the 'up' vector of the cannon faces the target.
    Vector2 direction = target.position - cannon.position;
    float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

    // Convert angle so that 0 degrees corresponds to up (90 degrees offset)
    float correctedAngle = angle - 90f;
    cannon.rotation = Quaternion.Euler(new Vector3(0, 0, correctedAngle));
    }

    // Method to check if there’s a clear line of sight to the target
    bool HasClearLineOfSight()
    {
        if (target == null) return false;

        Vector2 directionToTarget = target.position - transform.position;
        float distanceToTarget = Vector2.Distance(transform.position, target.position);

        // Cast a ray from the turret's position to the target's position
        RaycastHit2D hit = Physics2D.Raycast(transform.position, directionToTarget, distanceToTarget, environmentLayer);

        // Return true if there’s no obstacle in the way
        return hit.collider == null;
    }

    // Method to fire a projectile towards the target
    void FireAtTarget()
    {
        if (target == null) return;

        // Calculate direction from firePoint to target and perform a hitscan
        Vector2 origin = firePoint != null ? (Vector2)firePoint.position : (Vector2)cannon.position;
        Vector2 dir = (target.position - (Vector3)origin).normalized;
        RaycastHit2D hit = Physics2D.Raycast(origin, dir, buildingData.range, ~0); // hit any layer by default

        if (hit.collider != null)
        {
            // Only damage objects explicitly tagged as Enemy
            if (hit.collider.CompareTag("Enemy"))
            {
                var damageable = hit.collider.GetComponent<IDamageable>();
                if (damageable != null && buildingData != null)
                {
                    damageable.TakeDamage(buildingData.damage);
                }
            }
        }

        // Call the RPC to synchronize firing effect across clients
        photonView.RPC("FireAtTargetRPC", RpcTarget.All, origin, dir);
    }

    [PunRPC]
    void FireAtTargetRPC(Vector2 origin, Vector2 dir)
    {
        // Logic hiệu ứng bắn (âm thanh và projectile) cho tất cả client
        if (projectilePrefab != null)
        {
            var proj = Instantiate(projectilePrefab, origin, Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
            // Nếu projectile có initializer, cấu hình ở đây. Nếu không, chỉ visual.
        }

        if (fireSound != null)
        {
            if (AudioService.Instance != null)
                AudioService.Instance.PlaySFX(fireSound);
            else if (audioSource != null)
                audioSource.PlayOneShot(fireSound);
        }
    }
}

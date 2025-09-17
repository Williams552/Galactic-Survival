using UnityEngine;
using Photon.Pun;

public abstract class BaseProjectile : MonoBehaviour
{
    // Projectile runtime values are loaded from ProjectileData (ScriptableObject).
    // The SO can be assigned on the prefab or passed into Init. Falling back to safe defaults if absent.
    protected float speed = 10f;
    protected int damage = 10;
    protected float lifeTime = 3f;
    [SerializeField] protected ProjectileData projectileData; // ScriptableObject data (assign on prefab)
    [Header("Optional VFX")]
    [SerializeField] protected ParticleSystem explosionPrefab; // optional prefab to instantiate on hit
    protected float spawnTime;
    protected bool initialized;
    protected Vector3 moveDir; // dùng cho dạng thẳng
    protected Transform target; // dùng cho homing
    protected BulletPool ownerPool; // tái sử dụng pool sẵn có
    // Identify who fired this projectile to filter friendly fire
    protected bool sourceIsEnemy = false;
    // Cached components to avoid GetComponent calls every frame
    private Rigidbody2D _cachedRb2d;
    private PhotonView _cachedPhotonView;

    // Allow spawners to set who shot this projectile (Enemy or Player)
    public void SetSourceIsEnemy(bool isEnemy)
    {
        sourceIsEnemy = isEnemy;
    }
    // Initialize using ProjectileData ScriptableObject. If data is null, prefab's assigned ProjectileData (or serialized fields) will be used.
    public virtual void Init(BulletPool pool, ProjectileData data, Vector3 direction, Transform tgt = null)
    {
        ownerPool = pool;
        // Load values from ProjectileData (passed-in or prefab-assigned). If none provided, keep safe defaults.
        projectileData = data ?? projectileData;
        if (projectileData != null)
        {
            damage = projectileData.damage;
            speed = projectileData.speed;
            lifeTime = projectileData.lifeTime;
        }
        else
        {
            Debug.LogWarning($"BaseProjectile.Init: No ProjectileData assigned for {gameObject.name}. Using defaults.");
        }
        moveDir = direction.normalized;
        target = tgt;
        spawnTime = Time.time;
        initialized = true;
        gameObject.SetActive(true);
    // Cache commonly used components when initialized (also set in Awake when available)
    if (_cachedRb2d == null) _cachedRb2d = GetComponent<Rigidbody2D>();
    if (_cachedPhotonView == null) _cachedPhotonView = GetComponent<PhotonView>();
        // Ensure any child ParticleSystem does not auto-play when this projectile is (re)activated from pool
        var childPS = GetComponentInChildren<ParticleSystem>(true);
        if (childPS != null)
        {
            childPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            childPS.Clear(true);
            // ensure Play on Awake is effectively overridden at runtime
            var main = childPS.main;
            if (main.playOnAwake)
            {
                // can't set playOnAwake at runtime directly for main, so ensure it's stopped/cleared above
            }
        }
    }

    // Fallback setters to support SendMessage wiring from spawners without tight coupling
    public void SetDirection(Vector3 direction)
    {
        moveDir = direction.normalized;
        initialized = true;
        spawnTime = Time.time;
    }

    public void SetTarget(Transform tgt)
    {
        target = tgt;
    }

    // Overload to support SendMessage with GameObject parameter
    public void SetTarget(GameObject go)
    {
        if (go != null) target = go.transform;
    }

    public void SetTargetViewId(int viewId)
    {
        if (viewId > 0)
        {
            var pv = PhotonView.Find(viewId);
            if (pv != null) target = pv.transform;
        }
    }

    protected virtual void Update()
    {
        if (!initialized) return;
        if (Time.time - spawnTime >= lifeTime)
        {
            Despawn();
            return;
        }
        // If there's a Rigidbody2D present we drive movement in FixedUpdate to align with the physics step.
        if (_cachedRb2d == null)
        {
            TickMove();
        }
    }

    // When a Rigidbody2D exists, run movement in FixedUpdate to keep physics consistent.
    protected virtual void FixedUpdate()
    {
        if (!initialized) return;
        if (_cachedRb2d != null)
        {
            TickMove();
        }
    }

    // Helper that returns the appropriate delta time depending on whether we're using physics movement.
    protected float FrameDelta
    {
        get
        {
            return _cachedRb2d != null ? Time.fixedDeltaTime : Time.deltaTime;
        }
    }

    protected abstract void TickMove();

    // Helper to move the projectile using Rigidbody2D when available to avoid tunneling.
    // Displacement is world-space delta to apply this frame.
    protected void MoveBy(Vector3 displacement)
    {
        if (_cachedRb2d != null)
        {
            Vector2 newPos = _cachedRb2d.position + (Vector2)displacement;
            _cachedRb2d.MovePosition(newPos);
        }
        else
        {
            transform.position += displacement;
        }
    }

    protected virtual void OnTriggerEnter2D(Collider2D col)
    {
        if (!initialized) return;

        // Determine allowed target types:
        // - Player projectiles (sourceIsEnemy == false) should only damage Enemies
        // - Enemy projectiles (sourceIsEnemy == true) should only damage Players or Buildings
        bool isEnemyTag = col.CompareTag("Enemy");
        bool isPlayerTag = col.CompareTag("Player");
        var buildingCoreOnHit = col.GetComponentInParent<BuildingCore>();

        if (!sourceIsEnemy)
        {
            // Player projectile: only hit enemies
            if (!isEnemyTag) return;
        }
        else
        {
            // Enemy projectile: only hit player or building
            if (!isPlayerTag && buildingCoreOnHit == null) return;
        }

        // Friendly-fire additional safeguard: don't damage the same side
        if (sourceIsEnemy && isEnemyTag) return;
        if (!sourceIsEnemy && isPlayerTag) return;

        // Try to find an IDamageable on the collider or its parents
        var dmgable = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
        if (dmgable != null)
        {
            // If this projectile is networked, only the owner should apply damage and request RPCs.
                var myPV = _cachedPhotonView ?? (_cachedPhotonView = GetComponent<PhotonView>());
            Debug.Log($"[BaseProjectile] OnTriggerEnter2D owner={myPV?.Owner}, isMine={(myPV!=null?myPV.IsMine:false)}, target={col.name}, damage={damage}");
            if (myPV != null)
            {
                if (!myPV.IsMine)
                {
                    // Not the owner of this projectile; ignore collision here.
                    return;
                }

                // If the hit object has a PhotonView, ask its owner to apply damage via RPC.
                var targetPV = col.GetComponent<PhotonView>() ?? col.GetComponentInParent<PhotonView>();
                if (targetPV != null)
                {
                    try
                    {
                        targetPV.RPC("RPC_TakeDamage", targetPV.Owner, damage);
                    }
                    catch
                    {
                        // If target doesn't implement RPC_TakeDamage, fall back to direct TakeDamage if possible on MasterClient.
                        if (PhotonNetwork.IsMasterClient)
                        {
                            dmgable.TakeDamage(damage);
                        }
                    }
                }
                else
                {
                    // Non-networked target: owner can apply damage directly
                    dmgable.TakeDamage(damage);
                }
            }
            else
            {
                // Local (non-networked) projectile: apply damage directly
                dmgable.TakeDamage(damage);
            }

            // Play explosion VFX: prefer explicit prefab, else try to use a child ParticleSystem named "Explosion Fire" or any child PS.
            PlayExplosionEffect();

            // Disable collisions and visuals immediately so projectile can be returned to pool while VFX continues
            var col2d = GetComponent<Collider2D>();
            if (col2d) col2d.enabled = false;
            var sprite = GetComponentInChildren<SpriteRenderer>();
            if (sprite) sprite.enabled = false;

            Despawn();
        }
    }

    private void PlayExplosionEffect()
    {
        // If an explicit explosion prefab is assigned, instantiate it at hit point
        if (explosionPrefab != null)
        {
            var inst = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            inst.Play(true);
            Destroy(inst.gameObject, inst.main.duration + inst.main.startLifetime.constantMax + 0.1f);
            return;
        }

        // Otherwise try to find a child ParticleSystem
        var childPS = GetComponentInChildren<ParticleSystem>(true);
        if (childPS != null)
        {
            // Detach so it won't be disabled when projectile is returned to pool
            // If the particle system is a child of the projectile, detach and play at the projectile's position.
            Transform psTransform = childPS.transform;
            Vector3 psPos = psTransform.position;
            psTransform.SetParent(null, true);
            psTransform.position = transform.position;
            childPS.Clear(true);
            childPS.Play(true);
            float duration = childPS.main.duration + childPS.main.startLifetime.constantMax;
            Destroy(childPS.gameObject, duration + 0.1f);
        }
    }

    protected void Despawn()
    {
        initialized = false;
        target = null;
        // Reset collider and visuals so projectile looks correct when reused
        var col2d = GetComponent<Collider2D>();
        if (col2d) col2d.enabled = true;
        var sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite) sprite.enabled = true;

        if (ownerPool != null)
        {
            ownerPool.ReturnProjectile(this);
        }
        else
        {
            // Not pooled: handle local or networked destruction
            var pv = GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                PhotonNetwork.Destroy(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}

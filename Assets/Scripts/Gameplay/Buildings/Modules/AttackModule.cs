using Photon.Pun;
using UnityEngine;

// Module tấn công: Master-only scan & bắn, đọc Combat từ BuildingData qua BuildingCore
namespace Modules
{
    public class AttackModule : MonoBehaviour
    {
        [Header("Refs")]
        public BuildingCore core;           // auto-resolve nếu null
        public Transform cannon;            // optional visual
        public Transform firePoint;         // optional origin

        [Header("Layers & Targeting")]
        public LayerMask targetLayer;       // nên set = Enemy layer
        public LayerMask environmentLayer;  // LOS blockers
        public bool useHitscan = true;      // hỗ trợ chuyển mode

        [Header("Cache từ Data (Combat)")]
        public float range;
        public float fireRate;
        public int damage;
        private GameObject projectilePrefabRef;

        [Header("FX")]
        public AudioClip fireSFX;

        float cd;
        Transform target;
        PhotonView ownerPV;

        void Awake()
        {
            if (!core) core = GetComponentInParent<BuildingCore>();
            ownerPV = GetComponentInParent<PhotonView>();
            SyncFromData();
        }

        void OnEnable()
        {
            // Nếu sau này có OnStatsChanged trong Core, có thể subscribe ở đây
        }

        void OnDisable()
        {
        }

        void SyncFromData()
        {
            if (core != null && core.data != null)
            {
                range = core.data.range;
                fireRate = Mathf.Max(0.0001f, core.data.fireRate);
                damage = core.data.damage;
                projectilePrefabRef = core.data.projectilePrefabRef;
            }
        }

        void Update()
        {
            if (core == null || !core.IsConstructed) return;
            if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return; // Master-only

            cd -= Time.deltaTime;
            if (!target || !IsValidTarget(target)) target = AcquireTarget();

            if (target)
            {
                AimAtTarget(target);
                if (cd <= 0f && HasLOS(target))
                {
                    if (useHitscan) FireHitscan(target);
                    else FireProjectile(target);
                    cd = 1f / fireRate;
                }
            }
        }

        Transform AcquireTarget()
        {
            var hits = Physics2D.OverlapCircleAll(transform.position, range, targetLayer);
            float best = float.PositiveInfinity;
            Transform bestT = null;
            foreach (var h in hits)
            {
                if (!h.CompareTag("Enemy")) continue; // tag-only filter
                float d = Vector2.Distance(transform.position, h.transform.position);
                if (d < best) { best = d; bestT = h.transform; }
            }
            return bestT;
        }

        bool IsValidTarget(Transform t)
        {
            if (!t) return false;
            if (!t.CompareTag("Enemy")) return false;
            return Vector2.Distance(transform.position, t.position) <= range * 1.2f;
        }

        bool HasLOS(Transform t)
        {
            Vector2 dir = t.position - transform.position;
            float dist = dir.magnitude;
            var hit = Physics2D.Raycast(transform.position, dir, dist, environmentLayer);
            return hit.collider == null;
        }

        void AimAtTarget(Transform t)
        {
            if (!cannon || !t) return;
            Vector2 dir = t.position - cannon.position;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            cannon.rotation = Quaternion.Euler(0, 0, ang);
        }

        void FireHitscan(Transform t)
        {
            Vector2 origin = firePoint ? (Vector2)firePoint.position : (Vector2)transform.position;
            Vector2 dir = ((Vector2)t.position - origin).normalized;
            var hit = Physics2D.Raycast(origin, dir, range, targetLayer);
            if (hit.collider && hit.collider.CompareTag("Enemy"))
            {
                var dmgable = hit.collider.GetComponent<IDamageable>();
                if (dmgable != null) dmgable.TakeDamage(damage);
            }
            ownerPV?.RPC(nameof(RPC_FireFX), RpcTarget.All, origin, dir);
        }

        void FireProjectile(Transform t)
        {
            if (!projectilePrefabRef) { FireHitscan(t); return; }

            Vector2 origin = firePoint ? (Vector2)firePoint.position : (Vector2)transform.position;
            Vector2 dir = ((Vector2)t.position - origin).normalized;

            // Master có thể instantiate projectile local (visual) hoặc Photon nếu cần sync đường đạn
            var proj = Instantiate(projectilePrefabRef, origin, Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
            proj.BroadcastMessage("SetDirection", dir, SendMessageOptions.DontRequireReceiver);
            proj.BroadcastMessage("SetTarget", t, SendMessageOptions.DontRequireReceiver);
            proj.BroadcastMessage("SetSourceIsEnemy", false, SendMessageOptions.DontRequireReceiver);

            ownerPV?.RPC(nameof(RPC_FireFX), RpcTarget.All, origin, dir);
        }

        [PunRPC]
        void RPC_FireFX(Vector2 origin, Vector2 dir)
        {
            if (fireSFX)
            {
                if (AudioService.Instance) AudioService.Instance.PlaySFX(fireSFX);
            }
            // TODO: add tracer/line effect
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, range);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

public class BulletPool : BaseSingleton<BulletPool>
{
    // Prefab phải chứa component kế thừa BaseProjectile (ví dụ StraightProjectile, HomingProjectile)
    [SerializeField] private BaseProjectile projectilePrefab;
    [SerializeField] private int poolSize = 32; // Kích thước khởi tạo
    private Queue<BaseProjectile> pool;
    private GameObject parentContainer;

    protected override void Awake()
    {
        base.Awake();
        InitializePool();
    }

    // Khởi tạo pool với số lượng viên đạn ban đầu
    private void InitializePool()
    {
        parentContainer = new GameObject("ProjectilePool");
        pool = new Queue<BaseProjectile>();
        for (int i = 0; i < poolSize; i++)
        {
            var p = Instantiate(projectilePrefab, parentContainer.transform);
            p.gameObject.SetActive(false);
            pool.Enqueue(p);
        }
    }

    // Lấy một viên đạn từ pool
    public T GetProjectile<T>(Vector3 position, Quaternion rotation) where T : BaseProjectile
    {
        BaseProjectile selected = null;
        int attempts = pool.Count;
        while (attempts-- > 0 && pool.Count > 0)
        {
            var p = pool.Dequeue();
            if (p is T)
            {
                selected = p;
                break;
            }
            pool.Enqueue(p); // không đúng type -> vòng lại
        }
        if (selected == null)
        {
            selected = Instantiate(projectilePrefab, position, rotation, parentContainer.transform);
        }
        selected.transform.SetPositionAndRotation(position, rotation);
        return (T)selected;
    }

    // Trả lại viên đạn vào pool
    public void ReturnProjectile(BaseProjectile projectile)
    {
        projectile.gameObject.SetActive(false);
        pool.Enqueue(projectile);
    }
}

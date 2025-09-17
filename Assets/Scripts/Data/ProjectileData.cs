using UnityEngine;

[CreateAssetMenu(fileName = "NewProjectileData", menuName = "ProjectileData", order = 1)]
public class ProjectileData : ScriptableObject
{
    public int damage;          // Sát thương của đạn
    public float speed;         // Tốc độ của đạn
    public float lifeTime = 5f; // Thời gian sống của đạn trước khi biến mất
}

using UnityEngine;

[CreateAssetMenu(fileName = "New Enemy Data", menuName = "Enemy Data")]
public class EnemyData : ScriptableObject
{
    public string enemyName;     // Tên của kẻ thù
    [Tooltip("Optional: name of the projectile prefab (in Resources/Projectiles) used by this enemy.")]
    public string projectilePrefabName;
    public int maxHP;            // Máu tối đa của kẻ thù
    public float moveSpeed;      // Tốc độ di chuyển của kẻ thù
    public int atkRange;         // Số tiền người chơi nhận được khi tiêu diệt kẻ thù
    public int baseDamage = 1;
    public float attackCooldown; // Thời gian hồi chiêu của kẻ thù
    public float detectionRange; // Khoảng cách phát hiện người chơi
}

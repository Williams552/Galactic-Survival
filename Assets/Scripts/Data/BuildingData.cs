using UnityEngine;

[CreateAssetMenu(fileName = "New Building Data", menuName = "Building")]
public class BuildingData : ScriptableObject
{
    public string buildingName;
    public int cost = 10;            // Chi phí xây dựng
    public int maxHP = 100;          // Máu tối đa của công trình
    public int repairCost = 10;      // Chi phí sửa chữa
    public int upgradeCost = 20;     // Chi phí nâng cấp
    public int upgradeHPIncrease = 50; // Lượng máu tăng khi nâng cấp
    public float constructionTime = 5.0f; // Thời gian xây dựng (giây)
    public float range = 5.0f;        // Phạm vi tấn công của công trình
    public float fireRate = 1.0f;     // Tốc độ bắn (số lần bắn trên giây)
    public int blockingLevel = 1;
    [Header("Combat")]
    public int damage = 1; // Sát thương mỗi lần bắn / tick
    public bool allowProjectile = false;
    public GameObject projectilePrefabRef;
}
using UnityEditor;
using UnityEngine;

public static class EnemyContextMenu
{
    [MenuItem("GameObject/Create Enemy", false, 10)]
    public static void CreateEnemyFromContextMenu(MenuCommand menuCommand)
    {
        // Mở cửa sổ EnemyPrefabCreator để chọn model, data, projectile
        EnemyPrefabCreator.ShowWindow();
    }
}

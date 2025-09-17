using UnityEditor;
using UnityEngine;

public class EnemyPrefabCreator : EditorWindow
{
    private GameObject enemyModel;
    private EnemyData enemyData;
    private GameObject projectilePrefab;

    [MenuItem("Tools/Enemy Prefab Creator")]
    public static void ShowWindow()
    {
        GetWindow<EnemyPrefabCreator>("Enemy Prefab Creator");
    }

    private void OnGUI()
    {
        GUILayout.Label("Enemy Prefab Setup", EditorStyles.boldLabel);
        enemyModel = (GameObject)EditorGUILayout.ObjectField("Enemy Model (GameObject)", enemyModel, typeof(GameObject), false);
        enemyData = (EnemyData)EditorGUILayout.ObjectField("Enemy Data (ScriptableObject)", enemyData, typeof(EnemyData), false);
        projectilePrefab = (GameObject)EditorGUILayout.ObjectField("Projectile Prefab", projectilePrefab, typeof(GameObject), false);

        if (GUILayout.Button("Create Enemy Prefab"))
        {
            CreateEnemyPrefab();
        }
    }

    private void CreateEnemyPrefab()
    {
        if (enemyModel == null || enemyData == null)
        {
            EditorUtility.DisplayDialog("Error", "Please assign both an enemy model and EnemyData.", "OK");
            return;
        }

        GameObject enemyInstance = Instantiate(enemyModel);
        enemyInstance.name = enemyModel.name + "_Enemy";

        // Add Enemy script if not present
        Enemy enemyScript = enemyInstance.GetComponent<Enemy>();
        if (enemyScript == null)
            enemyScript = enemyInstance.AddComponent<Enemy>();
        enemyScript.enemyData = enemyData;
        enemyScript.projectilePrefab = projectilePrefab;

        // Add Rigidbody2D if not present
        if (enemyInstance.GetComponent<Rigidbody2D>() == null)
        {
            Rigidbody2D rb = enemyInstance.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }

        // Add AudioSource if not present
        if (enemyInstance.GetComponent<AudioSource>() == null)
        {
            enemyInstance.AddComponent<AudioSource>();
        }

        // Save as prefab
        string path = "Assets/Prefabs/Enemies/" + enemyInstance.name + ".prefab";
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Enemies"))
            AssetDatabase.CreateFolder("Assets/Prefabs", "Enemies");
        PrefabUtility.SaveAsPrefabAsset(enemyInstance, path);
        DestroyImmediate(enemyInstance);
        EditorUtility.DisplayDialog("Success", "Enemy prefab created at " + path, "OK");
    }
}

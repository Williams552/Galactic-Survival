using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BaseProjectile), true)]
[CanEditMultipleObjects]
public class BaseProjectileEditor : Editor
{
    SerializedProperty projectileDataProp;
    Editor projectileDataEditor;

    void OnEnable()
    {
        projectileDataProp = serializedObject.FindProperty("projectileData");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        // Draw everything except projectileData (we handle it specially)
        DrawPropertiesExcluding(serializedObject, "projectileData");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Projectile Data (ScriptableObject)", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(projectileDataProp, new GUIContent("Projectile Data"));
        if (EditorGUI.EndChangeCheck())
        {
            serializedObject.ApplyModifiedProperties();
            if (projectileDataEditor != null)
            {
                DestroyImmediate(projectileDataEditor);
                projectileDataEditor = null;
            }
        }

        ProjectileData data = projectileDataProp.objectReferenceValue as ProjectileData;
        if (data == null)
        {
            EditorGUILayout.HelpBox("No ProjectileData assigned. You can create a new one below.", MessageType.Info);
            if (GUILayout.Button("Create new ProjectileData"))
            {
                string folder = "Assets/Data/Projectiles";
                if (!AssetDatabase.IsValidFolder("Assets/Data"))
                    AssetDatabase.CreateFolder("Assets", "Data");
                if (!AssetDatabase.IsValidFolder(folder))
                    AssetDatabase.CreateFolder("Assets/Data", "Projectiles");

                string assetPath = AssetDatabase.GenerateUniqueAssetPath(folder + "/NewProjectileData.asset");
                ProjectileData asset = ScriptableObject.CreateInstance<ProjectileData>();
                AssetDatabase.CreateAsset(asset, assetPath);
                AssetDatabase.SaveAssets();
                projectileDataProp.objectReferenceValue = asset;
                serializedObject.ApplyModifiedProperties();
                EditorUtility.FocusProjectWindow();
                Selection.activeObject = asset;
            }
        }
        else
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Edit ProjectileData", EditorStyles.boldLabel);
            if (projectileDataEditor == null || projectileDataEditor.target != data)
            {
                projectileDataEditor = CreateEditor(data);
            }
            if (projectileDataEditor != null)
            {
                projectileDataEditor.OnInspectorGUI();
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    void OnDisable()
    {
        if (projectileDataEditor != null)
        {
            DestroyImmediate(projectileDataEditor);
            projectileDataEditor = null;
        }
    }
}

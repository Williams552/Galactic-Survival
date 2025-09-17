// SceneSetupUtility.cs
// Tạo nhanh cấu trúc scene chuẩn (GameManager, Systems, Pool, UI, Camera, SpawnPoint, Events...)
// Menu: Tools/Scene Setup/Create Gameplay Scene Skeleton
// Có thể chạy nhiều lần: sẽ không tạo trùng đối tượng đã tồn tại.

#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using System.IO;

public static class SceneSetupUtility
{
    [MenuItem("Tools/Scene Setup/Create Gameplay Scene Skeleton")] 
    public static void CreateGameplaySkeleton()
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();

        // 1. Root parents
        var root = GetOrCreate("_GameRoot");
        var systemsRoot = GetOrCreate("Systems", root.transform);
        var gameplayRoot = GetOrCreate("Gameplay", root.transform);
        var uiRoot = GetOrCreate("UI", root.transform);
        var camerasRoot = GetOrCreate("Cameras", root.transform);

        // 2. Core singletons / systems
        EnsureComponent<GameManager>(GetOrCreate("GameManager", systemsRoot.transform));
        EnsureComponent<PathfindingManager>(GetOrCreate("PathfindingManager", systemsRoot.transform));
        EnsureComponent<BuildingRegistry>(GetOrCreate("BuildingRegistry", systemsRoot.transform));
        EnsureComponent<BulletPool>(GetOrCreate("ProjectilePool", systemsRoot.transform));
        EnsureComponent<AudioService>(GetOrCreate("AudioService", systemsRoot.transform));

        // 3. Player spawn placeholder
        var playerSpawn = GetOrCreate("PlayerSpawn", gameplayRoot.transform);
        if (playerSpawn.GetComponent<BoxCollider2D>() == null)
        {
            var col = playerSpawn.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.5f, 1.5f);
        }

        // 4. Enemy spawn point sample
        var spawnPointsParent = GetOrCreate("SpawnPoints", gameplayRoot.transform);
        if (spawnPointsParent.GetComponent<SpawnPoint>() == null)
        {
            // Optional: leave empty; user adds SpawnPoint(s) manually
        }

        // 5. UI Canvas + EventSystem + HUD
        var canvasGO = GetOrCreate("Canvas", uiRoot.transform);
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGO.AddComponent<CanvasScaler>();
            canvasGO.AddComponent<GraphicRaycaster>();
        }
        if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            es.transform.SetParent(uiRoot.transform);
        }
        EnsureComponent<HUDManager>(GetOrCreate("HUD", canvasGO.transform));

        // 6. Camera rig
        Camera mainCam = Object.FindObjectOfType<Camera>();
        if (mainCam == null)
        {
            var camGO = new GameObject("MainCamera");
            Undo.RegisterCreatedObjectUndo(camGO, "Create Camera");
            mainCam = camGO.AddComponent<Camera>();
            camGO.tag = "MainCamera";
            camGO.transform.SetParent(camerasRoot.transform);
            EnsureComponent<CameraController>(camGO);
        }

        // 7. Event Channels & default ScriptableObjects
        CreateDefaultEventAssets();

        // 8. Optional: basic lighting (2D) marker
        if (GameObject.FindObjectOfType<UnityEngine.Rendering.Universal.Light2D>() == null)
        {
            // Skip automatic creation to avoid URP dependency issues if pipeline not loaded.
        }

        Undo.CollapseUndoOperations(group);
        Debug.Log("[SceneSetupUtility] Gameplay scene skeleton ensured.");
    }

    private static GameObject GetOrCreate(string name, Transform parent = null)
    {
        var existing = GameObject.Find(name);
        if (existing != null) return existing;
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        return go;
    }

    private static T EnsureComponent<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        if (c == null)
        {
            c = Undo.AddComponent<T>(go);
        }
        return c;
    }

    // ------------------ Asset Helpers ------------------
    private static void CreateDefaultEventAssets()
    {
        const string root = "Assets/Resources/Events";
        EnsureFolder(root);
        CreateAssetIfNotExists<ResourceChangedEvent>(root, "ResourceChangedEvent.asset");
        CreateAssetIfNotExists<HealthChangedEvent>(root, "HealthChangedEvent.asset");
        CreateAssetIfNotExists<WaveProgressEvent>(root, "WaveProgressEvent.asset");
        AssetDatabase.SaveAssets();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static void CreateAssetIfNotExists<T>(string folder, string fileName) where T : ScriptableObject
    {
        string fullPath = Path.Combine(folder, fileName).Replace("\\", "/");
        if (AssetDatabase.LoadAssetAtPath<T>(fullPath) != null) return;
        var asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, fullPath);
        Debug.Log($"[SceneSetupUtility] Created asset: {fullPath}");
    }
}

#endif
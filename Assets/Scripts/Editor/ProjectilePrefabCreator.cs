#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;

public static class ProjectilePrefabCreator
{
    private const string PrefabFolder = "Assets/Prefabs/Projectiles";
    private const string MaterialFolder = "Assets/Materials";

    [MenuItem("Tools/Projectiles/Create Straight Projectile Prefab")]
    public static void CreateStraightProjectilePrefab()
    {
        CreateProjectilePrefab("StraightProjectile", typeof(StraightProjectile));
    }

    [MenuItem("Tools/Projectiles/Create Homing Projectile Prefab")]
    public static void CreateHomingProjectilePrefab()
    {
        CreateProjectilePrefab("HomingProjectile", typeof(HomingProjectile));
    }

    private static void CreateProjectilePrefab(string baseName, System.Type scriptType)
    {
        EnsureFolder(PrefabFolder);
        EnsureFolder(MaterialFolder);

        string prefabPath = AssetDatabase.GenerateUniqueAssetPath(Path.Combine(PrefabFolder, baseName + ".prefab"));

        GameObject go = new GameObject(baseName);
        try
        {
            // Sprite
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            TryAssignSortingLayer(sr, "Projectiles");

            // Physics
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.12f;

            // Script
            go.AddComponent(scriptType);

            // Trail
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.35f;
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.18f),
                new Keyframe(0.6f, 0.10f),
                new Keyframe(1f, 0f)
            );
            trail.colorGradient = BuildGradient(
                new Color(1f, 0.65f, 0.20f, 1f),
                new Color(1f, 0.85f, 0.55f, 0.4f),
                new Color(1f, 0.9f, 0.75f, 0f)
            );
            trail.material = GetOrCreateTrailMaterial();

            // Particle System (sub object for clarity)
            var psRoot = new GameObject("Particles");
            psRoot.transform.SetParent(go.transform);
            psRoot.transform.localPosition = Vector3.zero;
            var ps = psRoot.AddComponent<ParticleSystem>();
            ConfigureParticleSystem(ps);

            // Save Prefab
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(prefab);
            Debug.Log($"[ProjectilePrefabCreator] Created prefab: {prefabPath}");
        }
        finally
        {
            GameObject.DestroyImmediate(go);
        }
    }

    private static void ConfigureParticleSystem(ParticleSystem ps)
    {
        var main = ps.main;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.28f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
        main.startRotation = 0f;
        main.maxParticles = 50;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.playOnAwake = true;
        main.loop = true;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 4f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.02f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = BuildGradient(
            new Color(1f, 0.7f, 0.25f, 0.9f),
            new Color(1f, 0.8f, 0.45f, 0.5f),
            new Color(1f, 0.9f, 0.75f, 0f)
        );
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(1f, 0f)
        ));

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingOrder = 11;
        renderer.material = GetOrCreateParticleMaterial();
    }

    private static Material GetOrCreateTrailMaterial()
    {
        string matPath = Path.Combine(MaterialFolder, "ProjectileTrail.mat");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null) return mat;

        // Prefer a shader that fully supports vertex colors for TrailRenderer gradients.
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        mat = new Material(shader)
        {
            name = "ProjectileTrail"
        };

        // Ensure base color = white so gradient tint shows (some shaders multiply vertex color by base color)
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    private static Material GetOrCreateParticleMaterial()
    {
        string matPath = Path.Combine(MaterialFolder, "ProjectileParticle.mat");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        mat = new Material(shader)
        {
            name = "ProjectileParticle"
        };
        mat.SetColor("_BaseColor", Color.white);
        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    private static Gradient BuildGradient(Color a, Color b, Color c)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 0.5f), new GradientColorKey(c, 1f) },
            new[] { new GradientAlphaKey(a.a, 0f), new GradientAlphaKey(b.a, 0.5f), new GradientAlphaKey(c.a, 1f) }
        );
        return g;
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

    private static void TryAssignSortingLayer(Renderer r, string layerName)
    {
        // Cannot programmatically create sorting layer; only assign if exists
        foreach (var layer in GetSortingLayerNames())
        {
            if (layer == layerName)
            {
                r.sortingLayerName = layerName;
                return;
            }
        }
    }

    // Reflection to get sorting layer names (editor only)
    private static string[] GetSortingLayerNames()
    {
        var internalEditorUtilityType = typeof(UnityEditorInternal.InternalEditorUtility);
        var property = internalEditorUtilityType.GetProperty("sortingLayerNames", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        return (string[])property.GetValue(null, new object[0]);
    }
}

#endif
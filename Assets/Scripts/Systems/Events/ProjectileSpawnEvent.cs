using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Events/ProjectileSpawnEvent", fileName = "ProjectileSpawnEvent")]
public class ProjectileSpawnEvent : ScriptableObject
{
    public UnityEvent<Vector3, GameObject, Vector3, Transform> OnEvent; // position, prefab, direction, target
    // Track listeners added at runtime (UnityEvent.GetPersistentEventCount() only counts inspector-wired listeners)
    [SerializeField, Tooltip("Debug: number of runtime listeners currently subscribed")] private int runtimeListenerCount = 0;

    public void Raise(Vector3 position, GameObject prefab, Vector3 direction, Transform target)
    {
        if (OnEvent != null) OnEvent.Invoke(position, prefab, direction, target);
    }

    public bool HasListeners()
    {
        bool hasPersistent = OnEvent != null && OnEvent.GetPersistentEventCount() > 0;
        return hasPersistent || runtimeListenerCount > 0;
    }

    // Helpers to be called by systems that subscribe/unsubscribe at runtime
    public void RegisterRuntimeListener()
    {
        runtimeListenerCount = Mathf.Max(0, runtimeListenerCount + 1);
    }

    public void UnregisterRuntimeListener()
    {
        runtimeListenerCount = Mathf.Max(0, runtimeListenerCount - 1);
    }
}

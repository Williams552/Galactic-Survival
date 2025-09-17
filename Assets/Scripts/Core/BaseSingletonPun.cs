using UnityEngine;
using Photon.Pun;

// Generic MonoBehaviourPun singleton for Photon-based scripts
public class BaseSingletonPun<T> : MonoBehaviourPun where T : MonoBehaviourPun
{
    public static T Instance { get; private set; }

    protected virtual void Awake()
    {
        if (Instance == null)
        {
            Instance = this as T;
            DontDestroyOnLoad(gameObject);
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    protected virtual void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}

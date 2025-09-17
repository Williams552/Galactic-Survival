using UnityEngine;
using Photon.Pun;

public class PhotonViewDebugger : MonoBehaviour
{
    [Tooltip("Delay (seconds) before logging views. Give time to join room and instantiate.")]
    public float delay = 1f;

    void Start()
    {
        Invoke(nameof(LogPhotonViews), delay);
    }

    public void LogPhotonViews()
    {
        var views = FindObjectsOfType<PhotonView>();
        Debug.Log($"PhotonViewDebugger: Found {views.Length} PhotonViews in scene.");
        foreach (var v in views)
        {
            var owner = v.Owner != null ? $"{v.Owner.NickName}(#{v.OwnerActorNr})" : "null";
            Debug.Log($"PV: ViewID={v.ViewID} Owner={owner} GO={v.gameObject.name} isMine={v.IsMine}");
        }
    }
}

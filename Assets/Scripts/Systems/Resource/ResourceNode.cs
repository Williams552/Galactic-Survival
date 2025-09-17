using Photon.Pun;
using UnityEngine;

public class ResourceNode : MonoBehaviour
{
    public int resourceAmount = 100;
    public int resourcePerHarvest = 10;
    private PhotonView photonView;

    private void Start()
    {
        photonView = GetComponent<PhotonView>();  // Initialize PhotonView
        if (photonView == null)
        {
            Debug.LogWarning($"[ResourceNode] No PhotonView found on '{name}'. Photon features (IsMine/RPC) will be unavailable.");
        }
    }

    private void OnMouseOver()
    {
        if (Input.GetKeyDown(KeyCode.E))
        {

            // If this client is the MasterClient, perform authoritative harvest immediately
            if (Photon.Pun.PhotonNetwork.IsMasterClient)
            {
                MasterProcessHarvest(Photon.Pun.PhotonNetwork.LocalPlayer.ActorNumber);
            }
            else
            {
                // Otherwise send a request to MasterClient to perform the harvest
                photonView.RPC("RPC_RequestHarvest", RpcTarget.MasterClient, Photon.Pun.PhotonNetwork.LocalPlayer.ActorNumber);
            }
        }
    }

    // MasterClient-only: perform authoritative harvest and broadcast results
    private void MasterProcessHarvest(int requestingActorNumber)
    {
        if (resourceAmount <= 0) return;

        int harvestAmount = Mathf.Min(resourcePerHarvest, resourceAmount);
        resourceAmount -= harvestAmount;
        bool shouldDeactivate = resourceAmount <= 0;

        // Broadcast updated amount and grant to the requesting player (actorNumber)
        photonView.RPC("RPC_GrantAndUpdate", RpcTarget.All, resourceAmount, shouldDeactivate, harvestAmount, requestingActorNumber);
    }

    [PunRPC]
    private void RPC_RequestHarvest(int actorNumber)
    {
        // Only MasterClient should process requests
        if (!Photon.Pun.PhotonNetwork.IsMasterClient) return;
        MasterProcessHarvest(actorNumber);
    }

    // Runs on all clients: update local amount, deactivate if needed, and credit resources to the requesting player locally
    [PunRPC]
    private void RPC_GrantAndUpdate(int newAmount, bool deactivate, int grantedAmount, int actorNumber)
    {
        resourceAmount = newAmount;
        if (deactivate)
        {
            gameObject.SetActive(false);
        }

        // If this client owns the requesting player, grant the resources locally
        if (Photon.Pun.PhotonNetwork.LocalPlayer != null && Photon.Pun.PhotonNetwork.LocalPlayer.ActorNumber == actorNumber)
        {
            var localInv = PlayerInventory.GetLocal();
            if (localInv != null)
            {
                localInv.AddResource(grantedAmount);
            }
            else
            {
                Debug.LogWarning("[ResourceNode] Grant received but local PlayerInventory was not found.");
            }
        }
    }

    [PunRPC]
    void UpdateResourceNode(int newAmount)
    {
        resourceAmount = newAmount;  // Update resource on all clients
    }

    [PunRPC]
    void UpdateResourceNodeAndDeactivate(int newAmount, bool deactivate)
    {
        resourceAmount = newAmount;
        if (deactivate)
        {
            // Deactivate the GameObject so it no longer receives input or renders
            gameObject.SetActive(false);
        }
    }
}

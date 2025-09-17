using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using System.Linq;

public class LobbyPanel : MonoBehaviour
{
    [SerializeField] private Transform playersContent;
    [SerializeField] private Transform roomsContent;
    [SerializeField] private GameObject roomItemPrefab;
    [SerializeField] private Button createRoomButton;

    private MainMenuManager mainMenuManager;
    private List<RoomInfo> roomList = new List<RoomInfo>();

    void Start()
    {
        mainMenuManager = FindObjectOfType<MainMenuManager>();
        createRoomButton.onClick.AddListener(OnCreateRoom);
    }

    public void UpdatePlayersInLobby()
    {
        // Xóa các item cũ
        foreach (Transform child in playersContent)
        {
            Destroy(child.gameObject);
        }

        // Lấy danh sách tên người chơi
        var playerNames = PhotonNetwork.PlayerList.Select(p => p.NickName).ToList();

        // Hiển thị tên lên UI
        foreach (var name in playerNames)
        {
            GameObject playerItem = new GameObject("PlayerName");
            playerItem.transform.SetParent(playersContent);
            var text = playerItem.AddComponent<TMPro.TextMeshProUGUI>();
            text.text = name;
        }

    }

    public void UpdateRoomsList(List<RoomInfo> rooms)
    {
        roomList = rooms;

        // Clear existing
        foreach (Transform child in roomsContent)
        {
            Destroy(child.gameObject);
        }

        if (roomItemPrefab == null)
        {
            Debug.LogWarning("RoomItemPrefab is not assigned in LobbyPanel");
            return;
        }

        // Create room items
        foreach (RoomInfo room in roomList)
        {
            if (room.RemovedFromList) continue;

            GameObject roomItem = Instantiate(roomItemPrefab, roomsContent);
            TextMeshProUGUI roomNameText = roomItem.GetComponentInChildren<TextMeshProUGUI>();
            if (roomNameText != null)
            {
                roomNameText.text = $"{room.Name} ({room.PlayerCount}/{room.MaxPlayers})";
            }
            Button joinButton = roomItem.GetComponentInChildren<Button>();
            if (joinButton != null)
            {
                joinButton.onClick.AddListener(() => OnJoinRoom(room.Name));
            }
        }
    }

    private void OnCreateRoom()
    {
        mainMenuManager.ShowCreateRoomPanel();
    }

    private void OnJoinRoom(string roomName)
    {
        PhotonNetwork.JoinRoom(roomName);
    }
}
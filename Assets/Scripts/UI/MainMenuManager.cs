using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;

public class MainMenuManager : MonoBehaviourPunCallbacks
{
    [Header("Panels")]
    [SerializeField] private GameObject panelNameInput;
    [SerializeField] private GameObject panelLobby;
    [SerializeField] private GameObject panelCreateRoom;

    private NameInputPanel nameInputPanel;
    private LobbyPanel lobbyPanel;
    private CreateRoomPanel createRoomPanel;

    void Start()
    {
        // Initialize Photon
        PhotonNetwork.ConnectUsingSettings();

        // Get panel scripts
        nameInputPanel = panelNameInput.GetComponent<NameInputPanel>();
        lobbyPanel = panelLobby.GetComponent<LobbyPanel>();
        createRoomPanel = panelCreateRoom.GetComponent<CreateRoomPanel>();

        // Setup UI
        ShowPanel(panelNameInput);
    }

    public override void OnConnectedToMaster()
    {
        Debug.Log("Connected to Photon Master Server");
        PhotonNetwork.JoinLobby();
    }

    public override void OnJoinedLobby()
    {
        Debug.Log("Joined Lobby");
    }

    public override void OnRoomListUpdate(List<RoomInfo> roomList)
    {
        lobbyPanel.UpdateRoomsList(roomList);
    }

    public void ShowPanel(GameObject panel)
    {
        panelNameInput.SetActive(panel == panelNameInput);
        panelLobby.SetActive(panel == panelLobby);
        panelCreateRoom.SetActive(panel == panelCreateRoom);
    }

    public void ShowLobbyPanel()
    {
        ShowPanel(panelLobby);
        lobbyPanel.UpdatePlayersInLobby();
    }

    public void ShowCreateRoomPanel()
    {
        ShowPanel(panelCreateRoom);
    }

    public override void OnJoinedRoom()
    {
        Debug.Log($"Joined room: {PhotonNetwork.CurrentRoom.Name}");
        // Pause message queue to avoid ownership events for old PhotonViews
        PhotonNetwork.IsMessageQueueRunning = false;
        // Load the game scene
        string mapName = (string)PhotonNetwork.CurrentRoom.CustomProperties["map"];
        UnityEngine.SceneManagement.SceneManager.LoadScene(mapName);
    }

    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"Create room failed: {message}");
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"Join room failed: {message}");
    }
}
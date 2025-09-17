using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;

public class CreateRoomPanel : MonoBehaviour
{
    [SerializeField] private TMP_InputField roomNameInputField;
    [SerializeField] private TMP_Dropdown mapDropdown;
    [SerializeField] private Button okButton;
    [SerializeField] private Button cancelButton;

    private MainMenuManager mainMenuManager;

    void Start()
    {
        mainMenuManager = FindObjectOfType<MainMenuManager>();
        okButton.onClick.AddListener(OnOK);
        cancelButton.onClick.AddListener(OnCancel);

        // Populate map dropdown
        PopulateMapDropdown();
    }

    private void PopulateMapDropdown()
    {
        mapDropdown.ClearOptions();
        List<TMP_Dropdown.OptionData> options = new List<TMP_Dropdown.OptionData>();
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings; i++)
        {
            string scenePath = UnityEngine.SceneManagement.SceneUtility.GetScenePathByBuildIndex(i);
            string sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            // Only include scenes in Maps folder, exclude menu scenes
            if (scenePath.Contains("/Maps/"))
            {
                options.Add(new TMP_Dropdown.OptionData(sceneName));
            }
        }
        mapDropdown.AddOptions(options);
    }

    private void OnOK()
    {
        string roomName = roomNameInputField.text.Trim();
        if (string.IsNullOrEmpty(roomName))
        {
            Debug.LogWarning("Room name cannot be empty");
            return;
        }

        RoomOptions roomOptions = new RoomOptions();
        roomOptions.MaxPlayers = 4; // Default
        roomOptions.CustomRoomProperties = new ExitGames.Client.Photon.Hashtable();
        roomOptions.CustomRoomProperties["map"] = mapDropdown.options[mapDropdown.value].text;

        PhotonNetwork.CreateRoom(roomName, roomOptions, TypedLobby.Default);
    }

    private void OnCancel()
    {
        mainMenuManager.ShowLobbyPanel();
    }
}
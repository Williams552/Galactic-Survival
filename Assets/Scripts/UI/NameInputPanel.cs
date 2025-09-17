using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;

public class NameInputPanel : MonoBehaviour
{
    [SerializeField] private TMP_InputField nameInputField;
    [SerializeField] private Button confirmButton;

    private MainMenuManager mainMenuManager;

    void Start()
    {
        mainMenuManager = FindObjectOfType<MainMenuManager>();
        confirmButton.onClick.AddListener(OnConfirm);
    }

    private void OnConfirm()
    {
        string playerName = nameInputField.text.Trim();
        if (string.IsNullOrEmpty(playerName))
        {
            Debug.LogWarning("Player name cannot be empty");
            return;
        }

        // Check if name exists in current players (simplified check)
        // In Photon, we can't easily check all players, so just set the name
        PhotonNetwork.LocalPlayer.NickName = playerName;

        // Transition to lobby
        mainMenuManager.ShowLobbyPanel();
    }
}
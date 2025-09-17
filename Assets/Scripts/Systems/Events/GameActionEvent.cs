using UnityEngine;
using UnityEngine.Events;

public enum GameAction
{
    HideCountdown,
    ShowVictory,
    ShowDefeat,
    RestartLevel,
    ReturnToMenu
}

[CreateAssetMenu(menuName = "Events/GameActionEvent", fileName = "GameActionEvent")]
public class GameActionEvent : ScriptableObject
{
    public UnityEvent<GameAction> OnEvent;

    public void Raise(GameAction action)
    {
        if (OnEvent != null) OnEvent.Invoke(action);
    }
}

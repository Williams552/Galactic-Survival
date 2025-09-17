using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Events/CountdownEvent", fileName = "CountdownEvent")]
public class CountdownEvent : ScriptableObject
{
    public UnityEvent<float> OnEvent; // countdown seconds remaining

    public void Raise(float seconds)
    {
        if (OnEvent != null) OnEvent.Invoke(seconds);
    }
}

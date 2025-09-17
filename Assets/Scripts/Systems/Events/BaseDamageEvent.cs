using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Events/BaseDamageEvent", fileName = "BaseDamageEvent")]
public class BaseDamageEvent : ScriptableObject
{
    public UnityEvent<int> OnEvent; // damage amount

    public void Raise(int damage)
    {
        if (OnEvent != null) OnEvent.Invoke(damage);
    }
}

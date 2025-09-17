using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Events/HealthChangedEvent", fileName = "HealthChangedEvent")]
public class HealthChangedEvent : ScriptableObject
{
	public UnityEvent<int,int> OnEvent; // current, max

	public void Raise(int current, int max)
	{
		if (OnEvent != null) OnEvent.Invoke(current, max);
	}
}


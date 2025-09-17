using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Events/ResourceChangedEvent", fileName = "ResourceChangedEvent")]
public class ResourceChangedEvent : ScriptableObject
{
	public UnityEvent<int> OnEvent;

	public void Raise(int value)
	{
		if (OnEvent != null) OnEvent.Invoke(value);
	}
}


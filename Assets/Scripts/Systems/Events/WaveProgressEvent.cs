using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Events/WaveProgressEvent", fileName = "WaveProgressEvent")]
public class WaveProgressEvent : ScriptableObject
{
	public UnityEvent<int,int> OnEvent; // currentWave, remaining

	public void Raise(int currentWave, int remaining)
	{
		if (OnEvent != null) OnEvent.Invoke(currentWave, remaining);
	}
}


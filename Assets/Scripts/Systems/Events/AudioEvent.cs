using UnityEngine;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Events/AudioEvent", fileName = "AudioEvent")]
public class AudioEvent : ScriptableObject
{
    public UnityEvent<AudioClip> OnEvent; // audio clip to play

    public void Raise(AudioClip clip)
    {
        if (OnEvent != null) OnEvent.Invoke(clip);
    }
}

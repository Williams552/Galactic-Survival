using UnityEngine;

/// <summary>
/// Centralized audio service for one-shot SFX and global music control.
/// Non-positional one-shot SFX should be played through this service.
/// Positional (3D) audio should still use local AudioSource on the GameObject.
/// </summary>
public class AudioService : BaseSingleton<AudioService>
{
    [SerializeField] private AudioSource sfxAudioSource; // single global audio source for SFX
    [SerializeField] private AudioSource musicAudioSource; // background music source

    protected override void Awake()
    {
        base.Awake();
        if (sfxAudioSource == null)
        {
            GameObject go = new GameObject("AudioService_SFX");
            go.transform.parent = transform;
            sfxAudioSource = go.AddComponent<AudioSource>();
            sfxAudioSource.playOnAwake = false;
        }
        if (musicAudioSource == null)
        {
            GameObject go = new GameObject("AudioService_Music");
            go.transform.parent = transform;
            musicAudioSource = go.AddComponent<AudioSource>();
            musicAudioSource.loop = true;
            musicAudioSource.playOnAwake = false;
        }
    }

    public void PlaySFX(AudioClip clip, float volume = 1f)
    {
        if (clip == null || sfxAudioSource == null) return;
        sfxAudioSource.PlayOneShot(clip, volume);
    }

    public void PlayMusic(AudioClip clip, float volume = 1f)
    {
        if (musicAudioSource == null) return;
        musicAudioSource.clip = clip;
        musicAudioSource.volume = volume;
        musicAudioSource.Play();
    }

    public void StopMusic()
    {
        if (musicAudioSource == null) return;
        musicAudioSource.Stop();
    }
}

using UnityEngine;

public interface ILearningAudio
{
    bool IsVoicePlaying { get; }
    void PlaySfx(AudioClip clip, float volume = 1f);
    float PlayVoice(AudioClip clip);
    void StopVoice();
}

internal sealed class LearningAudio : ILearningAudio
{
    private readonly AudioSource voiceSource;
    private readonly AudioSource sfxSource;

    public static void Prepare(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
    }

    public LearningAudio(GameObject host)
    {
        voiceSource = host.AddComponent<AudioSource>();
        voiceSource.playOnAwake = false;
        sfxSource = host.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
    }

    private bool SoundAllowed => GlobalSoundManager.Instance == null || GlobalSoundManager.Instance.SoundEnabled;
    private float SoundVolume => GlobalSoundManager.Instance != null ? GlobalSoundManager.Instance.SoundVolume : 1f;

    public void PlaySfx(AudioClip clip, float volume = 1f)
    {
        if (clip == null || !SoundAllowed) return;
        if (GlobalSoundManager.Instance != null)
        {
            GlobalSoundManager.Instance.PlaySfx(clip, volume);
            return;
        }

        sfxSource.PlayOneShot(clip, volume);
    }

    /// <summary>Plays a letter/number voice clip, cutting off the previous one. Returns its length in seconds.</summary>
    public float PlayVoice(AudioClip clip)
    {
        if (clip == null || voiceSource == null) return 0f;
        voiceSource.Stop();
        if (!SoundAllowed) return clip.length;
        voiceSource.volume = SoundVolume;
        voiceSource.clip = clip;
        voiceSource.Play();
        return clip.length;
    }

    public void StopVoice()
    {
        if (voiceSource != null) voiceSource.Stop();
    }

    public bool IsVoicePlaying => voiceSource != null && voiceSource.isPlaying;
}

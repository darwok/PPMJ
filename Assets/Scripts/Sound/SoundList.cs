using UnityEngine;
using UnityEngine.Audio;
using DG.Tweening;
using System.Collections.Generic;

public class SoundList : MonoBehaviour
{
    public static SoundList Instance { get; private set; }

    [SerializeField] private Sound[] soundList;
    private Dictionary<string, Sound> soundDictionary = new Dictionary<string, Sound>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeSounds();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void InitializeSounds()
    {
        soundDictionary.Clear();
        if (soundList == null) return;

        foreach (var sound in soundList)
        {
            if (sound == null || string.IsNullOrEmpty(sound.audioName)) continue;

            AudioSource source = gameObject.AddComponent<AudioSource>();
            sound.SetAudioSource(source);
            soundDictionary[sound.audioName] = sound;
        }
    }

    public bool HasSound(string audioName)
    {
        if (string.IsNullOrEmpty(audioName)) return false;
        return soundDictionary.TryGetValue(audioName, out Sound s) && s != null && s.clip != null;
    }

    /// <summary>
    /// Reproduce un sonido desde el AudioManager persistente (nunca se corta aunque se destruya el GameObject que lo llamó).
    /// </summary>
    public void PlaySound(string audioName)
    {
        if (string.IsNullOrEmpty(audioName)) return;
        if (soundDictionary.TryGetValue(audioName, out Sound sound) && sound.clip != null && sound.source != null)
        {
            if (sound.loop)
            {
                if (!sound.source.isPlaying)
                {
                    sound.source.volume = sound.volume;
                    sound.source.Play();
                }
            }
            else
            {
                sound.source.pitch = sound.pitch;
                sound.source.PlayOneShot(sound.clip, sound.volume);
            }
        }
    }

    /// <summary>
    /// Reproduce un SFX con variación aleatoria de pitch para evitar fatiga auditiva (disparos, impactos, zombies).
    /// </summary>
    public void PlaySoundRandomPitch(string audioName, float minPitch = 0.88f, float maxPitch = 1.12f)
    {
        if (string.IsNullOrEmpty(audioName)) return;
        if (soundDictionary.TryGetValue(audioName, out Sound sound) && sound.clip != null && sound.source != null)
        {
            sound.source.pitch = Random.Range(minPitch, maxPitch);
            sound.source.PlayOneShot(sound.clip, sound.volume);
        }
    }

    /// <summary>
    /// Elige aleatoriamente uno de varios nombres de sonido (ej. Shot1T/2T/3T, Shrapnel1..6, ZombieGroan/Talk/Scream).
    /// </summary>
    public void PlayRandomSound(string[] audioNames, float minPitch = 0.92f, float maxPitch = 1.08f)
    {
        if (audioNames == null || audioNames.Length == 0) return;
        string chosen = audioNames[Random.Range(0, audioNames.Length)];
        PlaySoundRandomPitch(chosen, minPitch, maxPitch);
    }

    /// <summary>
    /// Reproduce un sonido en una posición 3D creando un objeto temporal independiente que se destruye al terminar el clip.
    /// </summary>
    public void PlaySoundAtPosition(string audioName, Vector3 position, float spatialBlend = 0.7f, float minPitch = 0.95f, float maxPitch = 1.05f)
    {
        if (string.IsNullOrEmpty(audioName)) return;
        if (soundDictionary.TryGetValue(audioName, out Sound sound) && sound.clip != null)
        {
            GameObject tempGO = new GameObject($"SFX_{audioName}");
            tempGO.transform.position = position;

            AudioSource tempSource = tempGO.AddComponent<AudioSource>();
            tempSource.clip = sound.clip;
            tempSource.volume = sound.volume;
            tempSource.pitch = Random.Range(minPitch, maxPitch);
            tempSource.outputAudioMixerGroup = sound.mixer;
            tempSource.spatialBlend = spatialBlend;
            tempSource.minDistance = 4f;
            tempSource.maxDistance = 35f;
            tempSource.rolloffMode = AudioRolloffMode.Linear;

            tempSource.Play();
            Destroy(tempGO, sound.clip.length / Mathf.Max(0.1f, tempSource.pitch));
        }
    }

    /// <summary>
    /// Inicia un sonido en loop solo si no está sonando ya (útil para Train, FastTrain, LavaLoop, WaterLoop).
    /// </summary>
    public void PlayLoopIfNotPlaying(string audioName, float fadeInTime = 0.15f)
    {
        if (string.IsNullOrEmpty(audioName)) return;
        if (soundDictionary.TryGetValue(audioName, out Sound sound) && sound.clip != null && sound.source != null)
        {
            if (sound.source.isPlaying) return;

            sound.source.DOKill();
            sound.source.loop = true;
            if (fadeInTime > 0f)
            {
                sound.source.volume = 0f;
                sound.source.Play();
                sound.source.DOFade(sound.volume, fadeInTime).SetUpdate(true);
            }
            else
            {
                sound.source.volume = sound.volume;
                sound.source.Play();
            }
        }
    }

    /// <summary>
    /// Detiene un loop suavemente con fade-out (útil al dejar de disparar lanzallamas/agua o al cambiar de velocidad de tren).
    /// </summary>
    public void StopLoopWithFade(string audioName, float fadeOutTime = 0.2f)
    {
        if (string.IsNullOrEmpty(audioName)) return;
        if (soundDictionary.TryGetValue(audioName, out Sound sound) && sound.source != null && sound.source.isPlaying)
        {
            sound.source.DOKill();
            if (fadeOutTime > 0f)
            {
                sound.source.DOFade(0f, fadeOutTime).SetUpdate(true).OnComplete(() =>
                {
                    if (sound.source != null) sound.source.Stop();
                });
            }
            else
            {
                sound.source.Stop();
            }
        }
    }

    /// <summary>
    /// Transición suave entre dos loops (ej. Train <-> FastTrain al presionar Q).
    /// </summary>
    public void CrossfadeLoop(string fromName, string toName, float fadeTime = 0.45f)
    {
        StopLoopWithFade(fromName, fadeTime);
        PlayLoopIfNotPlaying(toName, fadeTime);
    }

    public void StopSound(string audioName)
    {
        if (string.IsNullOrEmpty(audioName)) return;
        if (soundDictionary.TryGetValue(audioName, out Sound sound) && sound.source != null)
        {
            sound.source.DOKill();
            sound.source.Stop();
        }
    }

    public void StopAllSounds()
    {
        foreach (var sound in soundDictionary.Values)
        {
            if (sound != null && sound.source != null)
            {
                sound.source.DOKill();
                sound.source.Stop();
            }
        }
    }

    public void SoundFadeIn(string audioName, float fadeTime, float delay = 0f)
    {
        if (string.IsNullOrEmpty(audioName)) return;
        if (soundDictionary.TryGetValue(audioName, out Sound sound) && sound.clip != null && sound.source != null)
        {
            sound.source.DOKill();
            sound.source.volume = 0f;
            sound.source.Play();
            sound.source.DOFade(sound.volume, fadeTime).SetUpdate(true).SetDelay(delay);
        }
    }

    public float GetClipDuration(string audioName)
    {
        if (string.IsNullOrEmpty(audioName)) return 0f;
        if (soundDictionary.TryGetValue(audioName, out Sound sound) && sound.clip != null)
        {
            return sound.clip.length;
        }
        return 0f;
    }
}

[System.Serializable]
public class Sound
{
    public string audioName;
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1f;
    [Range(0.1f, 3f)] public float pitch = 1f;
    public bool loop = false;
    public AudioMixerGroup mixer;

    [HideInInspector] public AudioSource source;

    public void SetAudioSource(AudioSource audioSource)
    {
        source = audioSource;
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.outputAudioMixerGroup = mixer;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
    }
}
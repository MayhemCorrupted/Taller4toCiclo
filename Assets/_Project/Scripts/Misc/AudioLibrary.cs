using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.Audio;
public enum AudioMixerBus
{
    SFX,
    Environment,
    Music,
    Misc,
}
[Serializable] public class SoundEntry
{
    [Tooltip("Identificador único del sonido (ej: FootstepWalk, LightAttack, BlockHit, Dodge).")]
    public string soundId;
    [Tooltip("AudioSource dedicado para esta categoría (evita que los sonidos se solapen o corten entre sí).")]
    public AudioSource targetSource;
    [Tooltip("Lista de clips posibles. Si hay más de 1, se elegirá uno aleatorio sin repetir el anterior.")]
    public AudioClip[] clips;
    [Range(0f, 1.5f)]
    public float volume = 1f;
    [Range(0.5f, 1.5f)]
    public float minPitch = 0.96f;
    [Range(0.5f, 1.5f)]
    public float maxPitch = 1.04f;
    [Tooltip("Si está activo, detiene el clip anterior de este AudioSource antes de reproducir el nuevo. Si es falso, usa PlayOneShot.")]
    public bool interruptPrevious = false;
    [NonSerialized] public int lastPlayedIndex = -1;
}
public class AudioLibrary : MonoBehaviour
{
    [Header("Enrutamiento al AudioManager")]
    [Tooltip("Bus del AudioMixer al que se conectarán automáticamente todos los AudioSources de esta librería.")]
    [SerializeField] private AudioMixerBus _defaultMixerBus = AudioMixerBus.SFX;
    [Tooltip("Actívalo si esta librería se usará en botones/menús UI que deben sonar incluso cuando el juego está en pausa.")]
    [SerializeField] private bool _ignoreListenerPause = false;
    [Header("Librería de Audios y AudioSources")]
    [SerializeField] private List<SoundEntry> _soundEntries = new();
    private readonly Dictionary<string, SoundEntry> _soundLookup = new(StringComparer.OrdinalIgnoreCase);
    public List<SoundEntry> Entries => _soundEntries;
    private void Awake()
    {
        RebuildLookup();
    }
    private void Start()
    {
        RouteSourcesToMixer();
    }
    public void RebuildLookup()
    {
        _soundLookup.Clear();

        for (int i = 0; i < _soundEntries.Count; i++)
        {
            SoundEntry entry = _soundEntries[i];
            if (entry == null || string.IsNullOrWhiteSpace(entry.soundId))
                continue;

            string key = entry.soundId.Trim();
            if (!_soundLookup.ContainsKey(key))
            {
                _soundLookup.Add(key, entry);
            }
            else
            {
                GameLogger.LogWarning($"AudioLibrary ({name}): ID de sonido duplicado '{key}'.");
            }
        }
    }
    public void RouteSourcesToMixer()
    {
        AudioMixerGroup targetGroup = ResolveMixerGroup(_defaultMixerBus);

        for (int i = 0; i < _soundEntries.Count; i++)
        {
            SoundEntry entry = _soundEntries[i];
            if (entry == null || entry.targetSource == null)
                continue;

            entry.targetSource.playOnAwake = false;
            entry.targetSource.ignoreListenerPause = _ignoreListenerPause;

            if (targetGroup != null)
            {
                entry.targetSource.outputAudioMixerGroup = targetGroup;
            }
        }
    }
    private static AudioMixerGroup ResolveMixerGroup(AudioMixerBus bus)
    {
        if (AudioManager.Instance == null)
            return null;

        return bus switch
        {
            AudioMixerBus.SFX => AudioManager.Instance.SfxMixerGroup,
            AudioMixerBus.Environment => AudioManager.Instance.EnvironmentMixerGroup,
            AudioMixerBus.Music => AudioManager.Instance.MusicMixerGroup,
            AudioMixerBus.Misc => AudioManager.Instance.MiscMixerGroup,
            _ => AudioManager.Instance.SfxMixerGroup
        };
    }
    public bool HasSound(string soundId)
    {
        if (string.IsNullOrWhiteSpace(soundId)) return false;
        return _soundLookup.TryGetValue(soundId.Trim(), out SoundEntry entry) &&
               entry.targetSource != null &&
               entry.clips != null &&
               entry.clips.Length > 0;
    }
    public void PlayDefault()
    {
        PlayByIndex(0);
    }
    public void PlayByIndex(int index)
    {
        if (index < 0 || index >= _soundEntries.Count) return;

        SoundEntry entry = _soundEntries[index];
        if (entry == null) return;

        PlayEntry(entry, 1f, forceInterrupt: entry.interruptPrevious);
    }
    public void Play(string soundId)
    {
        Play(soundId, 1f);
    }
    public void PlayOneShot(string soundId)
    {
        PlayOneShot(soundId, 1f);
    }
    public void PlayInterrupt(string soundId)
    {
        PlayInterrupt(soundId, 1f);
    }
    public void Play(string soundId, float volumeMultiplier)
    {
        if (string.IsNullOrWhiteSpace(soundId)) return;
        if (!_soundLookup.TryGetValue(soundId.Trim(), out SoundEntry entry)) return;

        PlayEntry(entry, volumeMultiplier, forceInterrupt: entry.interruptPrevious);
    }
    public void PlayOneShot(string soundId, float volumeMultiplier)
    {
        if (string.IsNullOrWhiteSpace(soundId)) return;
        if (!_soundLookup.TryGetValue(soundId.Trim(), out SoundEntry entry)) return;

        PlayEntry(entry, volumeMultiplier, forceInterrupt: false);
    }
    public void PlayInterrupt(string soundId, float volumeMultiplier)
    {
        if (string.IsNullOrWhiteSpace(soundId)) return;
        if (!_soundLookup.TryGetValue(soundId.Trim(), out SoundEntry entry)) return;

        PlayEntry(entry, volumeMultiplier, forceInterrupt: true);
    }
    public void Stop(string soundId)
    {
        if (string.IsNullOrWhiteSpace(soundId)) return;
        if (_soundLookup.TryGetValue(soundId.Trim(), out SoundEntry entry) && entry.targetSource != null)
        {
            entry.targetSource.Stop();
        }
    }
    public void StopAll()
    {
        for (int i = 0; i < _soundEntries.Count; i++)
        {
            if (_soundEntries[i]?.targetSource != null)
            {
                _soundEntries[i].targetSource.Stop();
            }
        }
    }
    private static void PlayEntry(SoundEntry entry, float volumeMultiplier, bool forceInterrupt)
    {
        if (entry == null || entry.targetSource == null || entry.clips == null || entry.clips.Length == 0)
            return;

        AudioClip clip = SelectRandomClip(entry);
        if (clip == null) return;

        float minP = Mathf.Min(entry.minPitch, entry.maxPitch);
        float maxP = Mathf.Max(entry.minPitch, entry.maxPitch);
        entry.targetSource.pitch = UnityEngine.Random.Range(minP, maxP);

        float finalVolume = Mathf.Clamp01(entry.volume * volumeMultiplier);

        if (forceInterrupt)
        {
            entry.targetSource.Stop();
            entry.targetSource.clip = clip;
            entry.targetSource.volume = finalVolume;
            entry.targetSource.Play();
        }
        else
        {
            entry.targetSource.PlayOneShot(clip, finalVolume);
        }
    }
    private static AudioClip SelectRandomClip(SoundEntry entry)
    {
        int count = entry.clips.Length;
        if (count == 1)
        {
            entry.lastPlayedIndex = 0;
            return entry.clips[0];
        }

        int chosenIndex = UnityEngine.Random.Range(0, count);
        if (chosenIndex == entry.lastPlayedIndex)
        {
            chosenIndex = (chosenIndex + 1) % count;
        }

        entry.lastPlayedIndex = chosenIndex;
        return entry.clips[chosenIndex];
    }
}

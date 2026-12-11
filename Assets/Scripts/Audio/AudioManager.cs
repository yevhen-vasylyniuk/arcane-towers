using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Звук: пул джерел для ефектів і два джерела для музики (звичайна та напружена).
    /// Статичний Play безпечно нічого не робить, якщо менеджера чи кліпу немає.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        /// <summary>Запис: ідентифікатор звуку, варіанти кліпів і гучність.</summary>
        [Serializable]
        public class SfxEntry
        {
            public SfxId id;
            public AudioClip[] clips;
            public float volume = 1f;
        }

        [SerializeField] private SfxEntry[] sfx;
        [SerializeField] private AudioClip music;
        [SerializeField] private AudioClip musicIntense;
        [SerializeField] private float musicVolume = 0.45f;
        [SerializeField] private float sfxVolume = 1f;

        private const int SfxPoolSize = 8;
        private const float MinRepeatInterval = 0.04f;
        private const float IntensePitch = 1.12f;

        /// <summary>Єдиний екземпляр у сцені.</summary>
        public static AudioManager Instance { get; private set; }

        private readonly Dictionary<SfxId, SfxEntry> lookup = new Dictionary<SfxId, SfxEntry>();
        private readonly Dictionary<SfxId, float> lastPlayTime = new Dictionary<SfxId, float>();
        private AudioSource musicA;
        private AudioSource musicB;
        private AudioSource[] sfxSources;
        private int nextSfxSource;
        private bool intense;
        private float intenseBlend; // 0 = звичайна музика, 1 = напружена

        /// <summary>Створює джерела звуку, словник ефектів і запускає музику.</summary>
        private void Awake()
        {
            Instance = this;

            musicA = CreateSource(true);
            musicB = CreateSource(true);
            sfxSources = new AudioSource[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++) sfxSources[i] = CreateSource(false);

            if (sfx != null)
                for (int i = 0; i < sfx.Length; i++)
                    if (sfx[i] != null) lookup[sfx[i].id] = sfx[i];

            if (music != null)
            {
                musicA.clip = music;
                musicA.volume = musicVolume * SoundSettings.MusicVolume;
                musicA.Play();
            }
            if (musicIntense != null)
            {
                musicB.clip = musicIntense;
                musicB.volume = 0f;
                musicB.Play();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Створює AudioSource на дочірньому об'єкті.</summary>
        private AudioSource CreateSource(bool loop)
        {
            GameObject go = new GameObject(loop ? "MusicSource" : "SfxSource");
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            return src;
        }

        /// <summary>Програє звуковий ефект (випадковий кліп, трохи змінена висота тону).</summary>
        public static void Play(SfxId id, float pitchVariation = 0.06f)
        {
            if (Instance != null) Instance.PlayInternal(id, pitchVariation);
        }

        /// <summary>Реалізація Play: перевіряє ліміт повторів, вибирає кліп і вільне джерело.</summary>
        private void PlayInternal(SfxId id, float pitchVariation)
        {
            SfxEntry entry;
            if (!lookup.TryGetValue(id, out entry)) return;
            if (entry.clips == null || entry.clips.Length == 0) return;

            float now = Time.unscaledTime;
            float last;
            if (lastPlayTime.TryGetValue(id, out last) && now - last < MinRepeatInterval) return;
            lastPlayTime[id] = now;

            AudioClip clip = entry.clips[UnityEngine.Random.Range(0, entry.clips.Length)];
            if (clip == null) return;

            AudioSource src = GetFreeSfxSource();
            src.clip = clip;
            src.volume = entry.volume * sfxVolume * SoundSettings.SfxVolume;
            src.pitch = 1f + UnityEngine.Random.Range(-pitchVariation, pitchVariation);
            src.Play();
        }

        /// <summary>Вільне джерело з пулу, а якщо всі зайняті — по колу найстаріше.</summary>
        private AudioSource GetFreeSfxSource()
        {
            for (int i = 0; i < sfxSources.Length; i++)
                if (!sfxSources[i].isPlaying) return sfxSources[i];

            AudioSource src = sfxSources[nextSfxSource];
            nextSfxSource = (nextSfxSource + 1) % sfxSources.Length;
            return src;
        }

        /// <summary>Вмикає/вимикає напружену музику (остання хвилина).</summary>
        public void SetIntense(bool value)
        {
            intense = value;
        }

        /// <summary>
        /// Плавний перехід за 1 секунду: або кросфейд на musicIntense,
        /// або (якщо її немає) прискорення основної музики до 1.12.
        /// Гучність щокадру множиться на вибір гравця з SoundSettings.
        /// </summary>
        private void Update()
        {
            float step = Time.unscaledDeltaTime; // швидкість 1 / секунду
            bool hasIntense = musicIntense != null;

            float volume = musicVolume * SoundSettings.MusicVolume;

            if (hasIntense)
            {
                intenseBlend = Mathf.MoveTowards(intenseBlend, intense ? 1f : 0f, step);
                musicA.volume = volume * (1f - intenseBlend);
                musicB.volume = volume * intenseBlend;
            }
            else
            {
                musicA.volume = volume;
                float targetPitch = intense ? IntensePitch : 1f;
                musicA.pitch = Mathf.MoveTowards(musicA.pitch, targetPitch, (IntensePitch - 1f) * step);
            }
        }
    }
}

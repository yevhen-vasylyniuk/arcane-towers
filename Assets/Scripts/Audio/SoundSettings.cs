using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Налаштування гучності, які обирає гравець: окремо музика й окремо ефекти (0..1).
    /// Значення зберігаються в PlayerPrefs, тому лишаються між сценами й запусками гри.
    /// </summary>
    public static class SoundSettings
    {
        private const string MusicKey = "volume_music";
        private const string SfxKey = "volume_sfx";

        private static bool loaded;
        private static float musicVolume = 1f;
        private static float sfxVolume = 1f;

        /// <summary>Гучність музики, яку обрав гравець (0 — тиша, 1 — повна).</summary>
        public static float MusicVolume
        {
            get { Load(); return musicVolume; }
            set { Load(); musicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, musicVolume); }
        }

        /// <summary>Гучність звукових ефектів (удари, вибухи, кліки): 0 — тиша, 1 — повна.</summary>
        public static float SfxVolume
        {
            get { Load(); return sfxVolume; }
            set { Load(); sfxVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, sfxVolume); }
        }

        /// <summary>Читає збережені значення один раз за запуск.</summary>
        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
        }
    }
}

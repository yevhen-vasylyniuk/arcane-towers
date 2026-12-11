using System;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Профіль гравця: нікнейм зберігається в PlayerPrefs, тому переживає перезапуск гри.
    /// Довжина нікнейму — від 3 до 14 символів; порожній або закороткий рядок повертає значення за замовчуванням.
    /// </summary>
    public static class PlayerProfile
    {
        public const string DefaultNickname = "Гравець";
        public const int MinLength = 3;
        public const int MaxLength = 14;

        private const string NameKey = "player_name";

        private static bool loaded;
        private static string nickname = DefaultNickname;

        /// <summary>Подія: нікнейм гравця змінився.</summary>
        public static event Action Changed;

        /// <summary>Скидає кеш і підписки при перезавантаженні домену в редакторі.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            loaded = false;
            nickname = DefaultNickname;
            Changed = null;
        }

        /// <summary>Поточний нікнейм гравця (3–14 символів, за замовчуванням "Гравець").</summary>
        public static string Nickname
        {
            get
            {
                Load();
                return nickname;
            }
            set
            {
                Load();
                string clean = Sanitize(value);
                if (clean == nickname) return;
                nickname = clean;
                PlayerPrefs.SetString(NameKey, nickname);
                PlayerPrefs.Save();
                if (Changed != null) Changed();
            }
        }

        /// <summary>Очищає рядок: прибирає пробіли по краях, обрізає до 14 символів або повертає "Гравець".</summary>
        public static string Sanitize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return DefaultNickname;
            string trimmed = raw.Replace("\n", "").Replace("\r", "").Replace("\t", " ").Trim();
            if (trimmed.Length > MaxLength) trimmed = trimmed.Substring(0, MaxLength).Trim();
            if (trimmed.Length < MinLength) return DefaultNickname;
            return trimmed;
        }

        /// <summary>Читає збережений нікнейм один раз за запуск.</summary>
        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            nickname = Sanitize(PlayerPrefs.GetString(NameKey, DefaultNickname));
        }
    }
}

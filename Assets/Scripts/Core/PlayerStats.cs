using System;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Постійна статистика гравця на базі PlayerPrefs (як PlayerProfile):
    /// кількість боїв, перемог, перемог на 3 зірки, поточна та найкраща серія перемог.
    /// Оновлюється лише після завершення справжнього матчу (не в навчанні й не в симуляторі балансу).
    /// </summary>
    public static class PlayerStats
    {
        private const string BattlesKey = "stat_battles_played";
        private const string WinsKey = "stat_wins";
        private const string ThreeStarWinsKey = "stat_three_star_wins";
        private const string CurrentStreakKey = "stat_current_streak";
        private const string BestStreakKey = "stat_best_streak";

        /// <summary>Знімок стану статистики (для тимчасового збереження/відновлення у редакторних тестах).</summary>
        public struct Snapshot
        {
            public int battlesPlayed;
            public int wins;
            public int threeStarWins;
            public int currentStreak;
            public int bestStreak;
        }

        private static bool loaded;
        private static int battlesPlayed;
        private static int wins;
        private static int threeStarWins;
        private static int currentStreak;
        private static int bestStreak;

        /// <summary>Подія: статистика гравця змінилась.</summary>
        public static event Action Changed;

        /// <summary>Скидає кеш і підписки при перезавантаженні домену в редакторі.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            loaded = false;
            battlesPlayed = 0;
            wins = 0;
            threeStarWins = 0;
            currentStreak = 0;
            bestStreak = 0;
            Changed = null;
        }

        /// <summary>Загальна кількість зіграних реальних боїв.</summary>
        public static int BattlesPlayed { get { Load(); return battlesPlayed; } }

        /// <summary>Кількість перемог у реальних боях.</summary>
        public static int Wins { get { Load(); return wins; } }

        /// <summary>Кількість перемог із 3 зірками (знищено ворожу фортецю).</summary>
        public static int ThreeStarWins { get { Load(); return threeStarWins; } }

        /// <summary>Поточна серія перемог поспіль.</summary>
        public static int CurrentStreak { get { Load(); return currentStreak; } }

        /// <summary>Найдовша серія перемог поспіль за весь час.</summary>
        public static int BestStreak { get { Load(); return bestStreak; } }

        /// <summary>
        /// Записує підсумок реального матчу: оновлює лічильники, серію та зберігає в PlayerPrefs.
        /// Поразка або нічия скидає CurrentStreak до 0.
        /// </summary>
        public static void RecordMatch(MatchResult result, int playerStars)
        {
            Load();
            battlesPlayed++;
            if (result == MatchResult.Victory)
            {
                wins++;
                if (playerStars >= 3) threeStarWins++;
                currentStreak++;
                if (currentStreak > bestStreak) bestStreak = currentStreak;
            }
            else
            {
                currentStreak = 0;
            }

            Save();
            Changed?.Invoke();
        }

        /// <summary>Повертає копію поточних значень (для відновлення після тестів/знімків).</summary>
        public static Snapshot CaptureSnapshot()
        {
            Load();
            return new Snapshot
            {
                battlesPlayed = battlesPlayed,
                wins = wins,
                threeStarWins = threeStarWins,
                currentStreak = currentStreak,
                bestStreak = bestStreak
            };
        }

        /// <summary>Застосовує знімок статистики (для редакторних тестів і знімків екрана).</summary>
        public static void ApplySnapshot(Snapshot snap)
        {
            loaded = true;
            battlesPlayed = Mathf.Max(0, snap.battlesPlayed);
            wins = Mathf.Max(0, snap.wins);
            threeStarWins = Mathf.Max(0, snap.threeStarWins);
            currentStreak = Mathf.Max(0, snap.currentStreak);
            bestStreak = Mathf.Max(0, snap.bestStreak);
            Save();
            Changed?.Invoke();
        }

        /// <summary>Читає збережені лічильники з PlayerPrefs один раз за запуск.</summary>
        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            battlesPlayed = Mathf.Max(0, PlayerPrefs.GetInt(BattlesKey, 0));
            wins = Mathf.Max(0, PlayerPrefs.GetInt(WinsKey, 0));
            threeStarWins = Mathf.Max(0, PlayerPrefs.GetInt(ThreeStarWinsKey, 0));
            currentStreak = Mathf.Max(0, PlayerPrefs.GetInt(CurrentStreakKey, 0));
            bestStreak = Mathf.Max(0, PlayerPrefs.GetInt(BestStreakKey, 0));
        }

        private static void Save()
        {
            PlayerPrefs.SetInt(BattlesKey, battlesPlayed);
            PlayerPrefs.SetInt(WinsKey, wins);
            PlayerPrefs.SetInt(ThreeStarWinsKey, threeStarWins);
            PlayerPrefs.SetInt(CurrentStreakKey, currentStreak);
            PlayerPrefs.SetInt(BestStreakKey, bestStreak);
            PlayerPrefs.Save();
        }
    }
}

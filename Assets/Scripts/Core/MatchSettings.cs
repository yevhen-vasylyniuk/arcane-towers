using System.Collections.Generic;

namespace ArcaneTowers
{
    /// <summary>
    /// Статичні налаштування наступного матчу (складність і колода гравця).
    /// Звичайні статичні поля переживають перезавантаження сцени, тому головне меню
    /// записує сюди вибір, а сцена Arena його читає.
    /// </summary>
    public static class MatchSettings
    {
        /// <summary>Обрана складність комп'ютерного суперника.</summary>
        public static Difficulty Difficulty = Difficulty.Normal;

        /// <summary>Колода гравця. Якщо null — береться GameConfig.defaultDeck.</summary>
        public static List<CardData> PlayerDeck;
    }
}

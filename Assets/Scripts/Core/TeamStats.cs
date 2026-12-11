namespace ArcaneTowers
{
    /// <summary>Статистика однієї сторони за матч (звичайний контейнер даних).</summary>
    public class TeamStats
    {
        /// <summary>Сумарна шкода, завдана ворогу.</summary>
        public float damageDealt;
        /// <summary>Скільки юнітів розгорнуто (з урахуванням spawnCount).</summary>
        public int unitsDeployed;
        /// <summary>Скільки заклинань застосовано.</summary>
        public int spellsCast;
        /// <summary>Скільки енергії витрачено на карти.</summary>
        public int energySpent;
        /// <summary>Скільки ворожих будівель (веж і фортеці) знищено цією стороною.</summary>
        public int towersDestroyed;
    }
}

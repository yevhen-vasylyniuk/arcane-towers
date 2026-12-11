namespace ArcaneTowers
{
    /// <summary>
    /// Статистика матчу для обох сторін. Заповнюється GameManager та PlayerSide,
    /// читається екраном результатів.
    /// </summary>
    public class MatchStats
    {
        private readonly TeamStats player = new TeamStats();
        private readonly TeamStats enemy = new TeamStats();

        /// <summary>Повертає статистику потрібної команди.</summary>
        public TeamStats Get(Team team)
        {
            return team == Team.Player ? player : enemy;
        }
    }
}

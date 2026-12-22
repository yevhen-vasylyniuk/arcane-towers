namespace ArcaneTowers
{
    /// <summary>Сторона конфлікту.</summary>
    public enum Team { Player = 0, Enemy = 1 }

    /// <summary>Тип цілі: наземна, повітряна чи будівля.</summary>
    public enum TargetKind { Ground, Air, Building }

    /// <summary>Маска типів цілей, які юніт може атакувати.</summary>
    [System.Flags]
    public enum TargetMask { None = 0, Ground = 1, Air = 2, Building = 4 }

    /// <summary>Тип карти: війська, закляття або будівля (ставиться на сітку й діє, поки не зруйнована чи не спливе час).</summary>
    public enum CardType { Troop, Spell, Building }

    /// <summary>Тип закляття.</summary>
    public enum SpellType { Damage, Heal, Freeze }

    /// <summary>Лінія (доріжка) арени.</summary>
    public enum Lane { Left = 0, Right = 1 }

    /// <summary>Стан матчу.</summary>
    public enum MatchState { Countdown, Playing, Finished }

    /// <summary>Результат матчу з точки зору гравця.</summary>
    public enum MatchResult { None, Victory, Defeat, Draw }

    /// <summary>Складність ШІ.</summary>
    public enum Difficulty { Easy, Normal, Hard }

    /// <summary>Ідентифікатори звукових ефектів.</summary>
    public enum SfxId
    {
        Click, Error, CardPlay, Spawn, MeleeHit, ArrowShot, TowerShot, FireShot, Explosion, Heal, Freeze,
        UnitDeath, TowerDestroyed, Victory, Defeat, Draw, LastMinute, Countdown,
        MetalHit, StoneHit   // удар лицаря (метал об камінь) і голема (камінь об камінь)
    }

    /// <summary>Ідентифікатори візуальних ефектів.</summary>
    public enum VfxId { Explosion, Smoke, Spark, Slash, SpawnCircle, HealCircle, FreezeCircle, IceBlock, Meteor, HitFlash, Scorch, ScorchHot }

    /// <summary>Допоміжні методи розширення для перерахувань.</summary>
    public static class GameEnumsExt
    {
        /// <summary>Повертає протилежну команду.</summary>
        public static Team Opponent(this Team t)
        {
            return t == Team.Player ? Team.Enemy : Team.Player;
        }

        /// <summary>Чи маска містить даний тип цілі.</summary>
        public static bool Includes(this TargetMask mask, TargetKind kind)
        {
            switch (kind)
            {
                case TargetKind.Ground: return (mask & TargetMask.Ground) != 0;
                case TargetKind.Air: return (mask & TargetMask.Air) != 0;
                default: return (mask & TargetMask.Building) != 0;
            }
        }

        /// <summary>Напрямок руху команди вздовж осі Y (+1 гравець, -1 ворог).</summary>
        public static float Forward(this Team t)
        {
            return t == Team.Player ? 1f : -1f;
        }
    }

    /// <summary>Допоміжний клас: чи триває бій. Без GameManager (тестова сцена) вважаємо, що матч іде.</summary>
    public static class MatchGate
    {
        /// <summary>true, якщо стан матчу Playing або GameManager відсутній.</summary>
        public static bool IsPlaying
        {
            get { return GameManager.Instance == null || GameManager.Instance.State == MatchState.Playing; }
        }
    }
}

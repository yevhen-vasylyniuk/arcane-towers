using System;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Енергія однієї сторони. Стартує з config.startEnergy, росте з часом
    /// (швидкість залежить від GameManager.EnergyRateMultiplier) і ніколи не перевищує максимум.
    /// </summary>
    public class EnergySystem : MonoBehaviour
    {
        private GameConfig config;
        private float current;

        /// <summary>Поточна кількість енергії (дробова).</summary>
        public float Current => current;

        /// <summary>Максимум енергії.</summary>
        public int Max => config != null ? config.maxEnergy : 10;

        /// <summary>Подія: кількість енергії змінилась.</summary>
        public event Action Changed;

        /// <summary>Ініціалізація з конфігу: ставить стартову енергію.</summary>
        public void Init(GameConfig cfg)
        {
            config = cfg;
            current = Mathf.Min(cfg.startEnergy, cfg.maxEnergy);
            Changed?.Invoke();
        }

        /// <summary>Заповнює енергію до максимуму (використовується на старті навчання).</summary>
        public void FillToMax()
        {
            current = Max;
            Changed?.Invoke();
        }

        /// <summary>Піднімає поточну енергію щонайменше до minValue (для плавного перебігу навчання).</summary>
        public void EnsureAtLeast(float minValue)
        {
            float target = Mathf.Min(Max, minValue);
            if (current >= target) return;
            current = target;
            Changed?.Invoke();
        }

        /// <summary>Чи вистачає енергії на карту з вартістю cost.</summary>
        public bool CanAfford(int cost)
        {
            return current >= cost;
        }

        /// <summary>Списує енергію, якщо її достатньо. Повертає true при успіху.</summary>
        public bool TrySpend(int cost)
        {
            if (!CanAfford(cost)) return false;
            current -= cost;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Нарахування енергії щокадру, лише під час бою.</summary>
        private void Update()
        {
            if (config == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != MatchState.Playing) return;
            if (current >= Max) return;

            current += config.energyPerSecond * gm.EnergyRateMultiplier * Time.deltaTime;
            if (current > Max) current = Max;
            Changed?.Invoke();
        }
    }
}

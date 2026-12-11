using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Здоров'я юніта або будівлі: шкода, лікування, заморозка, події та глобальний список живих.</summary>
    public class Health : MonoBehaviour
    {
        private static readonly List<Health> all = new List<Health>();

        /// <summary>Усі живі об'єкти зі здоров'ям.</summary>
        public static IReadOnlyList<Health> All => all;

        /// <summary>Глобальна подія: ціль, фактична шкода, джерело.</summary>
        public static event Action<Health, float, Health> AnyDamaged;

        /// <summary>Глобальна подія смерті.</summary>
        public static event Action<Health> AnyDied;

        /// <summary>Очищення статичних даних при старті (вимкнений domain reload).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all.Clear();
            AnyDamaged = null;
            AnyDied = null;
        }

        public event Action<Health, float> Damaged;
        public event Action<Health, float> Healed;
        public event Action<Health> Died;

        private float current;
        private float frozenUntil = -1f;
        private bool registered;

        public Team Team { get; private set; }
        public TargetKind Kind { get; private set; }
        public float Radius { get; private set; }
        public float Max { get; private set; }
        public float Current => current;
        public bool IsDead { get; private set; }
        /// <summary>Якщо true — об'єкт не отримує шкоди (використовується для будівель гравця в навчанні).</summary>
        public bool Invulnerable { get; set; }
        public Vector2 Position => transform.position;
        public float Normalized => Max > 0f ? Mathf.Clamp01(current / Max) : 0f;
        public bool IsFrozen => Time.time < frozenUntil;

        /// <summary>Ініціалізує здоров'я і реєструє об'єкт у списку живих.</summary>
        public void Init(Team team, TargetKind kind, float maxHealth, float radius)
        {
            Team = team;
            Kind = kind;
            Max = Mathf.Max(1f, maxHealth);
            current = Max;
            Radius = radius;
            IsDead = false;
            frozenUntil = -1f;
            if (!registered)
            {
                all.Add(this);
                registered = true;
            }
        }

        /// <summary>Завдає шкоди; при нулі здоров'я викликає смерть.</summary>
        public void TakeDamage(float amount, Health source = null)
        {
            if (IsDead || Invulnerable || amount <= 0f) return;
            float dealt = Mathf.Min(amount, current);
            current -= dealt;
            Damaged?.Invoke(this, dealt);
            AnyDamaged?.Invoke(this, dealt, source);
            if (current <= 0.0001f) Die();
        }

        /// <summary>Виставляє поточне здоров'я напряму (без спалаху й обліку шкоди; для сценарію навчання).</summary>
        public void SetCurrent(float value)
        {
            if (IsDead) return;
            current = Mathf.Clamp(value, 1f, Max);
        }

        /// <summary>Лікує, не перевищуючи максимум.</summary>
        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            float before = current;
            current = Mathf.Min(Max, current + amount);
            float healed = current - before;
            if (healed > 0f) Healed?.Invoke(this, healed);
        }

        /// <summary>Заморожує на вказаний час (береться довший із двох).</summary>
        public void Freeze(float seconds)
        {
            if (IsDead) return;
            frozenUntil = Mathf.Max(frozenUntil, Time.time + seconds);
        }

        /// <summary>Смерть: прибирає зі списку й сповіщає підписників.</summary>
        private void Die()
        {
            if (IsDead) return;
            IsDead = true;
            current = 0f;
            Unregister();
            Died?.Invoke(this);
            AnyDied?.Invoke(this);
        }

        private void Unregister()
        {
            if (!registered) return;
            all.Remove(this);
            registered = false;
        }

        private void OnDisable()
        {
            Unregister();
        }

        private void OnEnable()
        {
            // Повторне ввімкнення живого об'єкта повертає його до списку.
            if (!registered && !IsDead && Max > 0f)
            {
                all.Add(this);
                registered = true;
            }
        }
    }
}

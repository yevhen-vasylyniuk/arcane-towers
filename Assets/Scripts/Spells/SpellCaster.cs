using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Виконує закляття: шкода (метеорит), лікування (зона з тиками), заморожування.
    /// Відкладені дії зберігаються у списках і обробляються в Update (без корутин).
    /// </summary>
    public class SpellCaster : MonoBehaviour
    {
        public static SpellCaster Instance { get; private set; }

        /// <summary>Відкладений удар (шкода або заморожування після castDelay).</summary>
        private class PendingImpact
        {
            public CardData card;
            public Vector2 position;
            public Team caster;
            public float applyTime;
        }

        /// <summary>Активна зона лікування.</summary>
        private class HealZone
        {
            public CardData card;
            public Vector2 position;
            public Team caster;
            public float endTime;
            public float nextTick;
        }

        private readonly List<PendingImpact> pending = new List<PendingImpact>();
        private readonly List<HealZone> zones = new List<HealZone>();
        private readonly List<Health> buffer = new List<Health>();

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Застосовує карту-закляття в точці від імені команди caster.</summary>
        public void Cast(CardData card, Vector2 position, Team caster)
        {
            if (card == null) return;
            switch (card.spellType)
            {
                case SpellType.Damage:
                    // Метеор летить castDelay секунд із кристала найближчої живої вежі того, хто кинув, потім вибух.
                    VfxManager.SpawnFrom(VfxId.Meteor, LaunchPoint(caster, position), position, 1.6f, Mathf.Max(0.05f, card.castDelay));
                    QueueImpact(card, position, caster);
                    break;
                case SpellType.Freeze:
                    QueueImpact(card, position, caster);
                    break;
                case SpellType.Heal:
                    StartHealZone(card, position, caster);
                    break;
            }
        }

        private void QueueImpact(CardData card, Vector2 position, Team caster)
        {
            PendingImpact p = new PendingImpact();
            p.card = card;
            p.position = position;
            p.caster = caster;
            p.applyTime = Time.time + card.castDelay;
            pending.Add(p);
        }

        private void Update()
        {
            if (!MatchGate.IsPlaying) return;
            float now = Time.time;

            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (now < pending[i].applyTime) continue;
                PendingImpact p = pending[i];
                pending.RemoveAt(i);
                if (p.card.spellType == SpellType.Damage) ApplyDamage(p);
                else ApplyFreeze(p);
            }

            for (int i = zones.Count - 1; i >= 0; i--)
            {
                HealZone z = zones[i];
                if (now >= z.endTime) { zones.RemoveAt(i); continue; }
                if (now >= z.nextTick)
                {
                    z.nextTick = now + Mathf.Max(0.1f, z.card.tickInterval);
                    HealTick(z);
                }
            }
        }

        /// <summary>Кристал найближчої до цілі живої вежі команди (фортеця, якщо інших немає).</summary>
        private static Vector2 LaunchPoint(Team caster, Vector2 target)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            if (arena == null) return target + new Vector2(1.5f, 6f);
            Tower best = null;
            float bestDist = float.MaxValue;
            foreach (Tower t in arena.GetBuildings(caster))
            {
                if (t == null || t.IsDestroyed) continue;
                float d = ((Vector2)t.transform.position - target).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = t; }
            }
            if (best == null) best = arena.GetFortress(caster);
            return best != null ? best.MuzzlePosition : target + new Vector2(1.5f, 6f);
        }

        /// <summary>Джерело шкоди для статистики: фортеця команди, що кастує (може бути null).</summary>
        private static Health SourceFor(Team caster)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            if (arena == null) return null;
            Tower fortress = arena.GetFortress(caster);
            return fortress != null ? fortress.Health : null;
        }

        /// <summary>Вибух: шкода всім ворогам у радіусі (будівлям — з множником).</summary>
        private void ApplyDamage(PendingImpact p)
        {
            CardData c = p.card;
            VfxManager.Spawn(VfxId.Explosion, p.position, c.radius * 2f);
            VfxManager.Spawn(VfxId.Smoke, p.position, c.radius * 1.5f);
            VfxManager.SpawnScorch(p.position, c.radius * 1.7f);
            AudioManager.Play(SfxId.Explosion);
            CameraShake.Shake(Mathf.Clamp(c.radius * 0.08f, 0.1f, 0.3f), 0.35f);

            Health source = SourceFor(p.caster);
            Targeting.GetInRadius(p.position, c.radius, buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                Health h = buffer[i];
                if (h == null || h.IsDead || h.Team == p.caster) continue;
                float dmg = h.Kind == TargetKind.Building ? c.amount * c.buildingMultiplier : c.amount;
                h.TakeDamage(dmg, source);
            }
        }

        /// <summary>Заморожування: ворожі юніти та будівлі в радіусі стають нерухомими й отримують шкоду.</summary>
        private void ApplyFreeze(PendingImpact p)
        {
            CardData c = p.card;
            VfxManager.Spawn(VfxId.FreezeCircle, p.position, c.radius * 2.1f, null, c.duration);
            Color frost = new Color(0.75f, 0.94f, 1f);
            MicroParticles.Flash(p.position, c.radius * 3f, frost, 0.22f);
            MicroParticles.DustRing(p.position, c.radius * 0.8f, 14, 0.5f, frost);
            MicroParticles.IceShards(p.position, c.radius * 0.4f, 14, 1.2f);
            AudioManager.Play(SfxId.Freeze);

            Health source = SourceFor(p.caster);
            Targeting.GetInRadius(p.position, c.radius, buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                Health h = buffer[i];
                if (h == null || h.IsDead || h.Team == p.caster) continue;
                float dmg = h.Kind == TargetKind.Building ? c.amount * c.buildingMultiplier : c.amount;
                h.Freeze(c.duration);
                h.TakeDamage(dmg, source);
                if (h.IsDead) continue;

                // Кристали стоять біля ніг (у літуна — на висоті польоту) й огортають тіло з боків.
                float size = Mathf.Max(1.15f, h.Radius * 3.4f);
                float lift = size * 0.36f + (h.Kind == TargetKind.Air ? 0.75f : 0f);
                VfxManager.Spawn(VfxId.IceBlock, h.Position + Vector2.up * lift, size, null, c.duration, h.transform);
            }
        }

        private void StartHealZone(CardData card, Vector2 position, Team caster)
        {
            HealZone z = new HealZone();
            z.card = card;
            z.position = position;
            z.caster = caster;
            z.endTime = Time.time + card.duration;
            z.nextTick = Time.time + Mathf.Max(0.1f, card.tickInterval);
            zones.Add(z);

            VfxManager.Spawn(VfxId.HealCircle, position, card.radius * 2f, null, card.duration);
            AudioManager.Play(SfxId.Heal);
        }

        /// <summary>Один тик лікування: союзні юніти (не будівлі) в радіусі.</summary>
        private void HealTick(HealZone z)
        {
            Targeting.GetInRadius(z.position, z.card.radius, buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                Health h = buffer[i];
                if (h == null || h.IsDead || h.Team != z.caster || h.Kind == TargetKind.Building) continue;
                if (h.Normalized < 1f) MicroParticles.Pluses(h.Position + Vector2.up * 0.4f, Mathf.Max(0.3f, h.Radius), 2);
                h.Heal(z.card.amount);
            }
        }
    }
}

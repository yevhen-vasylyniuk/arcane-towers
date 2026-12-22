using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Стан будівлі видно без смужки HP: пошкоджена димить, сильно пошкоджена горить,
    /// знищена ще якийсь час тліє. Лише візуал; частинки малює MicroParticles.
    /// </summary>
    public class BuildingDamageFx : MonoBehaviour
    {
        private const float SmokeBelow = 0.66f;     // частка HP, нижче якої йде дим
        private const float FireBelow = 0.4f;       // ...з'являється вогонь
        private const float BlazeBelow = 0.2f;      // ...горить усюди
        private const float SmoulderTime = 9f;      // скільки секунд тліють руїни

        // Осередки в частках спрайта: x зліва направо, y знизу вгору.
        private static readonly Vector2[] TowerSpots = { new Vector2(0.30f, 0.66f), new Vector2(0.68f, 0.50f), new Vector2(0.40f, 0.36f) };
        private static readonly Vector2[] FortressSpots = { new Vector2(0.34f, 0.60f), new Vector2(0.74f, 0.50f), new Vector2(0.16f, 0.58f), new Vector2(0.56f, 0.40f) };
        private static readonly Vector2[] RuinSpots = { new Vector2(0.36f, 0.32f), new Vector2(0.62f, 0.28f), new Vector2(0.50f, 0.40f) };

        private Health health;
        private SpriteRenderer body;
        private Vector2[] spots;
        private float size;                 // розмір клубів диму й полум'я, світові одиниці
        private float smokeTimer, fireTimer;
        private float lastHp = 1f;
        private float deadTime = -1f;

        /// <summary>Прив'язує ефект до будівлі.</summary>
        public void Setup(Health owner, SpriteRenderer renderer, float visualHeight, bool fortress)
        {
            health = owner;
            body = renderer;
            size = visualHeight * 0.26f;
            spots = fortress ? FortressSpots : TowerSpots;
        }

        /// <summary>Будівлю знищено: від руїн іде дим і дотліває вогонь.</summary>
        public void Smoulder()
        {
            deadTime = 0f;
            spots = RuinSpots;
        }

        private void Update()
        {
            if (body == null || health == null || !MicroParticles.Ready) return;
            float dt = Time.deltaTime;
            if (deadTime >= 0f)
            {
                deadTime += dt;
                float left = 1f - deadTime / SmoulderTime;
                if (left > 0f) Burn(dt, 0.35f + 0.65f * left, left > 0.45f ? 2 : 0, left);
                return;
            }
            if (health.IsDead) return;

            float hp = health.Normalized;
            // Перехід через поріг: від стіни відколюється каміння.
            if ((lastHp >= SmokeBelow && hp < SmokeBelow) || (lastHp >= FireBelow && hp < FireBelow) || (lastHp >= BlazeBelow && hp < BlazeBelow))
                Chip();
            lastHp = hp;
            if (hp >= SmokeBelow) return;
            int fires = hp < BlazeBelow ? spots.Length : hp < FireBelow ? 1 : 0;
            Burn(dt, Mathf.InverseLerp(SmokeBelow, 0.1f, hp), fires, 1f);
        }

        /// <summary>power 0..1 — густина диму, fires — скільки осередків горить, scale — розмір вогню.</summary>
        private void Burn(float dt, float power, int fires, float scale)
        {
            int order = body.sortingOrder + 4;
            smokeTimer -= dt;
            if (smokeTimer <= 0f)
            {
                smokeTimer = Mathf.Lerp(0.42f, 0.15f, power) * Random.Range(0.8f, 1.2f);
                Vector2 at = Spot(Random.Range(0, Mathf.Max(1, fires)));
                MicroParticles.Plume(at, size * Mathf.Lerp(0.8f, 1.25f, power), Mathf.Lerp(0.55f, 0.24f, power), Mathf.Lerp(0.3f, 0.55f, power), order + 1);
            }
            if (fires == 0) return;
            fireTimer -= dt;
            if (fireTimer > 0f) return;
            fireTimer = 0.05f;
            for (int i = 0; i < fires; i++)
            {
                Vector2 at = Spot(i);
                MicroParticles.Flame(at + new Vector2(Random.Range(-0.35f, 0.35f) * size, 0f), size * Random.Range(0.55f, 1.25f) * Mathf.Lerp(0.5f, 1f, scale), order);
                if (Random.value < 0.12f) MicroParticles.Embers(at, size * 0.3f, new Color(1f, 0.6f, 0.2f), 1);
            }
        }

        private void Chip()
        {
            Vector2 at = Spot(Random.Range(0, spots.Length));
            Vector2 foot = new Vector2(at.x, transform.position.y - 0.1f);
            MicroParticles.Debris(foot, 9, 1.1f, at.y - foot.y);
            MicroParticles.Dust(at, size * 1.6f, 4, Vector2.zero, 0.45f, body.sortingOrder + 3);
        }

        /// <summary>Осередок у світових координатах (рухається разом зі спрайтом).</summary>
        private Vector2 Spot(int i)
        {
            Sprite s = body.sprite;
            if (s == null) return transform.position;
            Bounds b = s.bounds;
            Vector2 v = spots[i % spots.Length];
            return body.transform.TransformPoint(new Vector3(b.min.x + b.size.x * v.x, b.min.y + b.size.y * v.y, 0f));
        }
    }
}

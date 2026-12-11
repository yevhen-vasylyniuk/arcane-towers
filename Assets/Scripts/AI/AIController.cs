using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Комп'ютерний суперник. Грає лише через PlayerSide.TryPlayCard (як і людина).
    /// Легкий рівень — проста випадкова гра; Normal/Hard — оцінювання кількох кандидатів-дій
    /// з вибором найкращої за балами (захист, атака слабкої вежі, економія енергії, заклинання).
    /// </summary>
    public class AIController : MonoBehaviour
    {
        /// <summary>Налаштування складності: як часто думає, наскільки "шумить" оцінка тощо.</summary>
        [Serializable]
        public class AiProfile
        {
            /// <summary>Пауза між рішеннями, секунди.</summary>
            public float thinkInterval = 1.5f;
            /// <summary>Амплітуда випадкового шуму до оцінки (робить гру менш передбачуваною).</summary>
            public float scoreNoise = 1f;
            /// <summary>true — оцінювання дій; false — проста випадкова гра.</summary>
            public bool useScoring = true;
            /// <summary>Мінімальна оцінка, щоб діяти; інакше чекаємо і копимо енергію.</summary>
            public float minScoreToAct = 3f;
        }

        /// <summary>Кандидат-дія: яку карту, де, яка оцінка і головна причина.</summary>
        private struct Candidate
        {
            public int handIndex;
            public Vector2 position;
            public Lane lane;
            public float score;
            public string reason;
            public float strongestPart; // найбільший внесок у оцінку (щоб запам'ятати причину)

            /// <summary>Додає внесок до оцінки; якщо він найбільший за модулем — запам'ятовує причину.</summary>
            public void Add(float value, string why)
            {
                score += value;
                if (Mathf.Abs(value) > strongestPart)
                {
                    strongestPart = Mathf.Abs(value);
                    reason = why;
                }
            }
        }

        /// <summary>Загроза в одній лінії: сума небезпеки ворожих юнітів на половині ШІ.</summary>
        private struct LaneThreat
        {
            public float amount;
            public bool hasAir;
            public bool hasGround;
            public bool any;
            public Vector2 nearest;      // позиція найближчого до нашої вежі ворога
            public float nearestDist;
        }

        [SerializeField] private PlayerSide side;
        [SerializeField] private AiProfile easy = new AiProfile { thinkInterval = 3f, scoreNoise = 0f, useScoring = false, minScoreToAct = 0f };
        [SerializeField] private AiProfile normal = new AiProfile { thinkInterval = 1.6f, scoreNoise = 1.2f, useScoring = true, minScoreToAct = 3f };
        [SerializeField] private AiProfile hard = new AiProfile { thinkInterval = 0.9f, scoreNoise = 0.5f, useScoring = true, minScoreToAct = 3f };

        /// <summary>Один рядок для налагодження: яку карту, в якій лінії і з якою оцінкою обрано.</summary>
        public string LastDecisionDebug { get; private set; } = "";

        // Пороги, які легко змінити при захисті роботи.
        private const float TankHealth = 400f;        // юніт з таким HP вважається "танком"
        private const float SaveEnergyBelow = 7f;     // нижче цього копимо енергію
        private const float SpendAbove = 9f;          // вище цього витрачаємо будь-що
        private const float PreferTankEnergy = 8f;    // з такою енергією вигідно ставити "будівельного" танка
        private const float ThreatNearTower = 4.5f;   // відстань до вежі, ближче якої ворог загрожує
        private const float DefenseReserve = 2f;      // стільки енергії лишаємо після дорогої карти
        private const float SiegeMinEnergy = 7f;      // катапульту (наступальна будівля) ставимо лише з такою енергією
        private const float EasyBuildChance = 0.4f;   // як часто легкий ШІ взагалі розглядає будівлю

        private float thinkTimer = 2f;
        private AiProfile profile;
        private readonly LaneThreat[] threats = new LaneThreat[2];
        private readonly List<Candidate> candidates = new List<Candidate>();
        private readonly List<int> affordable = new List<int>();

        /// <summary>Щокадру (лише під час бою): за таймером викликає прийняття рішення.</summary>
        private void Update()
        {
            if (MatchSettings.IsTutorial) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || side == null || gm.State != MatchState.Playing) return;

            thinkTimer -= Time.deltaTime;
            if (thinkTimer > 0f) return;

            profile = GetProfile();
            thinkTimer = profile.thinkInterval * UnityEngine.Random.Range(0.85f, 1.15f);

            if (ArenaLayout.Instance == null) return;
            if (profile.useScoring) ScoringThink();
            else BasicThink();
        }

        /// <summary>Профіль за обраною складністю.</summary>
        private AiProfile GetProfile()
        {
            switch (MatchSettings.Difficulty)
            {
                case Difficulty.Easy: return easy;
                case Difficulty.Hard: return hard;
                default: return normal;
            }
        }

        // =====================================================================
        //  ПРОСТИЙ ШІ (Easy)
        // =====================================================================

        /// <summary>
        /// Простий ШІ: випадкова карта, яку можна оплатити; випадкова лінія;
        /// війська — біля своєї вежі або мосту; шкідливе заклинання — на випадкового юніта гравця.
        /// </summary>
        private void BasicThink()
        {
            CollectAffordable();
            while (affordable.Count > 0)
            {
                int pick = UnityEngine.Random.Range(0, affordable.Count);
                int handIndex = affordable[pick];
                affordable.RemoveAt(pick);

                Vector2 pos;
                if (!TryBasicPosition(side.Cards.Hand[handIndex], out pos)) continue;
                if (side.TryPlayCard(handIndex, pos))
                {
                    LastDecisionDebug = "Easy: " + side.Cards.Hand[handIndex].displayName;
                    return;
                }
            }
            LastDecisionDebug = "Easy: wait";
        }

        /// <summary>Позиція для простого ШІ; false, якщо карту зараз нікуди застосувати.</summary>
        private bool TryBasicPosition(CardData card, out Vector2 pos)
        {
            pos = Vector2.zero;
            if (card.IsSpell)
            {
                if (card.spellType == SpellType.Heal) return false;
                Unit target = RandomEnemyUnit();
                if (target == null) return false;
                pos = target.Health.Position;
                return true;
            }
            if (card.IsBuilding) return TryBasicBuildingPosition(card, out pos);

            Lane lane = UnityEngine.Random.value < 0.5f ? Lane.Left : Lane.Right;
            pos = UnityEngine.Random.value < 0.5f ? TowerFrontPosition(lane) : BridgePosition(lane);
            pos += new Vector2(UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(-0.3f, 0.3f));
            return true;
        }

        /// <summary>
        /// Легкий ШІ рідко будує: катапульту — лише з великою енергією й не більше однієї,
        /// сторожову вежу — перед своєю вежею. Позиція має бути вільною (інакше карту не граємо).
        /// </summary>
        private bool TryBasicBuildingPosition(CardData card, out Vector2 pos)
        {
            pos = Vector2.zero;
            if (card.building == null || UnityEngine.Random.value > EasyBuildChance) return false;

            Lane lane = UnityEngine.Random.value < 0.5f ? Lane.Left : Lane.Right;
            if (IsOffensiveBuilding(card))
            {
                if (side.Energy.Current < SiegeMinEnergy + 1f || CountOwnBuildings(card.building, null) > 0) return false;
                pos = BridgePosition(lane);
            }
            else
            {
                if (CountOwnBuildings(card.building, lane) > 0) return false;
                pos = FrontOfTower(lane, 1.75f);
            }
            pos = side.ResolvePosition(card, pos);
            return side.IsPositionValid(card, pos);
        }

        /// <summary>Випадковий живий юніт гравця або null.</summary>
        private Unit RandomEnemyUnit()
        {
            Team enemyTeam = side.Team.Opponent();
            int count = 0;
            Unit chosen = null;
            for (int i = 0; i < Unit.All.Count; i++)
            {
                Unit u = Unit.All[i];
                if (u.Team != enemyTeam || u.Health.IsDead) continue;
                count++;
                if (UnityEngine.Random.Range(0, count) == 0) chosen = u; // reservoir sampling
            }
            return chosen;
        }

        // =====================================================================
        //  ШІ З ОЦІНЮВАННЯМ (Normal / Hard)
        // =====================================================================

        /// <summary>
        /// Головний цикл: рахує загрози, будує список кандидатів (карта x позиція),
        /// оцінює кожного, вибирає найкращого і грає його, якщо оцінка достатня.
        /// </summary>
        private void ScoringThink()
        {
            ComputeThreats();
            candidates.Clear();

            IReadOnlyList<CardData> hand = side.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                string why;
                if (hand[i] == null || !side.CanPlay(i, out why)) continue;

                if (hand[i].IsSpell) AddSpellCandidates(i, hand[i]);
                else if (hand[i].IsBuilding) AddBuildingCandidates(i, hand[i]);
                else AddTroopCandidates(i, hand[i]);
            }

            // Вибір найкращого з урахуванням шуму.
            int best = -1;
            float bestScore = float.MinValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                float noisy = candidates[i].score + UnityEngine.Random.Range(-profile.scoreNoise, profile.scoreNoise);
                if (noisy > bestScore)
                {
                    bestScore = noisy;
                    best = i;
                }
            }

            if (best < 0 || bestScore < profile.minScoreToAct)
            {
                LastDecisionDebug = best < 0
                    ? "wait: no affordable cards"
                    : "wait (saving energy): best " + bestScore.ToString("0.0") + " " + candidates[best].reason;
                return;
            }

            Candidate chosen = candidates[best];
            string cardName = hand[chosen.handIndex].displayName; // до того, як цикл карт замінить слот
            if (side.TryPlayCard(chosen.handIndex, chosen.position))
            {
                LastDecisionDebug = "chosen " + cardName + " | lane " + chosen.lane + " | score "
                    + bestScore.ToString("0.0") + " | " + chosen.reason;
            }
        }

        /// <summary>Збирає всі кандидати-позиції для війська: кілька точок у кожній лінії.</summary>
        private void AddTroopCandidates(int handIndex, CardData card)
        {
            for (int l = 0; l < 2; l++)
            {
                Lane lane = (Lane)l;

                // 1) перед власною вежею (або між загрозою і вежею)
                Vector2 front = threats[l].any
                    ? Vector2.MoveTowards(TowerPosition(lane), threats[l].nearest, 2f)
                    : TowerFrontPosition(lane);
                AddTroop(handIndex, card, lane, front);

                // 2) біля мосту (початок атаки)
                AddTroop(handIndex, card, lane, BridgePosition(lane));

                // 3) позаду власного танка, що вже йде в цій лінії
                Unit tank = FindOwnTank(lane);
                if (tank != null)
                {
                    float back = -side.Team.Forward() * 1.2f;
                    AddTroop(handIndex, card, lane, tank.Health.Position + new Vector2(0f, back));
                }
            }
        }

        /// <summary>Створює кандидата-війська й рахує оцінку всіма міркуваннями.</summary>
        private void AddTroop(int handIndex, CardData card, Lane lane, Vector2 rawPos)
        {
            Candidate c = new Candidate();
            c.handIndex = handIndex;
            c.lane = lane;
            c.position = ArenaLayout.Instance.ClampToDeployZone(rawPos, side.Team);
            c.reason = "base";

            c.Add(ScoreBaseValue(card), "base value");
            c.Add(ScoreDefend(card, lane, c.position), "defend");
            c.Add(ScoreAttackWeakLane(card, lane), "attack weaker tower");
            c.Add(ScorePush(card, lane, c.position), "push building");
            c.Add(ScoreSaveEnergy(card), "save energy");
            candidates.Add(c);
        }

        // ------------------------------------------------------------------
        //  Будівлі (картки катапульти й сторожової вежі)
        // ------------------------------------------------------------------

        /// <summary>Наступальна будівля — та, що б'є лише по будівлях (катапульта); решта — оборонні.</summary>
        private static bool IsOffensiveBuilding(CardData card)
        {
            return card.building != null && card.building.canTarget == TargetMask.Building;
        }

        /// <summary>Кандидати для будівлі: оборонна — лише при загрозі, наступальна — біля мосту проти ворожої вежі.</summary>
        private void AddBuildingCandidates(int handIndex, CardData card)
        {
            if (card.building == null) return;
            for (int l = 0; l < 2; l++)
            {
                Lane lane = (Lane)l;
                if (IsOffensiveBuilding(card)) AddSiegeCandidate(handIndex, card, lane);
                else AddWatchtowerCandidates(handIndex, card, lane);
            }
        }

        /// <summary>
        /// Оборона: якщо в лінії є загроза, ставимо вежу за 1.5–2 од. перед нашою вежею (у бік центру арени).
        /// Лише одна така вежа на лінію. Оцінка — як у захисту військами.
        /// </summary>
        private void AddWatchtowerCandidates(int handIndex, CardData card, Lane lane)
        {
            LaneThreat t = threats[(int)lane];
            if (!t.any || CountOwnBuildings(card.building, lane) > 0) return;

            bool counters = (t.hasAir && card.building.canTarget.Includes(TargetKind.Air))
                         || (t.hasGround && card.building.canTarget.Includes(TargetKind.Ground));
            if (!counters) return;

            float[] distances = { 1.5f, 2f };
            for (int i = 0; i < distances.Length; i++)
            {
                Candidate c = NewBuildingCandidate(handIndex, card, lane, FrontOfTower(lane, distances[i]));
                if (c.reason == null) continue;   // місце зайняте
                c.Add(ScoreBaseValue(card), "base value");
                c.Add(4f + Mathf.Min(t.amount / 4f, 6f), "defend with watchtower");
                candidates.Add(c);
            }
        }

        /// <summary>
        /// Наступ: з енергією >= 7 ставимо катапульту на своєму березі біля мосту, якщо вона дістає ворожу вежу цієї лінії.
        /// Не більше однієї катапульти одночасно.
        /// </summary>
        private void AddSiegeCandidate(int handIndex, CardData card, Lane lane)
        {
            if (side.Energy.Current < SiegeMinEnergy || CountOwnBuildings(card.building, null) > 0) return;
            Tower enemyTower = ArenaLayout.Instance.GetLaneTower(side.Team.Opponent(), lane);
            if (enemyTower == null || enemyTower.IsDestroyed) return;

            Candidate c = NewBuildingCandidate(handIndex, card, lane, BridgePosition(lane));
            if (c.reason == null) return;
            float dist = Targeting.EdgeDistance(c.position, enemyTower.Health);
            if (dist > card.building.attackRange || dist < card.building.minRange) return;   // не дістає

            float bonus = 3f + (1f - enemyTower.Health.Normalized) * 1.5f;
            if (threats[(int)lane].any) bonus *= 0.5f;   // спершу захищаємось
            c.Add(ScoreBaseValue(card), "base value");
            c.Add(bonus, "siege the tower");
            c.Add(ScoreSaveEnergy(card), "save energy");
            candidates.Add(c);
        }

        /// <summary>
        /// Створює кандидата-будівлю з позицією, прив'язаною до сітки. Якщо місце зайняте — reason лишається null
        /// (так викликач розуміє, що кандидата додавати не треба).
        /// </summary>
        private Candidate NewBuildingCandidate(int handIndex, CardData card, Lane lane, Vector2 rawPos)
        {
            Candidate c = new Candidate();
            c.handIndex = handIndex;
            c.lane = lane;
            c.position = side.ResolvePosition(card, rawPos);
            if (side.IsPositionValid(card, c.position)) c.reason = "building";
            return c;
        }

        /// <summary>Скільки таких будівель команда вже має (опційно лише в одній лінії).</summary>
        private int CountOwnBuildings(PlacedBuildingData data, Lane? lane)
        {
            int count = 0;
            for (int i = 0; i < PlacedBuilding.All.Count; i++)
            {
                PlacedBuilding b = PlacedBuilding.All[i];
                if (b.Team != side.Team || b.Data != data || b.Health.IsDead) continue;
                if (lane.HasValue && ArenaLayout.Instance.LaneOf(b.Health.Position) != lane.Value) continue;
                count++;
            }
            return count;
        }

        /// <summary>Точка перед нашою вежею на заданій відстані в бік центру арени.</summary>
        private Vector2 FrontOfTower(Lane lane, float distance)
        {
            return Vector2.MoveTowards(TowerPosition(lane), Vector2.zero, distance);
        }

        // ------------------------------------------------------------------
        //  Міркування для війська (кожне — окремий невеликий метод)
        // ------------------------------------------------------------------

        /// <summary>Базова цінність: дорожчі карти трохи сильніші.</summary>
        private float ScoreBaseValue(CardData card)
        {
            return 1f + card.cost * 0.3f;
        }

        /// <summary>
        /// Захист: якщо в лінії є загроза (сума Dps + HP/20 ворожих юнітів на нашій половині),
        /// війська, що можуть влучити в цей тип цілей, отримують великий бонус,
        /// особливо поблизу своєї вежі. Повітряну загрозу б'є лише юніт з TargetMask.Air.
        /// </summary>
        private float ScoreDefend(CardData card, Lane lane, Vector2 pos)
        {
            LaneThreat t = threats[(int)lane];
            if (!t.any) return 0f;

            UnitData u = card.unit;
            bool counters = (t.hasAir && u.canTarget.Includes(TargetKind.Air))
                         || (t.hasGround && u.canTarget.Includes(TargetKind.Ground));
            if (!counters) return -2f; // такий юніт загрозі не зашкодить

            float bonus = 4f + Mathf.Min(t.amount / 4f, 6f);
            float distToTower = Vector2.Distance(pos, TowerPosition(lane));
            if (distToTower > 3.5f) bonus *= 0.4f; // далеко від вежі — захист слабший
            return bonus;
        }

        /// <summary>Атака слабшої вежі: бонус лінії, де вежа гравця має менше HP (або вже зруйнована).</summary>
        private float ScoreAttackWeakLane(CardData card, Lane lane)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            Tower tower = arena.GetLaneTower(side.Team.Opponent(), lane);
            Tower other = arena.GetLaneTower(side.Team.Opponent(), lane == Lane.Left ? Lane.Right : Lane.Left);

            float bonus;
            if (tower == null || tower.IsDestroyed) bonus = 3f; // лінія відкрита до фортеці
            else
            {
                float mine = tower.Health.Current;
                float theirs = (other == null || other.IsDestroyed) ? float.MaxValue : other.Health.Current;
                bonus = (mine <= theirs ? 2f : 0f) + (1f - tower.Health.Normalized) * 1.5f;
            }

            if (threats[(int)lane].any) bonus *= 0.5f; // спершу захищаємось
            if (card.unit.canTarget == TargetMask.Building) bonus += 0.5f;
            return bonus;
        }

        /// <summary>
        /// Підтримка штурму: підтримуючий (дальнобійний) юніт позаду нашого танка в лінії,
        /// а "тільки по будівлях" танк краще при енергії >= 8.
        /// </summary>
        private float ScorePush(CardData card, Lane lane, Vector2 pos)
        {
            float bonus = 0f;
            Unit tank = FindOwnTank(lane);
            if (tank != null && card.unit.isRanged)
            {
                float behind = (tank.Health.Position.y - pos.y) * side.Team.Forward();
                if (behind > 0f && behind < 2.5f) bonus += 2.5f;
            }
            if (card.unit.canTarget == TargetMask.Building && side.Energy.Current >= PreferTankEnergy)
                bonus += 2f;
            return bonus;
        }

        /// <summary>
        /// Економія енергії: без загрози дешеві дії штрафуються, поки енергії < 7
        /// (чекаємо на сильну карту), дорогі — якщо після них не лишиться запасу на захист,
        /// а при енергії >= 9 будь-яка дія отримує бонус.
        /// </summary>
        private float ScoreSaveEnergy(CardData card)
        {
            if (AnyThreat()) return 0f;
            float energy = side.Energy.Current;
            if (energy >= SpendAbove) return 3f;
            if (energy < SaveEnergyBelow && card.cost <= 3) return -(SaveEnergyBelow - energy) * 0.5f - 1f;
            // Дорога карта не повинна лишати нас зовсім без енергії на захист.
            if (energy - card.cost < DefenseReserve) return -2.5f;
            return 0f;
        }

        // ------------------------------------------------------------------
        //  Заклинання
        // ------------------------------------------------------------------

        /// <summary>Додає кандидатів для заклинання залежно від його типу.</summary>
        private void AddSpellCandidates(int handIndex, CardData card)
        {
            switch (card.spellType)
            {
                case SpellType.Damage: AddDamageSpellCandidates(handIndex, card); break;
                case SpellType.Heal: AddHealSpellCandidates(handIndex, card); break;
                case SpellType.Freeze: AddFreezeSpellCandidates(handIndex, card); break;
            }
        }

        /// <summary>Шкідливе заклинання: центр — кожен юніт гравця; оцінка пропорційна сумарній шкоді.</summary>
        private void AddDamageSpellCandidates(int handIndex, CardData card)
        {
            Team enemyTeam = side.Team.Opponent();
            for (int i = 0; i < Unit.All.Count; i++)
            {
                Unit center = Unit.All[i];
                if (center.Team != enemyTeam || center.Health.IsDead) continue;

                Vector2 pos = center.Health.Position;
                int count = 0;
                float totalDamage = 0f;
                bool killsOne = false;
                SumEnemyUnitsInRadius(pos, card.radius, card.amount, ref count, ref totalDamage, ref killsOne);

                bool worthIt = count >= 2 || (killsOne && card.cost >= 3);
                if (!worthIt) continue;

                Candidate c = NewSpellCandidate(handIndex, pos);
                c.Add(totalDamage / 40f - card.cost * 0.3f + 2f, "damage cluster");
                if (side.Team == Team.Enemy && ArenaLayout.Instance.IsOnOwnHalf(pos, side.Team))
                    c.Add(1f, "enemies on our half");
                c.Add(ScoreSaveEnergy(card), "save energy");
                candidates.Add(c);
            }
        }

        /// <summary>Скільки юнітів гравця в радіусі, яку шкоду отримають і чи є серед них той, що вмре.</summary>
        private void SumEnemyUnitsInRadius(Vector2 pos, float radius, float amount,
            ref int count, ref float totalDamage, ref bool killsOne)
        {
            Team enemyTeam = side.Team.Opponent();
            for (int i = 0; i < Unit.All.Count; i++)
            {
                Unit u = Unit.All[i];
                if (u.Team != enemyTeam || u.Health.IsDead) continue;
                if (Vector2.Distance(u.Health.Position, pos) > radius) continue;
                count++;
                totalDamage += Mathf.Min(amount, u.Health.Current);
                if (u.Health.Current <= amount) killsOne = true;
            }
        }

        /// <summary>Лікування: центр — кожен поранений власний юніт; оцінка пропорційна втраченому HP.</summary>
        private void AddHealSpellCandidates(int handIndex, CardData card)
        {
            float ticks = card.tickInterval > 0f ? card.duration / card.tickInterval : 1f;
            float maxHealPerUnit = card.amount * Mathf.Max(1f, ticks);

            for (int i = 0; i < Unit.All.Count; i++)
            {
                Unit center = Unit.All[i];
                if (center.Team != side.Team || center.Health.IsDead) continue;
                if (center.Health.Current >= center.Health.Max) continue;

                Vector2 pos = center.Health.Position;
                int damagedCount = 0;
                float healable = 0f;
                bool tankHurt = false;
                for (int k = 0; k < Unit.All.Count; k++)
                {
                    Unit u = Unit.All[k];
                    if (u.Team != side.Team || u.Health.IsDead) continue;
                    if (Vector2.Distance(u.Health.Position, pos) > card.radius) continue;
                    float missing = u.Health.Max - u.Health.Current;
                    if (missing <= 0f) continue;
                    damagedCount++;
                    healable += Mathf.Min(missing, maxHealPerUnit);
                    if (u.Health.Max >= TankHealth && u.Health.Normalized < 0.6f) tankHurt = true;
                }

                if (damagedCount < 2 && !tankHurt) continue;

                Candidate c = NewSpellCandidate(handIndex, pos);
                c.Add(healable / 35f - card.cost * 0.3f + 1.5f, "heal missing HP");
                c.Add(ScoreSaveEnergy(card), "save energy");
                candidates.Add(c);
            }
        }

        /// <summary>
        /// Заморозка: (а) >= 2 юніти гравця загрожують нашій вежі — центр на групі;
        /// (б) наш юніт атакує вежу гравця — заморожуємо цю вежу.
        /// </summary>
        private void AddFreezeSpellCandidates(int handIndex, CardData card)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            Team enemyTeam = side.Team.Opponent();

            // (а) група ворогів біля нашої вежі
            for (int l = 0; l < 2; l++)
            {
                Lane lane = (Lane)l;
                Tower own = arena.GetLaneTower(side.Team, lane);
                if (own == null || own.IsDestroyed) continue;

                int count = 0;
                Vector2 sum = Vector2.zero;
                for (int i = 0; i < Unit.All.Count; i++)
                {
                    Unit u = Unit.All[i];
                    if (u.Team != enemyTeam || u.Health.IsDead) continue;
                    if (Vector2.Distance(u.Health.Position, own.Health.Position) > ThreatNearTower) continue;
                    count++;
                    sum += u.Health.Position;
                }
                if (count < 2) continue;

                Candidate c = NewSpellCandidate(handIndex, sum / count);
                c.lane = lane;
                c.Add(3f + count * 1.5f - card.cost * 0.3f, "freeze group at our tower");
                candidates.Add(c);
            }

            // (б) наш юніт б'є вежу гравця
            for (int l = 0; l < 2; l++)
            {
                Lane lane = (Lane)l;
                Tower enemyTower = arena.GetLaneTower(enemyTeam, lane);
                if (enemyTower == null || enemyTower.IsDestroyed) continue;

                int ownNear = 0;
                for (int i = 0; i < Unit.All.Count; i++)
                {
                    Unit u = Unit.All[i];
                    if (u.Team != side.Team || u.Health.IsDead) continue;
                    if (Vector2.Distance(u.Health.Position, enemyTower.Health.Position) <= 3f) ownNear++;
                }
                if (ownNear == 0) continue;

                Candidate c = NewSpellCandidate(handIndex, enemyTower.Health.Position);
                c.lane = lane;
                c.Add(3f + ownNear - card.cost * 0.3f, "freeze enemy tower");
                candidates.Add(c);
            }
        }

        /// <summary>Порожній кандидат для заклинання.</summary>
        private Candidate NewSpellCandidate(int handIndex, Vector2 pos)
        {
            Candidate c = new Candidate();
            c.handIndex = handIndex;
            c.position = pos;
            c.lane = ArenaLayout.Instance.LaneOf(pos);
            c.reason = "spell";
            return c;
        }

        // ------------------------------------------------------------------
        //  Допоміжні обчислення
        // ------------------------------------------------------------------

        /// <summary>Заповнює список карт руки, які можна оплатити.</summary>
        private void CollectAffordable()
        {
            affordable.Clear();
            IReadOnlyList<CardData> hand = side.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                string why;
                if (hand[i] != null && side.CanPlay(i, out why)) affordable.Add(i);
            }
        }

        /// <summary>
        /// Рахує загрозу по лініях: сума (Dps + HP/20) юнітів гравця на половині ШІ;
        /// запам'ятовує тип цілей (повітря/земля) і позицію найближчого до нашої вежі ворога.
        /// </summary>
        private void ComputeThreats()
        {
            ArenaLayout arena = ArenaLayout.Instance;
            Team enemyTeam = side.Team.Opponent();
            for (int l = 0; l < 2; l++)
            {
                threats[l] = new LaneThreat { nearestDist = float.MaxValue };
            }

            for (int i = 0; i < Unit.All.Count; i++)
            {
                Unit u = Unit.All[i];
                if (u.Team != enemyTeam || u.Health.IsDead) continue;
                Vector2 p = u.Health.Position;
                if (!arena.IsOnOwnHalf(p, side.Team)) continue;

                int l = (int)arena.LaneOf(p);
                threats[l].any = true;
                threats[l].amount += u.Data.Dps + u.Health.Max / 20f;
                if (u.Data.isFlying) threats[l].hasAir = true; else threats[l].hasGround = true;

                float d = Vector2.Distance(p, TowerPosition((Lane)l));
                if (d < threats[l].nearestDist)
                {
                    threats[l].nearestDist = d;
                    threats[l].nearest = p;
                }
            }
        }

        /// <summary>Чи є загроза хоча б в одній лінії.</summary>
        private bool AnyThreat()
        {
            return threats[0].any || threats[1].any;
        }

        /// <summary>Наш найміцніший юніт-танк у лінії або null.</summary>
        private Unit FindOwnTank(Lane lane)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            Unit best = null;
            for (int i = 0; i < Unit.All.Count; i++)
            {
                Unit u = Unit.All[i];
                if (u.Team != side.Team || u.Health.IsDead) continue;
                if (u.Health.Max < TankHealth) continue;
                if (arena.LaneOf(u.Health.Position) != lane) continue;
                if (best == null || u.Health.Max > best.Health.Max) best = u;
            }
            return best;
        }

        /// <summary>Позиція нашої вежі в лінії.</summary>
        private Vector2 TowerPosition(Lane lane)
        {
            Tower t = ArenaLayout.Instance.GetLaneTower(side.Team, lane);
            return t != null ? t.Health.Position : Vector2.zero;
        }

        /// <summary>Точка трохи попереду нашої вежі (у бік річки).</summary>
        private Vector2 TowerFrontPosition(Lane lane)
        {
            return TowerPosition(lane) + new Vector2(0f, side.Team.Forward() * 1.3f);
        }

        /// <summary>Точка біля мосту на нашому березі (по x — як у вежі цієї лінії).</summary>
        private Vector2 BridgePosition(Lane lane)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            return new Vector2(TowerPosition(lane).x, arena.RiverY - side.Team.Forward() * 1.0f);
        }
    }
}

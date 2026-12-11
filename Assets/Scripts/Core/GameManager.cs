using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneTowers
{
    /// <summary>
    /// Головний менеджер матчу: таймер, відлік, стани (Countdown/Playing/Finished),
    /// правила завершення та визначення переможця. Синглтон сцени Arena.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private PlayerSide playerSide;
        [SerializeField] private PlayerSide enemySide;
        [SerializeField] private ArenaLayout arena;
        [SerializeField] private AIController ai;

        /// <summary>Єдиний екземпляр у сцені.</summary>
        public static GameManager Instance { get; private set; }

        public GameConfig Config => config;
        public MatchState State { get; private set; } = MatchState.Countdown;
        /// <summary>Скільки секунд бою залишилось.</summary>
        public float TimeLeft { get; private set; }
        /// <summary>Чи триває остання хвилина (енергія x2).</summary>
        public bool IsLastMinute { get; private set; }
        public MatchResult Result { get; private set; } = MatchResult.None;
        /// <summary>Зірки гравця (0–3): по 1 за знищену ворожу вежу, усі 3 за фортецю.</summary>
        public int PlayerStars { get; private set; }
        /// <summary>Карти, що щойно відкрились після завершення цього матчу.</summary>
        public IReadOnlyList<CardData> NewlyUnlockedCards { get; private set; } = Array.Empty<CardData>();
        /// <summary>Чи йде зараз навчальний бій.</summary>
        public bool IsTutorial => MatchSettings.IsTutorial;
        public MatchStats Stats { get; private set; }
        /// <summary>Скільки секунд залишилось до початку бою.</summary>
        public float CountdownLeft { get; private set; }
        public PlayerSide PlayerSide => playerSide;
        public PlayerSide EnemySide => enemySide;
        public AIController AI => ai;

        /// <summary>Множник швидкості енергії: 1 звичайно, lastMinuteEnergyMultiplier в останню хвилину.</summary>
        public float EnergyRateMultiplier => IsLastMinute ? config.lastMinuteEnergyMultiplier : 1f;

        /// <summary>Подія: змінився стан матчу.</summary>
        public event Action<MatchState> StateChanged;
        /// <summary>Подія: почалась остання хвилина.</summary>
        public event Action LastMinuteStarted;
        /// <summary>Подія: матч завершено (результат з погляду гравця).</summary>
        public event Action<MatchResult> MatchEnded;

        private int lastCountdownTick;
        private readonly List<Tower> subscribedTowers = new List<Tower>();

        /// <summary>Ініціалізація: синглтон, статистика, колоди та енергія обох сторін.</summary>
        private void Awake()
        {
            Instance = this;
            Stats = new MatchStats();
            TimeLeft = config.matchDuration;
            CountdownLeft = config.countdownSeconds;
            InitSides();
        }

        /// <summary>Підписки на події та старт відліку.</summary>
        private void Start()
        {
            if (arena == null) arena = ArenaLayout.Instance;

            Health.AnyDamaged += OnAnyDamaged;
            SubscribeTowers(Team.Player);
            SubscribeTowers(Team.Enemy);

            if (MatchSettings.IsTutorial)
            {
                if (ai != null) ai.enabled = false;
                if (arena != null)
                {
                    Tower[] playerBuildings = arena.GetBuildings(Team.Player);
                    for (int i = 0; i < playerBuildings.Length; i++)
                        if (playerBuildings[i] != null && playerBuildings[i].Health != null)
                            playerBuildings[i].Health.Invulnerable = true;
                }
                CountdownLeft = 0f;
                SetState(MatchState.Playing);
                return;
            }

            lastCountdownTick = Mathf.CeilToInt(CountdownLeft);
            if (lastCountdownTick > 0) AudioManager.Play(SfxId.Countdown, 0f);
            SetState(MatchState.Countdown);
        }

        /// <summary>Відписка від статичних подій і подій веж, щоб не лишилось застарілих підписок.</summary>
        private void OnDestroy()
        {
            Health.AnyDamaged -= OnAnyDamaged;
            for (int i = 0; i < subscribedTowers.Count; i++)
                if (subscribedTowers[i] != null) subscribedTowers[i].Destroyed -= OnTowerDestroyed;
            subscribedTowers.Clear();
            if (Instance == this) Instance = null;
        }

        /// <summary>Готує колоди: гравець — з MatchSettings (з урахуванням відкритих карт), суперник — за складністю.</summary>
        private void InitSides()
        {
            if (MatchSettings.IsTutorial)
            {
                List<CardData> tutorialDeck = BuildTutorialDeck();
                if (playerSide != null)
                {
                    playerSide.Init(config, tutorialDeck, false);
                    if (playerSide.Energy != null) playerSide.Energy.FillToMax();
                }
                if (enemySide != null) enemySide.Init(config, config.defaultDeck, false);
                return;
            }

            List<CardData> playerDeck;
            if (MatchSettings.IsSimulator)
            {
                string reason;
                playerDeck = MatchSettings.PlayerDeck;
                if (playerDeck == null || !config.IsDeckValid(playerDeck, out reason))
                    playerDeck = new List<CardData>(config.defaultDeck);
            }
            else
            {
                playerDeck = CardUnlocks.GetValidUnlockedDeck(config, MatchSettings.PlayerDeck);
            }

            List<CardData> enemyDeck;
            if (MatchSettings.Difficulty == Difficulty.Easy) enemyDeck = new List<CardData>(config.defaultDeck);
            else enemyDeck = BuildRandomValidDeck();

            if (playerSide != null) playerSide.Init(config, playerDeck, true);
            if (enemySide != null) enemySide.Init(config, enemyDeck, true);
        }

        /// <summary>Фіксована рука для навчання: Лицар, Чарострілець, Метеор, Фенікс (+ запас у черзі).</summary>
        private List<CardData> BuildTutorialDeck()
        {
            string[] order = { "knight", "archer", "meteor", "drake", "knight", "archer" };
            List<CardData> deck = new List<CardData>();
            for (int i = 0; i < order.Length; i++)
            {
                CardData c = FindCard(order[i]);
                if (c != null) deck.Add(c);
            }
            if (deck.Count < config.handSize) return new List<CardData>(config.defaultDeck);
            return deck;
        }

        private CardData FindCard(string id)
        {
            if (config == null || config.allCards == null) return null;
            for (int i = 0; i < config.allCards.Length; i++)
                if (config.allCards[i] != null && config.allCards[i].id == id) return config.allCards[i];
            return null;
        }

        /// <summary>Випадкова коректна колода з усіх карт; якщо не вийшло — стандартна.</summary>
        private List<CardData> BuildRandomValidDeck()
        {
            List<CardData> pool = new List<CardData>(config.allCards);
            string reason;
            for (int attempt = 0; attempt < 200; attempt++)
            {
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int j = UnityEngine.Random.Range(0, i + 1);
                    CardData tmp = pool[i];
                    pool[i] = pool[j];
                    pool[j] = tmp;
                }
                if (pool.Count < config.deckSize) break;
                List<CardData> deck = pool.GetRange(0, config.deckSize);
                if (config.IsDeckValid(deck, out reason)) return deck;
            }
            return new List<CardData>(config.defaultDeck);
        }

        /// <summary>Підписується на знищення всіх будівель команди.</summary>
        private void SubscribeTowers(Team team)
        {
            if (arena == null) return;
            Tower[] buildings = arena.GetBuildings(team);
            for (int i = 0; i < buildings.Length; i++)
            {
                if (buildings[i] == null) continue;
                buildings[i].Destroyed += OnTowerDestroyed;
                subscribedTowers.Add(buildings[i]);
            }
        }

        /// <summary>Щокадру: відлік перед боєм або таймер матчу.</summary>
        private void Update()
        {
            if (State == MatchState.Countdown) UpdateCountdown();
            else if (State == MatchState.Playing) UpdatePlaying();
        }

        /// <summary>Відлік перед боєм з звуком щосекунди.</summary>
        private void UpdateCountdown()
        {
            CountdownLeft -= Time.deltaTime;
            int tick = Mathf.CeilToInt(CountdownLeft);
            if (tick < lastCountdownTick && tick > 0) AudioManager.Play(SfxId.Countdown, 0f);
            lastCountdownTick = tick;

            if (CountdownLeft <= 0f)
            {
                CountdownLeft = 0f;
                SetState(MatchState.Playing);
            }
        }

        /// <summary>Таймер бою, вхід в останню хвилину та завершення за часом.</summary>
        private void UpdatePlaying()
        {
            if (MatchSettings.IsTutorial) return;
            TimeLeft -= Time.deltaTime;

            if (!IsLastMinute && TimeLeft <= config.lastMinuteDuration)
            {
                IsLastMinute = true;
                AudioManager.Play(SfxId.LastMinute, 0f);
                if (AudioManager.Instance != null) AudioManager.Instance.SetIntense(true);
                LastMinuteStarted?.Invoke();
            }

            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                FinishMatch(DecideByTimeout());
            }
        }

        /// <summary>Шкода зараховується команді джерела (якщо воно відоме).</summary>
        private void OnAnyDamaged(Health target, float amount, Health source)
        {
            if (source == null || State != MatchState.Playing) return;
            Stats.Get(source.Team).damageDealt += amount;
        }

        /// <summary>
        /// Знищена будівля: зараховуємо її супернику; знищення фортеці одразу завершує матч
        /// (власник фортеці програє).
        /// </summary>
        private void OnTowerDestroyed(Tower tower)
        {
            if (State != MatchState.Playing) return;
            Stats.Get(tower.Team.Opponent()).towersDestroyed++;

            if (tower.IsFortress)
                FinishMatch(tower.Team == Team.Player ? MatchResult.Defeat : MatchResult.Victory);
        }

        /// <summary>
        /// Результат за часом: перемагає той, хто знищив більше ворожих будівель;
        /// якщо порівну — той, у кого більше сумарне здоров'я своїх будівель; інакше нічия.
        /// </summary>
        private MatchResult DecideByTimeout()
        {
            int playerKills = CountDestroyed(Team.Enemy);   // скільки будівель ворога знищив гравець
            int enemyKills = CountDestroyed(Team.Player);
            if (playerKills != enemyKills)
                return playerKills > enemyKills ? MatchResult.Victory : MatchResult.Defeat;

            float playerHp = TotalBuildingHealth(Team.Player);
            float enemyHp = TotalBuildingHealth(Team.Enemy);
            if (Mathf.Approximately(playerHp, enemyHp)) return MatchResult.Draw;
            return playerHp > enemyHp ? MatchResult.Victory : MatchResult.Defeat;
        }

        /// <summary>Кількість знищених будівель команди.</summary>
        private int CountDestroyed(Team team)
        {
            if (arena == null) return 0;
            int count = 0;
            Tower[] buildings = arena.GetBuildings(team);
            for (int i = 0; i < buildings.Length; i++)
                if (buildings[i] != null && buildings[i].IsDestroyed) count++;
            return count;
        }

        /// <summary>Сумарне поточне здоров'я цілих будівель команди.</summary>
        private float TotalBuildingHealth(Team team)
        {
            if (arena == null) return 0f;
            float sum = 0f;
            Tower[] buildings = arena.GetBuildings(team);
            for (int i = 0; i < buildings.Length; i++)
                if (buildings[i] != null && !buildings[i].IsDestroyed) sum += buildings[i].Health.Current;
            return sum;
        }

        /// <summary>Рахує зірки (0–3) для команди: 3 за знищену ворожу фортецю, інакше кількість знищених ворожих веж.</summary>
        public int CalculateStars(Team scorer)
        {
            if (arena == null) return 0;
            Team target = scorer.Opponent();
            Tower fortress = arena.GetFortress(target);
            if (fortress != null && fortress.IsDestroyed) return 3;

            int stars = 0;
            Tower left = arena.GetLaneTower(target, Lane.Left);
            Tower right = arena.GetLaneTower(target, Lane.Right);
            if (left != null && left.IsDestroyed) stars++;
            if (right != null && right.IsDestroyed) stars++;
            return stars;
        }

        /// <summary>Завершує матч: стан Finished, зірки, статистика гравця, звук результату, подія MatchEnded.</summary>
        private void FinishMatch(MatchResult result)
        {
            if (State == MatchState.Finished) return;
            Result = result;
            PlayerStars = CalculateStars(Team.Player);

            if (!MatchSettings.IsTutorial && !MatchSettings.IsSimulator)
            {
                int winsBefore = PlayerStats.Wins;
                PlayerStats.RecordMatch(result, PlayerStars);
                NewlyUnlockedCards = CardUnlocks.GetNewlyUnlocked(config, winsBefore, PlayerStats.Wins);
            }
            else
            {
                NewlyUnlockedCards = Array.Empty<CardData>();
            }

            SetState(MatchState.Finished);

            if (AudioManager.Instance != null) AudioManager.Instance.SetIntense(false);
            switch (result)
            {
                case MatchResult.Victory: AudioManager.Play(SfxId.Victory, 0f); break;
                case MatchResult.Defeat: AudioManager.Play(SfxId.Defeat, 0f); break;
                default: AudioManager.Play(SfxId.Draw, 0f); break;
            }
            MatchEnded?.Invoke(result);
        }

        /// <summary>Змінює стан і сповіщає підписників.</summary>
        private void SetState(MatchState newState)
        {
            State = newState;
            StateChanged?.Invoke(newState);
        }

        /// <summary>Сторона за командою.</summary>
        public PlayerSide GetSide(Team team)
        {
            return team == Team.Player ? playerSide : enemySide;
        }

        /// <summary>Перезапуск матчу через екран завантаження.</summary>
        public void Restart()
        {
            SceneLoader.Load(SceneManager.GetActiveScene().name);
        }

        /// <summary>Миттєвий перезапуск активної сцени без екрана завантаження (для редакторних тестів).</summary>
        public void RestartImmediate()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>Повернення в головне меню через екран завантаження.</summary>
        public void LoadMenu()
        {
            SceneLoader.Load("MainMenu");
        }

        /// <summary>Допоміжний метод для меню: завантажує сцену матчу через екран завантаження.</summary>
        public static void StartMatchScene()
        {
            SceneLoader.Load("Arena");
        }
    }
}

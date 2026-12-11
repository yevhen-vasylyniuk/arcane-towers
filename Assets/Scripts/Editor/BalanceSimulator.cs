using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Автотест балансу: кілька матчів поспіль, у яких ОБИДВІ сторони керує AIController
    /// з випадковими коректними колодами. Гра йде прискорено (фіксований крок часу),
    /// результат записується в Docs/BALANCE_SIM.md: хто виграв, відсоток перемог кожної карти,
    /// помилки під час бою. Меню: Arcane Towers → Run Balance Simulation.
    /// </summary>
    [InitializeOnLoad]
    public static class BalanceSimulator
    {
        private const string KActive = "ArcaneSim.active";
        private const string KTotal = "ArcaneSim.total";
        private const string ReportPath = "Docs/BALANCE_SIM.md";
        private const float StepSeconds = 0.05f;      // ігровий час одного кадру симуляції
        private const double WatchdogSeconds = 1500;  // аварійна зупинка, якщо щось зависло

        private enum Phase { Boot, WaitNewMatch, Running, Done }

        /// <summary>Підсумок одного матчу.</summary>
        private class MatchRecord
        {
            public MatchResult result;
            public float timeLeft;
            public int playerTowersLost, enemyTowersLost;
            public float playerHp, enemyHp;
            public List<CardData> playerDeck, enemyDeck;
        }

        /// <summary>Статистика однієї карти за всі матчі.</summary>
        private class CardStat
        {
            public int decks;
            public float wins;
            public int plays;
        }

        // Стан живе лише в межах Play Mode (перезавантаження домену його скидає — це нормально).
        private static Phase phase = Phase.Boot;
        private static int matchIndex;
        private static GameManager previousManager;
        private static GameManager currentManager;
        private static double startedAt;
        private static PlayerStats.Snapshot statsBefore;
        private static readonly List<MatchRecord> records = new List<MatchRecord>();
        private static readonly Dictionary<CardData, CardStat> cardStats = new Dictionary<CardData, CardStat>();
        private static readonly List<string> errors = new List<string>();

        static BalanceSimulator()
        {
            EditorApplication.update += Tick;
        }

        [MenuItem("Arcane Towers/Run Balance Simulation (10 matches)")]
        public static void RunFromMenu()
        {
            Begin(10);
        }

        /// <summary>Вхід для пакетного режиму: -executeMethod ...BalanceSimulator.SimulateBatch [-simMatches N].</summary>
        public static void SimulateBatch()
        {
            int count = 10;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-simMatches") int.TryParse(args[i + 1], out count);
            Begin(Mathf.Max(1, count));
        }

        private static void Begin(int matches)
        {
            EditorSceneManager.OpenScene(BuilderArenaScene.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(KActive, true);
            SessionState.SetInt(KTotal, matches);
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(KActive, false)) return;

            if (!EditorApplication.isPlaying)
            {
                // Після виходу з Play Mode: у пакетному режимі закриваємо редактор.
                if (phase == Phase.Done && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.SetBool(KActive, false);
                    phase = Phase.Boot;
                    if (Application.isBatchMode) EditorApplication.Exit(errors.Count > 0 ? 3 : 0);
                }
                return;
            }

            switch (phase)
            {
                case Phase.Boot: Boot(); break;
                case Phase.WaitNewMatch: WaitNewMatch(); break;
                case Phase.Running: Running(); break;
            }

            if (phase != Phase.Done && EditorApplication.timeSinceStartup - startedAt > WatchdogSeconds)
            {
                errors.Add("WATCHDOG: симуляція не завершилась вчасно");
                Finish();
            }
        }

        /// <summary>Перший кадр у Play Mode: налаштовує прискорений час і запускає перший матч.</summary>
        private static void Boot()
        {
            if (GameManager.Instance == null) return;
            startedAt = EditorApplication.timeSinceStartup;
            statsBefore = PlayerStats.CaptureSnapshot();
            MatchSettings.IsSimulator = true;
            MatchSettings.IsTutorial = false;
            records.Clear();
            cardStats.Clear();
            errors.Clear();
            matchIndex = 0;

            Application.logMessageReceived += OnLog;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureDeltaTime = StepSeconds;
            AudioListener.volume = 0f;

            StartNextMatch();
        }

        /// <summary>Готує налаштування матчу і перезавантажує сцену.</summary>
        private static void StartNextMatch()
        {
            GameManager gm = GameManager.Instance;
            MatchSettings.Difficulty = Difficulty.Hard;
            MatchSettings.PlayerDeck = RandomDeck(gm.Config);
            previousManager = gm;
            phase = Phase.WaitNewMatch;
            gm.RestartImmediate();
        }

        /// <summary>Чекає на новий GameManager після перезавантаження сцени і садить ШІ за гравця.</summary>
        private static void WaitNewMatch()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm == previousManager) return;
            currentManager = gm;

            var aiObject = new GameObject("SimPlayerAI");
            AIController ai = aiObject.AddComponent<AIController>();
            var so = new SerializedObject(ai);
            so.FindProperty("side").objectReferenceValue = gm.PlayerSide;
            so.ApplyModifiedPropertiesWithoutUndo();

            gm.PlayerSide.CardPlayed += OnCardPlayed;
            gm.EnemySide.CardPlayed += OnCardPlayed;
            phase = Phase.Running;
        }

        private static void Running()
        {
            GameManager gm = currentManager;
            if (gm == null) { errors.Add("GameManager зник під час матчу"); Finish(); return; }
            if (gm.State != MatchState.Finished) return;

            var record = new MatchRecord();
            record.result = gm.Result;
            record.timeLeft = gm.TimeLeft;
            record.playerDeck = DeckOf(gm.PlayerSide);
            record.enemyDeck = DeckOf(gm.EnemySide);
            SumBuildings(Team.Player, out record.playerTowersLost, out record.playerHp);
            SumBuildings(Team.Enemy, out record.enemyTowersLost, out record.enemyHp);
            records.Add(record);

            float playerScore = record.result == MatchResult.Victory ? 1f : record.result == MatchResult.Draw ? 0.5f : 0f;
            CountDeck(record.playerDeck, playerScore);
            CountDeck(record.enemyDeck, 1f - playerScore);

            Debug.Log("[Sim] матч " + (matchIndex + 1) + ": " + record.result + ", лишилось " + record.timeLeft.ToString("0") + " с");
            matchIndex++;
            if (matchIndex >= SessionState.GetInt(KTotal, 1)) Finish();
            else StartNextMatch();
        }

        private static void Finish()
        {
            Application.logMessageReceived -= OnLog;
            Time.captureDeltaTime = 0f;
            MatchSettings.IsSimulator = false;

            PlayerStats.Snapshot after = PlayerStats.CaptureSnapshot();
            if (after.battlesPlayed != statsBefore.battlesPlayed
                || after.wins != statsBefore.wins
                || after.threeStarWins != statsBefore.threeStarWins
                || after.currentStreak != statsBefore.currentStreak
                || after.bestStreak != statsBefore.bestStreak)
            {
                errors.Add("PlayerStats змінився під час симуляції балансу!");
            }
            else
            {
                Debug.Log("[Sim] PlayerStats unchanged OK (battles=" + after.battlesPlayed + ", wins=" + after.wins + ")");
            }

            WriteReport();
            phase = Phase.Done;
            EditorApplication.ExitPlaymode();
        }

        // ------------------------------------------------------------------ збір даних

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (errors.Count < 30) errors.Add(type + ": " + condition + "\n" + stackTrace);
        }

        private static void OnCardPlayed(CardData card, Vector2 position)
        {
            Stat(card).plays++;
        }

        private static CardStat Stat(CardData card)
        {
            CardStat stat;
            if (!cardStats.TryGetValue(card, out stat)) { stat = new CardStat(); cardStats[card] = stat; }
            return stat;
        }

        private static void CountDeck(List<CardData> deck, float score)
        {
            for (int i = 0; i < deck.Count; i++)
            {
                CardStat stat = Stat(deck[i]);
                stat.decks++;
                stat.wins += score;
            }
        }

        private static List<CardData> DeckOf(PlayerSide side)
        {
            var deck = new List<CardData>(side.Cards.Hand);
            deck.AddRange(side.Cards.Queue);
            return deck;
        }

        private static void SumBuildings(Team team, out int lost, out float hp)
        {
            lost = 0;
            hp = 0f;
            Tower[] buildings = ArenaLayout.Instance.GetBuildings(team);
            for (int i = 0; i < buildings.Length; i++)
            {
                if (buildings[i] == null) continue;
                if (buildings[i].IsDestroyed) lost++;
                else hp += buildings[i].Health.Current;
            }
        }

        /// <summary>Випадкова колода, що проходить перевірку правил (мін. 4 війська і 1 заклинання).</summary>
        private static List<CardData> RandomDeck(GameConfig config)
        {
            var pool = new List<CardData>(config.allCards);
            string reason;
            for (int attempt = 0; attempt < 200; attempt++)
            {
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    CardData tmp = pool[i]; pool[i] = pool[j]; pool[j] = tmp;
                }
                var deck = pool.GetRange(0, config.deckSize);
                if (config.IsDeckValid(deck, out reason)) return deck;
            }
            return new List<CardData>(config.defaultDeck);
        }

        // ------------------------------------------------------------------ звіт

        private static void WriteReport()
        {
            int wins = 0, losses = 0, draws = 0, byFortress = 0;
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].result == MatchResult.Victory) wins++;
                else if (records[i].result == MatchResult.Defeat) losses++;
                else draws++;
                if (records[i].timeLeft > 0.5f) byFortress++;
            }

            var sb = new StringBuilder();
            sb.AppendLine("# Симуляція балансу (ШІ проти ШІ)");
            sb.AppendLine();
            sb.AppendLine("Обидві сторони керує `AIController` (складність «Важко») з випадковими коректними колодами.");
            sb.AppendLine("Звіт створено автоматично: меню **Arcane Towers → Run Balance Simulation**.");
            sb.AppendLine();
            sb.AppendLine("- Матчів: **" + records.Count + "**");
            sb.AppendLine("- Нижня сторона (сині): " + wins + " перемог, верхня (червоні): " + losses + ", нічиїх: " + draws);
            sb.AppendLine("- Завершено знищенням фортеці: " + byFortress + ", за часом: " + (records.Count - byFortress));
            sb.AppendLine("- Помилок під час бою: " + errors.Count);
            sb.AppendLine();
            sb.AppendLine("## Карти");
            sb.AppendLine("| Карта | Ціна | У колодах | Перемог колод з нею | Зіграно разів |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (KeyValuePair<CardData, CardStat> pair in cardStats)
            {
                CardStat s = pair.Value;
                string rate = s.decks > 0 ? (100f * s.wins / s.decks).ToString("0") + " %" : "—";
                sb.AppendLine("| " + pair.Key.displayName + " | " + pair.Key.cost + " | " + s.decks + " | " + rate + " | " + s.plays + " |");
            }
            sb.AppendLine();
            sb.AppendLine("## Матчі");
            sb.AppendLine("| № | Результат для синіх | Лишилось часу | Втрачено споруд (сині / червоні) | HP споруд (сині / червоні) | Колода синіх | Колода червоних |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            for (int i = 0; i < records.Count; i++)
            {
                MatchRecord r = records[i];
                sb.AppendLine("| " + (i + 1) + " | " + r.result + " | " + r.timeLeft.ToString("0") + " с | "
                    + r.playerTowersLost + " / " + r.enemyTowersLost + " | "
                    + r.playerHp.ToString("0") + " / " + r.enemyHp.ToString("0") + " | "
                    + DeckNames(r.playerDeck) + " | " + DeckNames(r.enemyDeck) + " |");
            }
            if (errors.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("## Помилки");
                for (int i = 0; i < errors.Count; i++) sb.AppendLine("```\n" + errors[i] + "\n```");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, sb.ToString(), Encoding.UTF8);
            Debug.Log("[Sim] звіт: " + ReportPath);
        }

        private static string DeckNames(List<CardData> deck)
        {
            var names = new List<string>();
            for (int i = 0; i < deck.Count; i++) names.Add(deck[i].displayName);
            names.Sort();
            return string.Join(", ", names);
        }
    }
}

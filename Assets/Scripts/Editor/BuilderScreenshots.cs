using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Знімки екрана та автоматична перевірка сцен і навчання в Play Mode (1080×1920):
    /// 0: Loading (знімок loading + переходи Loading -> MainMenu OK і MainMenu -> Arena OK),
    /// 1: MainMenu (menu, menu_cards_locked, menu_cards, menu_profile, menu_profile_edit, menu_settings, menu_howto),
    /// 2: Arena звичайний матч (arena, arena_phoenix, arena_volume, arena_result із зірками та розблокуванням),
    /// 3: Arena навчальний бій від кроку 1 до «Навчання пройдено!» (tutorial_step2, tutorial_step4, лог TUTORIAL OK).
    /// Після завершення відновлює початкові значення PlayerStats і tutorial_done.
    /// </summary>
    [InitializeOnLoad]
    public static class BuilderScreenshots
    {
        private const string KJob = "ArcaneCap.job";
        private const string KStep = "ArcaneCap.step";
        private const string KSub = "ArcaneCap.sub";
        private const string KT0 = "ArcaneCap.t0";
        private const string KStart = "ArcaneCap.start";
        private const string KSavedB = "ArcaneCap.sb";
        private const string KSavedW = "ArcaneCap.sw";
        private const string KSavedS = "ArcaneCap.ss";
        private const string KSavedC = "ArcaneCap.sc";
        private const string KSavedBest = "ArcaneCap.sbest";
        private const string KSavedTut = "ArcaneCap.stut";
        private const string KTutWait = "ArcaneCap.tw";
        private const string OutDir = "Docs/Screenshots";
        private const double Watchdog = 480.0;

        private static PlayerStats.Snapshot tutorialStatsBefore;

        static BuilderScreenshots()
        {
            EditorApplication.update += Tick;
        }

        /// <summary>Виставляє статичні прапорці MatchSettings одразу після перезавантаження домену перед Awake сцени.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyJobFlagsBeforeSceneLoad()
        {
            int job = SessionState.GetInt(KJob, -1);
            if (job < 0) return;
            MatchSettings.IsSimulator = false;
            MatchSettings.IsTutorial = (job == 3);
            AudioListener.volume = 0f;   // автоматичні перевірки йдуть без звуку
        }

        /// <summary>Запускає серію знімків і перевірку навчання.</summary>
        public static void Start()
        {
            if (!File.Exists(BuilderLoadingScene.ScenePath) || !File.Exists(BuilderMenuScene.ScenePath) || !File.Exists(BuilderArenaScene.ScenePath))
                ArcaneTowersBuilder.BuildAll();
            Directory.CreateDirectory(OutDir);

            // Зберігаємо реальну статистику й прапорець навчання, щоб повернути їх після знімків.
            PlayerStats.Snapshot snap = PlayerStats.CaptureSnapshot();
            SessionState.SetInt(KSavedB, snap.battlesPlayed);
            SessionState.SetInt(KSavedW, snap.wins);
            SessionState.SetInt(KSavedS, snap.threeStarWins);
            SessionState.SetInt(KSavedC, snap.currentStreak);
            SessionState.SetInt(KSavedBest, snap.bestStreak);
            SessionState.SetInt(KSavedTut, TutorialDirector.IsTutorialDone ? 1 : 0);

            SessionState.SetInt(KJob, 0);
            SessionState.SetInt(KStep, 0);
            SessionState.SetInt(KSub, 0);
            SessionState.SetFloat(KStart, (float)EditorApplication.timeSinceStartup);
            Debug.Log("[Capture] старт");
        }

        private static float Now() { return (float)EditorApplication.timeSinceStartup; }

        private static void RestorePlayerPrefs()
        {
            PlayerStats.ApplySnapshot(new PlayerStats.Snapshot
            {
                battlesPlayed = SessionState.GetInt(KSavedB, 0),
                wins = SessionState.GetInt(KSavedW, 0),
                threeStarWins = SessionState.GetInt(KSavedS, 0),
                currentStreak = SessionState.GetInt(KSavedC, 0),
                bestStreak = SessionState.GetInt(KSavedBest, 0)
            });
            TutorialDirector.SetTutorialDone(SessionState.GetInt(KSavedTut, 0) != 0);
            MatchSettings.IsTutorial = false;
            MatchSettings.IsSimulator = false;
        }

        private static void Tick()
        {
            int job = SessionState.GetInt(KJob, -1);
            if (job < 0) return;

            if (Now() - SessionState.GetFloat(KStart, 0f) > Watchdog)
            {
                Debug.LogError("[Capture] перевищено ліміт часу");
                RestorePlayerPrefs();
                SessionState.SetInt(KJob, -1);
                EditorApplication.Exit(2);
                return;
            }

            int step = SessionState.GetInt(KStep, 0);
            if (!EditorApplication.isPlaying)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                if (step == 0)
                {
                    string path = job == 0 ? BuilderLoadingScene.ScenePath
                                : job == 1 ? BuilderMenuScene.ScenePath
                                           : BuilderArenaScene.ScenePath;

                    // Налаштування перед входом у Play Mode для кожної сцени.
                    if (job == 0)
                    {
                        MatchSettings.IsTutorial = false;
                        MatchSettings.IsSimulator = false;
                    }
                    else if (job == 1)
                    {
                        MatchSettings.IsTutorial = false;
                        MatchSettings.IsSimulator = false;
                        PlayerStats.ApplySnapshot(new PlayerStats.Snapshot());
                        TutorialDirector.SetTutorialDone(true);
                    }
                    else if (job == 2)
                    {
                        MatchSettings.IsTutorial = false;
                        MatchSettings.IsSimulator = false;
                        // 0 перемог на старті арени, щоб перемога в 3 зірки ще й показала «Нова карта: Кістяки!».
                        PlayerStats.ApplySnapshot(new PlayerStats.Snapshot());
                    }
                    else if (job == 3)
                    {
                        MatchSettings.IsTutorial = true;
                        MatchSettings.IsSimulator = false;
                        TutorialDirector.SetTutorialDone(false);
                    }

                    EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    SessionState.SetInt(KStep, 1);
                    SessionState.SetInt(KSub, 0);
                    EditorApplication.EnterPlaymode();
                }
                else if (step == 99)
                {
                    job++;
                    SessionState.SetInt(KStep, 0);
                    if (job >= 4)
                    {
                        RestorePlayerPrefs();
                        SessionState.SetInt(KJob, -1);
                        Debug.Log("[Capture] готово");
                        EditorApplication.Exit(0);
                    }
                    else SessionState.SetInt(KJob, job);
                }
                return;
            }

            // Play Mode.
            AudioListener.volume = 0f;
            if (step == 1)
            {
                if (job == 3) tutorialStatsBefore = PlayerStats.CaptureSnapshot();
                SessionState.SetInt(KStep, 2);
                SessionState.SetFloat(KT0, Now());
                SessionState.SetFloat(KTutWait, Now());
                FixCanvasScale();
                return;
            }
            if (step != 2) return;

            float e = Now() - SessionState.GetFloat(KT0, 0f);
            int sub = SessionState.GetInt(KSub, 0);
            bool done = job == 0 ? LoadingScript(e, ref sub)
                      : job == 1 ? MenuScript(e, ref sub)
                      : job == 2 ? ArenaScript(e, ref sub)
                                 : TutorialScript(e, ref sub);
            SessionState.SetInt(KSub, sub);
            if (done)
            {
                SessionState.SetInt(KStep, 99);
                EditorApplication.ExitPlaymode();
            }
        }

        // ------------------------------------------------------------------ сценарії

        /// <summary>
        /// Знімок екрана завантаження, а далі перевірка переходів: Loading → MainMenu і MainMenu → Loading → Arena.
        /// Результат пишеться в лог рядком "[Capture] перехід ... OK" або помилкою.
        /// </summary>
        private static bool LoadingScript(float e, ref int sub)
        {
            string active = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            switch (sub)
            {
                case 0: // посередині завантаження (~50 % смуги), до переходу в MainMenu
                    if (e > 0.9f) { Shot("loading"); sub = 1; }
                    break;
                case 1:
                    if (active == "MainMenu")
                    {
                        Debug.Log("[Capture] перехід Loading -> MainMenu OK за " + e.ToString("0.0") + " с");
                        MatchSettings.IsTutorial = false;
                        SceneLoader.Load("Arena");
                        sub = 2;
                    }
                    else if (e > 10f) { Debug.LogError("[Capture] перехід Loading -> MainMenu НЕ відбувся"); return true; }
                    break;
                case 2:
                    if (active == "Arena")
                    {
                        Debug.Log("[Capture] перехід MainMenu -> Arena OK за " + e.ToString("0.0") + " с");
                        return true;
                    }
                    if (e > 20f) { Debug.LogError("[Capture] перехід MainMenu -> Arena НЕ відбувся"); return true; }
                    break;
            }
            return false;
        }

        private static bool MenuScript(float e, ref int sub)
        {
            switch (sub)
            {
                case 0:
                    if (e > 1.2f)
                    {
                        Shot("menu");
                        Click("TabCardsButton");
                        sub = 1;
                    }
                    break;
                case 1:
                    if (e > 2.0f)
                    {
                        // 0 перемог: Кістяки та Крижаний шторм заблоковані.
                        Shot("menu_cards_locked");
                        PlayerStats.ApplySnapshot(new PlayerStats.Snapshot
                        {
                            battlesPlayed = 12,
                            wins = 7,
                            threeStarWins = 4,
                            currentStreak = 3,
                            bestStreak = 5
                        });
                        sub = 2;
                    }
                    break;
                case 2:
                    if (e > 2.6f)
                    {
                        // 7 перемог: усі 10 карт відкриті.
                        Shot("menu_cards");
                        Click("TabBattleButton");
                        Click("ProfilePlate");
                        sub = 3;
                    }
                    break;
                case 3:
                    if (e > 3.3f)
                    {
                        Shot("menu_profile");
                        Click("EditNicknameButton");
                        sub = 4;
                    }
                    break;
                case 4:
                    if (e > 3.9f)
                    {
                        Shot("menu_profile_edit");
                        Click("ProfileCloseButton");
                        Click("SettingsButton");
                        Click("DifficultyВажко");
                        sub = 5;
                    }
                    break;
                case 5:
                    if (e > 4.6f)
                    {
                        Shot("menu_settings");
                        Click("DifficultyНормально");
                        Click("HowToButton");
                        sub = 6;
                    }
                    break;
                case 6:
                    if (e > 5.3f)
                    {
                        Shot("menu_howto");
                        Click("HowToCloseButton");
                        Click("SettingsCloseButton");
                        return true;
                    }
                    break;
            }
            return false;
        }

        private static bool ArenaScript(float e, ref int sub)
        {
            GameManager gm = GameManager.Instance;
            switch (sub)
            {
                case 0:
                    if (e > 5f && gm != null && gm.State == MatchState.Playing)
                    {
                        PlayAny(gm, new Vector2(-3f, -2.4f));
                        sub = 1;
                    }
                    break;
                case 1:
                    if (e > 9f && gm != null)
                    {
                        PlayAny(gm, new Vector2(3f, -2.2f));
                        sub = 2;
                    }
                    break;
                case 2:
                    if (e > 17f)
                    {
                        Shot("arena");
                        SpawnPhoenixEggForShot(gm);
                        sub = 5;
                    }
                    break;
                case 5:
                    if (e > 17.6f)
                    {
                        Shot("arena_phoenix");
                        Click("SettingsButton");
                        sub = 4;
                    }
                    break;
                case 4:
                    if (e > 18.6f)
                    {
                        Shot("arena_volume");
                        Click("SettingsButton");
                        SpawnBuildingsForShot(gm);
                        SessionState.SetFloat(KTutWait, Now());
                        sub = 6;
                    }
                    break;
                case 6: // катапульта біля мосту вже стріляє по вежі, вежа з лучниками б'є кістяків
                    // Чекаємо, поки валун катапульти буде в польоті (у верхній частині дуги); запасний вихід — по часу.
                    ArcShot flying = Object.FindAnyObjectByType<ArcShot>();
                    float sinceSpawn = Now() - SessionState.GetFloat(KTutWait, Now());
                    if ((flying != null && flying.transform.position.y > 3.0f && sinceSpawn > 1f) || sinceSpawn > 25f)
                    {
                        Shot("arena_buildings");
                        PrepareGridShot(gm);
                        SessionState.SetFloat(KTutWait, Now());
                        sub = 7;
                    }
                    break;
                case 7: // карту-будівлю "перетягують": видно сітку, привид і квадрат основи
                    if (Now() - SessionState.GetFloat(KTutWait, Now()) > 0.5f)
                    {
                        Shot("arena_grid");
                        DeployInput deploy = Object.FindAnyObjectByType<DeployInput>();
                        if (deploy != null) deploy.Deselect();
                        Tower t = ArenaLayout.Instance != null ? ArenaLayout.Instance.GetFortress(Team.Enemy) : null;
                        if (t != null) t.Health.TakeDamage(100000f);
                        sub = 3;
                    }
                    break;
                case 3:
                    // панель результату з'являється після обвалу фортеці
                    if (e > 20.1f && Now() - SessionState.GetFloat(KTutWait, Now()) > 4.6f)
                    {
                        Shot("arena_result");
                        Debug.Log(ResultButtonsWork() ? "[Capture] екран результату OK" : "[Capture] ПОМИЛКА: кнопки результату не натискаються");
                        return true;
                    }
                    break;
            }
            return false;
        }

        /// <summary>
        /// Повний скриптовий прогін навчального бою від кроку 1 до вікна «Навчання пройдено!»,
        /// знімки tutorial_step2.png і tutorial_step4.png, перевірка tutorial_done і незмінності PlayerStats.
        /// </summary>
        private static bool TutorialScript(float e, ref int sub)
        {
            TutorialDirector tut = TutorialDirector.Instance;
            GameManager gm = GameManager.Instance;
            if (tut == null || gm == null)
            {
                if (e > 5f) { Debug.LogError("[TutorialTest] TutorialDirector або GameManager відсутній"); return true; }
                return false;
            }

            float waitElapsed = Now() - SessionState.GetFloat(KTutWait, Now());
            switch (sub)
            {
                case 0: // Крок 1 (енергія): чекаємо 0.5 с і тиснемо «ДАЛІ»
                    if (e > 0.6f && tut.CurrentStep == TutorialStep.EnergyIntro)
                    {
                        Click("TutorialNextButton");
                        SessionState.SetFloat(KTutWait, Now());
                        sub = 1;
                    }
                    break;

                case 1: // Крок 2 (Лицар): робимо знімок tutorial_step2, граємо Лицаря на ліву лінію
                    if (waitElapsed > 0.5f && tut.CurrentStep == TutorialStep.PlayKnight)
                    {
                        Shot("tutorial_step2");
                        int slot = FindCardSlot(gm, "knight");
                        if (!gm.PlayerSide.TryPlayCard(slot, new Vector2(-3f, -1.8f)))
                            Debug.LogError("[TutorialTest] Не вдалося зіграти Рунного лицаря на кроці 2");
                        SessionState.SetFloat(KTutWait, Now());
                        sub = 2;
                    }
                    break;

                case 2: // Крок 3 (Чарострілець): граємо позаду лицаря
                    if (waitElapsed > 0.6f && tut.CurrentStep == TutorialStep.PlayArcher)
                    {
                        int slot = FindCardSlot(gm, "archer");
                        if (!gm.PlayerSide.TryPlayCard(slot, new Vector2(-3f, -2.5f)))
                            Debug.LogError("[TutorialTest] Не вдалося зіграти Чарострільця на кроці 3");
                        SessionState.SetFloat(KTutWait, Now());
                        sub = 3;
                    }
                    break;

                case 3: // Крок 4 (Метеор): знімок tutorial_step4, кидаємо Метеор на групу ворогів
                    if (waitElapsed > 0.6f && tut.CurrentStep == TutorialStep.CastMeteor)
                    {
                        Shot("tutorial_step4");
                        int slot = FindCardSlot(gm, "meteor");
                        if (!gm.PlayerSide.TryPlayCard(slot, tut.MeteorTargetWorld))
                            Debug.LogError("[TutorialTest] Не вдалося кинути Метеор на кроці 4");
                        SessionState.SetFloat(KTutWait, Now());
                        sub = 4;
                    }
                    break;

                case 4: // Крок 5 (Фенікс): запускаємо Фенікса в бік ворожої вежі
                    if (waitElapsed > 0.6f && tut.CurrentStep == TutorialStep.PlayPhoenix)
                    {
                        int slot = FindCardSlot(gm, "drake");
                        if (!gm.PlayerSide.TryPlayCard(slot, new Vector2(-3f, 0.2f)))
                            Debug.LogError("[TutorialTest] Не вдалося зіграти Фенікса на кроці 5");
                        SessionState.SetFloat(KTutWait, Now());
                        sub = 5;
                    }
                    break;

                case 5: // Чекаємо знищення ворожої вежі й появу повідомлення про 1 зірку
                    if (tut.CurrentStep == TutorialStep.TowerDestroyed)
                    {
                        Click("TutorialNextButton");
                        SessionState.SetFloat(KTutWait, Now());
                        sub = 6;
                    }
                    else if (waitElapsed > 35f)
                    {
                        Debug.LogError("[TutorialTest] Таймаут очікування знищення ворожої вежі на кроці 5");
                        return true;
                    }
                    break;

                case 6: // Крок 6 (Фортеця): добиваємо ворожу фортецю військами й закляттями
                    if (tut.CurrentStep == TutorialStep.DestroyFortress && waitElapsed > 0.5f)
                    {
                        Tower ef = ArenaLayout.Instance != null ? ArenaLayout.Instance.GetFortress(Team.Enemy) : null;
                        if (ef != null && !ef.IsDestroyed)
                        {
                            int meteor = FindCardSlot(gm, "meteor");
                            if (meteor >= 0) gm.PlayerSide.TryPlayCard(meteor, ef.transform.position);
                            int phoenix = FindCardSlot(gm, "drake");
                            if (phoenix >= 0) gm.PlayerSide.TryPlayCard(phoenix, new Vector2(-1.2f, 0.2f));
                            int knight = FindCardSlot(gm, "knight");
                            if (knight >= 0) gm.PlayerSide.TryPlayCard(knight, new Vector2(-2.2f, 0.1f));
                            int archer = FindCardSlot(gm, "archer");
                            if (archer >= 0) gm.PlayerSide.TryPlayCard(archer, new Vector2(-2.2f, -0.4f));
                        }
                        SessionState.SetFloat(KTutWait, Now());
                        sub = 7;
                    }
                    break;

                case 7: // Чекаємо фінальний попап «Навчання пройдено!»
                    if (tut.CurrentStep == TutorialStep.Completed && tut.IsCompletePanelVisible)
                    {
                        PlayerStats.Snapshot after = PlayerStats.CaptureSnapshot();
                        bool statsSame = after.battlesPlayed == tutorialStatsBefore.battlesPlayed
                            && after.wins == tutorialStatsBefore.wins
                            && after.threeStarWins == tutorialStatsBefore.threeStarWins
                            && after.currentStreak == tutorialStatsBefore.currentStreak
                            && after.bestStreak == tutorialStatsBefore.bestStreak;

                        if (!TutorialDirector.IsTutorialDone)
                            Debug.LogError("[TutorialTest] tutorial_done не встановлено після завершення навчання");
                        else if (!statsSame)
                            Debug.LogError("[TutorialTest] PlayerStats змінився під час навчання!");
                        else
                            Debug.Log("TUTORIAL OK");
                        return true;
                    }
                    if (waitElapsed > 40f)
                    {
                        Debug.LogError("[TutorialTest] Таймаут очікування фінального вікна навчання (крок=" + tut.CurrentStep + ")");
                        return true;
                    }
                    break;
            }
            return false;
        }

        private static int FindCardSlot(GameManager gm, string cardId)
        {
            if (gm == null || gm.PlayerSide == null || gm.PlayerSide.Cards == null) return -1;
            var hand = gm.PlayerSide.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
                if (hand[i] != null && hand[i].id == cardId) return i;
            return -1;
        }

        private static CardData FindCard(GameManager gm, string id)
        {
            for (int i = 0; i < gm.Config.allCards.Length; i++)
                if (gm.Config.allCards[i] != null && gm.Config.allCards[i].id == id) return gm.Config.allCards[i];
            return null;
        }

        /// <summary>Ставить катапульту біля правого мосту, сторожову вежу ліворуч і ворожих кістяків біля вежі (для знімка arena_buildings).</summary>
        private static void SpawnBuildingsForShot(GameManager gm)
        {
            if (gm == null || gm.Config == null || UnitSpawner.Instance == null) return;
            CardData siege = FindCard(gm, "siege");
            CardData tower = FindCard(gm, "watchtower");
            CardData imps = FindCard(gm, "imps");
            if (siege != null) UnitSpawner.Instance.SpawnBuilding(siege, new Vector2(3f, 0f), Team.Player);
            if (tower != null) UnitSpawner.Instance.SpawnBuilding(tower, new Vector2(-1f, -1.5f), Team.Player);
            if (imps != null) UnitSpawner.Instance.Spawn(imps, new Vector2(-3f, 2.2f), Team.Enemy);
        }

        /// <summary>
        /// Для знімка arena_grid: підміняє руку гравця (слоти 0 і 1 — будівлі), вибирає катапульту й ставить вказівник
        /// у вільне місце на сітці, щоб DeployInput показав сітку, привид і зелений квадрат основи.
        /// </summary>
        private static void PrepareGridShot(GameManager gm)
        {
            if (gm == null || gm.Config == null) return;
            var deck = new System.Collections.Generic.List<CardData>
            {
                FindCard(gm, "siege"), FindCard(gm, "watchtower"), FindCard(gm, "knight"),
                FindCard(gm, "archer"), FindCard(gm, "meteor"), FindCard(gm, "heal")
            };
            gm.PlayerSide.Cards.Init(deck, gm.Config.handSize, false);
            gm.PlayerSide.Energy.FillToMax();
            DeployInput deploy = Object.FindAnyObjectByType<DeployInput>();
            if (deploy == null || Camera.main == null) return;
            deploy.Select(0);
            deploy.UpdatePointer(Camera.main.WorldToScreenPoint(new Vector3(0.5f, -2.0f, 0f)));
        }

        /// <summary>Створює Фенікса й одразу доводить до першої смерті, щоб на полі з'явилось яйце для знімка.</summary>
        private static void SpawnPhoenixEggForShot(GameManager gm)
        {
            if (gm == null || gm.Config == null || UnitSpawner.Instance == null) return;
            CardData phoenixCard = null;
            for (int i = 0; i < gm.Config.allCards.Length; i++)
                if (gm.Config.allCards[i] != null && gm.Config.allCards[i].id == "drake") { phoenixCard = gm.Config.allCards[i]; break; }
            if (phoenixCard == null) return;
            var spawned = UnitSpawner.Instance.Spawn(phoenixCard, new Vector2(0f, -0.6f), Team.Player);
            for (int i = 0; i < spawned.Count; i++)
                if (spawned[i] != null && spawned[i].Health != null) spawned[i].Health.TakeDamage(10000f);
        }

        private static void PlayAny(GameManager gm, Vector2 pos)
        {
            for (int i = 0; i < 4; i++)
                if (gm.PlayerSide.TryPlayCard(i, pos)) return;
        }

        private static void Click(string objectName)
        {
            GameObject go = GameObject.Find(objectName);
            if (go == null) { Debug.LogWarning("[Capture] немає об'єкта " + objectName); return; }
            Button b = go.GetComponent<Button>();
            if (b != null) b.onClick.Invoke();
        }

        // ------------------------------------------------------------------ рендер

        /// <summary>Головне полотно інтерфейсу. На арені є ще світові полотна смужок здоров'я — вони не підходять.</summary>
        private static Canvas MainCanvas()
        {
            foreach (Canvas c in Object.FindObjectsByType<Canvas>())
                if (c.isRootCanvas && c.renderMode != RenderMode.WorldSpace) return c;
            return null;
        }

        /// <summary>
        /// Знімок робимо в 1080x1920, тому масштаб канви має бути 1 ще до першої генерації тексту
        /// (інакше шрифт растеризується для маленького вікна і виходить розмитим).
        /// </summary>
        private static void FixCanvasScale()
        {
            Canvas canvas = MainCanvas();
            if (canvas == null) return;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;
            canvas.scaleFactor = 1f;
        }

        private static void Shot(string name)
        {
            Camera cam = Camera.main;
            if (cam == null) { Debug.LogError("[Capture] немає камери"); return; }
            Canvas canvas = MainCanvas();

            RenderTexture rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32);
            Rect oldRect = cam.rect;
            cam.rect = new Rect(0, 0, 1, 1);
            cam.targetTexture = rt;
            if (canvas != null)
            {
                // Текст міг бути згенерований з іншим масштабом канви: перебудовуємо всі графіки.
                Graphic[] graphics = canvas.GetComponentsInChildren<Graphic>(true);
                for (int i = 0; i < graphics.Length; i++) graphics[i].SetAllDirty();
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            Canvas.ForceUpdateCanvases();
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1080, 1920, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            cam.targetTexture = null;
            cam.rect = oldRect;
            Directory.CreateDirectory(OutDir);
            File.WriteAllBytes(OutDir + "/" + name + ".png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Debug.Log("[Capture] збережено " + name + ".png");
        }

        /// <summary>Чи обидві кнопки екрана результату видимі, активні й нічим не перекриті.</summary>
        private static bool ResultButtonsWork()
        {
            ResultScreen screen = Object.FindAnyObjectByType<ResultScreen>();
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (screen == null || events == null) return false;
            UnityEngine.UI.Button[] buttons = screen.GetComponentsInChildren<UnityEngine.UI.Button>();
            Canvas canvas = screen.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            foreach (UnityEngine.UI.Button b in buttons)
            {
                var pointer = new UnityEngine.EventSystems.PointerEventData(events)
                    { position = RectTransformUtility.WorldToScreenPoint(cam, b.transform.position) };
                var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                events.RaycastAll(pointer, hits);
                if (!b.IsInteractable() || hits.Count == 0 || hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>() != b) return false;
            }
            return buttons.Length == 2;
        }
    }
}

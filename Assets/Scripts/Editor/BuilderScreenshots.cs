using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Знімки екрана через режим гри: сцена відкривається, редактор входить у Play Mode (потрібно, бо Awake веж,
    /// UI і юнітів працює лише в Play), камера рендериться в RenderTexture 1080x1920 і зберігається PNG
    /// у Docs/Screenshots. Стан між перезавантаженнями доменів тримається в SessionState.
    /// Знімки: loading, menu, menu_cards, menu_settings, menu_howto, arena, arena_volume, arena_result.
    /// </summary>
    [InitializeOnLoad]
    public static class BuilderScreenshots
    {
        private const string KJob = "ArcaneCap.job";
        private const string KStep = "ArcaneCap.step";
        private const string KSub = "ArcaneCap.sub";
        private const string KT0 = "ArcaneCap.t0";
        private const string KStart = "ArcaneCap.start";
        private const string OutDir = "Docs/Screenshots";
        private const double Watchdog = 420.0;

        static BuilderScreenshots()
        {
            EditorApplication.update += Tick;
        }

        /// <summary>Запускає серію знімків (завантаження, меню, потім арена).</summary>
        public static void Start()
        {
            if (!File.Exists(BuilderLoadingScene.ScenePath) || !File.Exists(BuilderMenuScene.ScenePath) || !File.Exists(BuilderArenaScene.ScenePath))
                ArcaneTowersBuilder.BuildAll();
            Directory.CreateDirectory(OutDir);
            SessionState.SetInt(KJob, 0);
            SessionState.SetInt(KStep, 0);
            SessionState.SetInt(KSub, 0);
            SessionState.SetFloat(KStart, (float)EditorApplication.timeSinceStartup);
            Debug.Log("[Capture] старт");
        }

        private static float Now() { return (float)EditorApplication.timeSinceStartup; }

        private static void Tick()
        {
            int job = SessionState.GetInt(KJob, -1);
            if (job < 0) return;

            if (Now() - SessionState.GetFloat(KStart, 0f) > Watchdog)
            {
                Debug.LogError("[Capture] перевищено ліміт часу");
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
                    EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    SessionState.SetInt(KStep, 1);
                    SessionState.SetInt(KSub, 0);
                    EditorApplication.EnterPlaymode();
                }
                else if (step == 99)
                {
                    job++;
                    SessionState.SetInt(KStep, 0);
                    if (job >= 3)
                    {
                        SessionState.SetInt(KJob, -1);
                        Debug.Log("[Capture] готово");
                        EditorApplication.Exit(0);
                    }
                    else SessionState.SetInt(KJob, job);
                }
                return;
            }

            // Play Mode.
            if (step == 1)
            {
                SessionState.SetInt(KStep, 2);
                SessionState.SetFloat(KT0, Now());
                FixCanvasScale();
                return;
            }
            if (step != 2) return;

            float e = Now() - SessionState.GetFloat(KT0, 0f);
            int sub = SessionState.GetInt(KSub, 0);
            bool done = job == 0 ? LoadingScript(e, ref sub)
                      : job == 1 ? MenuScript(e, ref sub)
                                 : ArenaScript(e, ref sub);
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
                    if (e > 1.5f)
                    {
                        Shot("menu");
                        Click("TabCardsButton");
                        sub = 1;
                    }
                    break;
                case 1:
                    if (e > 2.5f)
                    {
                        Shot("menu_cards");
                        Click("TabBattleButton");
                        Click("SettingsButton");
                        Click("DifficultyВажко");
                        sub = 2;
                    }
                    break;
                case 2:
                    if (e > 3.5f)
                    {
                        Shot("menu_settings");
                        Click("DifficultyНормально");
                        Click("HowToButton");
                        sub = 3;
                    }
                    break;
                case 3:
                    if (e > 4.5f)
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
                        Tower t = ArenaLayout.Instance != null ? ArenaLayout.Instance.GetFortress(Team.Enemy) : null;
                        if (t != null) t.Health.TakeDamage(100000f);
                        sub = 3;
                    }
                    break;
                case 3:
                    if (e > 20.1f) { Shot("arena_result"); return true; }
                    break;
            }
            return false;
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

        /// <summary>
        /// Знімок робимо в 1080x1920, тому масштаб канви має бути 1 ще до першої генерації тексту
        /// (інакше шрифт растеризується для маленького вікна і виходить розмитим).
        /// </summary>
        private static void FixCanvasScale()
        {
            Canvas canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas == null) return;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;
            canvas.scaleFactor = 1f;
        }

        private static void Shot(string name)
        {
            Camera cam = Camera.main;
            if (cam == null) { Debug.LogError("[Capture] немає камери"); return; }
            Canvas canvas = Object.FindAnyObjectByType<Canvas>();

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
    }
}

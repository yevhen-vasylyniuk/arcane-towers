using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Перевірка руху: запускає арену, виставляє невелику сутичку й зберігає кадри бою підряд
    /// (рівно 20 на секунду ігрового часу, хоч би як повільно малював редактор).
    /// З ключем командного рядка -motionEffects замість сутички показує закляття й обвал веж,
    /// з ключем -motionMeteor — кидки метеора в різні боки (уся арена),
    /// з ключем -motionCountdown — відлік перед боєм (середина екрана),
    /// з ключами -motionVictory / -motionDefeat / -motionDraw — екран результату (весь екран),
    /// з ключем -motionEnergy — нижня панель: витрата, набір і повна колба енергії.
    /// </summary>
    [InitializeOnLoad]
    public static class BuilderMotionCapture
    {
        private const string KActive = "ArcaneMotion.active";
        private const string KStart = "ArcaneMotion.start";
        private const string OutDir = "Logs/Motion";
        private const int Fps = 20;
        private const int FrameCount = 160;
        private const double Watchdog = 90.0;

        private static int shot = -1;
        private static int lastFrame = -1;

        static BuilderMotionCapture()
        {
            EditorApplication.update += Tick;
        }

        public static void Start()
        {
            if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
            Directory.CreateDirectory(OutDir);
            MatchSettings.IsTutorial = false;
            MatchSettings.IsSimulator = false;
            SessionState.SetFloat(KStart, (float)EditorApplication.timeSinceStartup);
            SessionState.SetBool(KActive, true);
            EditorSceneManager.OpenScene(BuilderArenaScene.ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Зйомка йде без звуку.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void MuteBeforeSceneLoad()
        {
            if (SessionState.GetBool(KActive, false)) AudioListener.volume = 0f;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(KActive, false)) return;
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(KStart, 0f) > Watchdog)
            {
                Finish("[Motion] перевищено ліміт часу", 2);
                return;
            }
            if (!EditorApplication.isPlaying || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            AudioListener.volume = 0f;

            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            // Після початку зйомки стан не важливий: обвал фортеці завершує бій, а його теж треба показати.
            if (shot < 0 && gm.State != MatchState.Playing && !Countdown) return;
            if (shot < 0)
            {
                Time.captureFramerate = Fps;
                if (Effects) SpawnEffects(); else if (Result) ShowResult(); else if (!Countdown && !Energy && !Meteor) SpawnFight();
                shot = 0;
                return;
            }
            if (Effects) EffectsStep(shot);
            if (Meteor) MeteorStep(shot);
            if (Energy) EnergyStep(shot, gm.PlayerSide.Energy);
            Save(shot++);
            if (shot >= (Result ? 60 : Countdown ? 100 : FrameCount)) Finish("[Motion] MOTION OK, кадрів: " + shot, 0);
        }

        private static void Finish(string message, int code)
        {
            SessionState.SetBool(KActive, false);
            Debug.Log(message);
            EditorApplication.Exit(code);
        }

        private static void SpawnFight()
        {
            Spawn("knight", 1, -3.4f, -4.6f, Team.Player);
            Spawn("imp", 3, -3.0f, -1.6f, Team.Enemy);
            Spawn("golem", 1, 0.2f, -4.6f, Team.Player);
            Spawn("archer", 1, 3.4f, -4.8f, Team.Player);
            Spawn("knight", 1, 3.0f, -1.2f, Team.Enemy);
            Spawn("golem", 1, -0.4f, -1.4f, Team.Enemy);
            Spawn("drake", 1, 1.8f, -5.2f, Team.Player);
            Spawn("archer", 1, 1.4f, -1.4f, Team.Enemy);
            Spawn("drake", 1, 0.6f, 0.6f, Team.Enemy);
            Spawn("imp", 3, -1.8f, -5.4f, Team.Player);
        }

        private static bool Effects => HasArg("-motionEffects");
        private static bool Meteor => HasArg("-motionMeteor");
        private static bool Countdown => HasArg("-motionCountdown");
        private static bool Energy => HasArg("-motionEnergy");

        /// <summary>Розклад показу енергії: 5 → набір, витрата 4, повна колба, витрата 5.</summary>
        private static void EnergyStep(int i, EnergySystem energy)
        {
            if (i == 50) energy.TrySpend(4);
            if (i == 80) energy.EnsureAtLeast(9.4f);
            if (i == 135) energy.TrySpend(5);
        }

        private static bool Result => HasArg("-motionVictory") || HasArg("-motionDefeat") || HasArg("-motionDraw");

        /// <summary>Лише показ екрана: бій не завершується, тож збережена статистика гравця не змінюється.</summary>
        private static void ShowResult()
        {
            ResultScreen screen = Object.FindAnyObjectByType<ResultScreen>(FindObjectsInactive.Include);
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:CardData Siege")[0]));
            if (HasArg("-motionVictory")) screen.Show(MatchResult.Victory, 3, 2, 1, false, true, new[] { card }, 0f);
            else if (HasArg("-motionDefeat")) screen.Show(MatchResult.Defeat, 1, 1, 3, true, false, null, 0f);
            else screen.Show(MatchResult.Draw, 1, 1, 1, false, false, null, 0f);
        }

        private static bool HasArg(string arg)
        {
            return System.Array.IndexOf(System.Environment.GetCommandLineArgs(), arg) >= 0;
        }

        private static void SpawnEffects()
        {
            Spawn("golem", 1, -1.2f, -4.4f, Team.Player);
            Spawn("knight", 1, 0.2f, -4.2f, Team.Player);
            Spawn("golem", 1, 0.4f, -2.2f, Team.Enemy);
            Spawn("knight", 1, -0.9f, -2.3f, Team.Enemy);
            Spawn("archer", 1, 1.4f, -1.9f, Team.Enemy);
        }

        /// <summary>Розклад показу: лікування, метеор, мороз; ліва вежа поступово втрачає HP і падає, потім фортеця.</summary>
        private static void EffectsStep(int i)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            Tower tower = null;
            foreach (Tower t in arena.GetBuildings(Team.Player))
                if (!t.IsFortress && t.Lane == Lane.Left) tower = t;
            Tower fortress = arena.GetFortress(Team.Player);
            if (i == 22) Cast("heal", -0.6f, -4.0f, Team.Player);
            if (i == 40) Cast("freeze", 0.3f, -2.1f, Team.Player);
            if (i == 62) Cast("meteor", 1.6f, -3.6f, Team.Enemy);
            if (i == 4) tower.Health.TakeDamage(600f);
            if (i == 24) tower.Health.TakeDamage(380f);
            if (i == 48) tower.Health.TakeDamage(300f);
            if (i == 84) tower.Health.TakeDamage(9999f);
            if (i == 50) fortress.Health.TakeDamage(1850f);
            if (i == 90) fortress.Health.TakeDamage(700f);
            if (i == 122) fortress.Health.TakeDamage(9999f);
        }

        /// <summary>Розклад показу метеора: гравець кидає вгору, навскоси, убік і поруч із вежею, потім кидає ворог.</summary>
        private static void MeteorStep(int i)
        {
            if (i == 12) Cast("meteor", -2.9f, 2.4f, Team.Player);
            if (i == 40) Cast("meteor", 0.6f, 2.6f, Team.Player);
            if (i == 68) Cast("meteor", 0.2f, -2.2f, Team.Player);
            if (i == 96) Cast("meteor", -2.4f, -2.2f, Team.Player);
            if (i == 124) Cast("meteor", 2.7f, -2.4f, Team.Enemy);
        }

        private static void Cast(string id, float x, float y, Team team)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:CardData"))
            {
                CardData card = AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid));
                if (card == null || !string.Equals(card.name, id, System.StringComparison.OrdinalIgnoreCase)) continue;
                SpellCaster.Instance.Cast(card, new Vector2(x, y), team);
                return;
            }
            Debug.LogWarning("[Motion] немає закляття " + id);
        }

        private static void Spawn(string id, int count, float x, float y, Team team)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:UnitData"))
            {
                UnitData data = AssetDatabase.LoadAssetAtPath<UnitData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null || data.id != id) continue;
                UnitSpawner.Instance.SpawnUnits(data, count, new Vector2(x, y), team);
                return;
            }
            Debug.LogWarning("[Motion] немає даних юніта " + id);
        }

        private static void Save(int index)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            RenderTexture rt = RenderTexture.GetTemporary(1080, 1920, 24, RenderTextureFormat.ARGB32);
            Rect oldRect = cam.rect;
            cam.rect = new Rect(0, 0, 1, 1);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            // нижня половина арени: там сутичка й вежі гравця (для відліку — середина)
            int height = Result || Meteor ? 1920 : Energy ? 330 : 960;
            Texture2D tex = new Texture2D(1080, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, Result || Meteor || Energy ? 0 : Countdown ? 540 : 300, 1080, height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            cam.rect = oldRect;
            File.WriteAllBytes(OutDir + "/" + index.ToString("000") + ".jpg", tex.EncodeToJPG(90));
            Object.DestroyImmediate(tex);
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}

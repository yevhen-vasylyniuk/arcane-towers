using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Перевірка руху: запускає арену, виставляє невелику сутичку й зберігає кадри бою підряд
    /// (рівно 20 на секунду ігрового часу, хоч би як повільно малював редактор).
    /// </summary>
    [InitializeOnLoad]
    public static class BuilderMotionCapture
    {
        private const string KActive = "ArcaneMotion.active";
        private const string KStart = "ArcaneMotion.start";
        private const string OutDir = "Logs/Motion";
        private const int Fps = 20;
        private const int FrameCount = 160;
        private const double Watchdog = 240.0;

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
            if (gm == null || gm.State != MatchState.Playing) return;
            if (shot < 0)
            {
                Time.captureFramerate = Fps;
                SpawnFight();
                shot = 0;
                return;
            }
            Save(shot++);
            if (shot >= FrameCount) Finish("[Motion] MOTION OK, кадрів: " + shot, 0);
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
            // лише середина арени, де йде сутичка
            Texture2D tex = new Texture2D(1080, 960, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 300, 1080, 960), 0, 0);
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

using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneTowers
{
    /// <summary>
    /// Статичний помічник переходів між сценами через екран завантаження.
    /// Запам'ятовує цільову сцену і відкриває сцену "Loading".
    /// </summary>
    public static class SceneLoader
    {
        public const string LoadingSceneName = "Loading";
        public const string DefaultTarget = "MainMenu";

        private static string targetScene = DefaultTarget;

        /// <summary>Ім'я сцени, яку має відкрити екран завантаження.</summary>
        public static string TargetScene => string.IsNullOrEmpty(targetScene) ? DefaultTarget : targetScene;

        /// <summary>Скидає ціль на головне меню при старті гри.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            targetScene = DefaultTarget;
        }

        /// <summary>Запам'ятовує цільову сцену й відкриває екран завантаження.</summary>
        public static void Load(string sceneName)
        {
            targetScene = string.IsNullOrEmpty(sceneName) ? DefaultTarget : sceneName;
            Time.timeScale = 1f;
            SceneManager.LoadScene(LoadingSceneName);
        }
    }
}

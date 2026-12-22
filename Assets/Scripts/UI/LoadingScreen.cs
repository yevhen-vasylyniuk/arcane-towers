using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Екран завантаження: показує фон, логотип, плавну смугу прогресу з відсотками
    /// та випадкову пораду, паралельно асинхронно вантажачи цільову сцену.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        [SerializeField] private LiquidTube liquid;
        [SerializeField] private float startX = 72f, length = 770f;   // де на колбі 0% і 100%
        [SerializeField] private Text percentText;
        [SerializeField] private Text tipText;
        [SerializeField] private float menuMinDuration = 1.8f;
        [SerializeField] private float arenaMinDuration = 1.0f;

        /// <summary>Короткі ігрові поради українською (обирається випадкова).</summary>
        private static readonly string[] Tips =
        {
            "Голем б'є лише споруди — зупиняй його дешевими військами.",
            "В останню хвилину енергія накопичується вдвічі швидше!",
            "Фенікс летить над річкою й відроджується з яйця — добивай яйце одразу!",
            "Крижаний шторм зупиняє не лише ворожих воїнів, а й ворожі вежі та яйце Фенікса.",
            "Метеор найвигідніший проти великої групи ворогів біля мосту.",
            "Кістяки виходять утрьох — ними зручно відволікати сильних воїнів.",
            "Коло зцілення відновлює здоров'я твоїм військам, але не спорудам.",
            "Прикривай крихкого чарострільця лицарем або големом попереду."
        };

        private AsyncOperation loadOp;
        private float minDuration;
        private float elapsed;
        private float displayedProgress;
        private bool activated;

        private void Start()
        {
            Time.timeScale = 1f;

            if (tipText != null && Tips.Length > 0)
                tipText.text = Tips[Random.Range(0, Tips.Length)];

            string target = SceneLoader.TargetScene;
            minDuration = target == SceneLoader.DefaultTarget ? menuMinDuration : arenaMinDuration;
            elapsed = 0f;
            displayedProgress = 0f;
            activated = false;
            ApplyBar(0f);

            loadOp = SceneManager.LoadSceneAsync(target);
            if (loadOp != null) loadOp.allowSceneActivation = false;
        }

        private void Update()
        {
            if (activated) return;

            // Обмежуємо крок, щоб перший довгий кадр не перескочив смугу одразу в кінець.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.08f);
            elapsed += dt;

            float loadProgress = loadOp != null ? Mathf.Clamp01(loadOp.progress / 0.9f) : 1f;
            float timeProgress = minDuration > 0.01f ? Mathf.Clamp01(elapsed / minDuration) : 1f;
            float targetProgress = Mathf.Min(loadProgress, timeProgress);

            // Смуга рухається плавно й ніколи не відкочується назад.
            if (targetProgress > displayedProgress)
                displayedProgress = Mathf.MoveTowards(displayedProgress, targetProgress, dt * 1.45f);

            ApplyBar(displayedProgress);

            if (loadOp != null && loadProgress >= 0.999f && elapsed >= minDuration && displayedProgress >= 0.995f)
            {
                ApplyBar(1f);
                activated = true;
                loadOp.allowSceneActivation = true;
            }
        }

        /// <summary>Оновлює заповнення смуги й напис у відсотках.</summary>
        private void ApplyBar(float progress01)
        {
            float clamped = Mathf.Clamp01(progress01);
            if (liquid != null) liquid.Fill(startX + clamped * length, Mathf.Min(Time.unscaledDeltaTime, 0.08f));
            if (percentText != null) percentText.text = Mathf.RoundToInt(clamped * 100f) + "%";
        }
    }
}

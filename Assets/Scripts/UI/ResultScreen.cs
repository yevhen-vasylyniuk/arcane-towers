using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Екран кінця бою: табличка із заголовком, зірки, фортеці обох сторін із рахунком і нова карта.
    /// Усе з'являється по черзі: табличка → заголовок → зірки → фортеці → карта → кнопки.
    /// Якщо нової карти немає, фортеці й кнопки зсуваються, щоб не лишалося порожнього місця.
    /// </summary>
    public class ResultScreen : MonoBehaviour
    {
        [Header("Заголовок")]
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image rays;
        [SerializeField] private RectTransform plate;
        [SerializeField] private Image title;
        [SerializeField] private Sprite[] titleSprites;     // перемога, поразка, нічия
        [SerializeField] private Image[] stars;             // золоті зірки поверх темних місць

        [Header("Рахунок")]
        [SerializeField] private CanvasGroup battleRow;
        [SerializeField] private RectTransform playerSide;
        [SerializeField] private RectTransform enemySide;
        [SerializeField] private Image playerFortress;
        [SerializeField] private Image enemyFortress;
        [SerializeField] private Sprite[] fortressSprites;  // своя ціла, своя зруйнована, ворожа ціла, ворожа зруйнована
        [SerializeField] private Text playerName;
        [SerializeField] private Text score;

        [Header("Нова карта")]
        [SerializeField] private RectTransform cardRow;
        [SerializeField] private Image cardIcon;
        [SerializeField] private Image cardGlow;
        [SerializeField] private Text cardCaption;
        [SerializeField] private Text cardName;

        [Header("Кнопки та іскри")]
        [SerializeField] private CanvasGroup buttons;
        [SerializeField] private RectTransform sparkRoot;
        [SerializeField] private Sprite sparkSprite;
        [SerializeField] private GameObject[] hideOnShow;   // карти, таймер і шестерня заважали б

        private const float FirstStar = 0.55f, StarStep = 0.24f;
        private const float BattleAt = 1.25f, CardAt = 1.6f;
        private const int SparkCount = 34;

        private static readonly Color[] RayColors =
        {
            new Color(1f, 0.76f, 0.30f, 0.72f), new Color(0.95f, 0.22f, 0.18f, 0.42f), new Color(0.62f, 0.76f, 1f, 0.45f)
        };
        private static readonly Color[] SparkColors =
        {
            new Color(1f, 0.85f, 0.35f), new Color(1f, 0.95f, 0.75f), new Color(0.35f, 0.8f, 1f), new Color(1f, 0.62f, 0.2f)
        };

        private struct Spark
        {
            public RectTransform Rt;
            public float X, Y, Speed, Sway, Phase, Spin;
        }

        private Spark[] sparks;
        private float time;
        private int earned;
        private bool hasCard, festive, started;
        private float buttonsAt;
        private float sideX;

        /// <summary>Показує результат через delay секунд (час, щоб побачити обвал фортеці).</summary>
        public void Show(MatchResult result, int starsEarned, int playerTowers, int enemyTowers,
            bool playerFell, bool enemyFell, IReadOnlyList<CardData> newCards, float delay)
        {
            int kind = result == MatchResult.Victory ? 0 : result == MatchResult.Defeat ? 1 : 2;
            time = -delay;
            earned = starsEarned;
            title.sprite = titleSprites[kind];
            rays.color = RayColors[kind];
            playerFortress.sprite = fortressSprites[playerFell ? 1 : 0];
            enemyFortress.sprite = fortressSprites[enemyFell ? 3 : 2];
            playerName.text = PlayerProfile.Nickname;
            score.text = playerTowers + " : " + enemyTowers;

            hasCard = newCards != null && newCards.Count > 0;
            cardRow.gameObject.SetActive(hasCard);
            if (hasCard)
            {
                string[] names = new string[newCards.Count];
                for (int i = 0; i < names.Length; i++) names[i] = newCards[i].displayName;
                cardIcon.sprite = newCards[0].icon;
                cardCaption.text = names.Length == 1 ? "НОВА КАРТА!" : "НОВІ КАРТИ!";
                cardName.text = string.Join(", ", names);
            }
            else
            {
                ((RectTransform)battleRow.transform).anchoredPosition += new Vector2(0f, -90f);
                ((RectTransform)buttons.transform).anchoredPosition += new Vector2(0f, 240f);
            }
            buttonsAt = hasCard ? CardAt + 0.35f : BattleAt + 0.3f;
            sideX = enemySide.anchoredPosition.x;
            festive = kind == 0;

            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;   // невидимі кнопки не натискаються
            gameObject.SetActive(true);
            Animate();
        }

        private void Update()
        {
            time += Time.deltaTime;
            Animate();
        }

        private void Animate()
        {
            if (time < 0f) return;
            if (!started)
            {
                started = true;
                foreach (GameObject go in hideOnShow) if (go != null) go.SetActive(false);
                if (festive) MakeSparks();       // лише тепер екран увімкнено й відомий його розмір
            }
            group.blocksRaycasts = true;
            group.alpha = Mathf.Clamp01(time / 0.3f);

            rays.transform.localRotation = Quaternion.Euler(0f, 0f, -time * 9f);
            float ray = Mathf.Lerp(0.6f, 1f, Ease(time / 0.7f));
            rays.transform.localScale = new Vector3(ray, ray, 1f);

            float open = Pop(time - 0.05f, 0.32f, 0.25f);
            plate.localScale = new Vector3(open, Mathf.Lerp(0.6f, 1f, Ease((time - 0.05f) / 0.25f)), 1f);
            float t = Mathf.Clamp01((time - 0.25f) / 0.18f);
            SetScale(title.transform, Mathf.Lerp(1.7f, 1f, t * t) - Spring(time - 0.43f) * 0.08f);
            SetAlpha(title, t);

            for (int i = 0; i < stars.Length; i++)
            {
                float land = Mathf.Clamp01((time - FirstStar - i * StarStep) / 0.2f);
                bool lit = i < earned && land > 0f;
                stars[i].enabled = lit;
                if (!lit) continue;
                SetScale(stars[i].transform, Mathf.Lerp(2.6f, 1f, land * land) + Spring(time - FirstStar - i * StarStep - 0.2f) * 0.18f);
                SetAlpha(stars[i], land);
            }

            float battle = Ease((time - BattleAt) / 0.35f);
            battleRow.alpha = battle;
            playerSide.anchoredPosition = new Vector2(-sideX - 160f * (1f - battle), playerSide.anchoredPosition.y);
            enemySide.anchoredPosition = new Vector2(sideX + 160f * (1f - battle), enemySide.anchoredPosition.y);
            SetScale(score.transform, Pop(time - BattleAt - 0.1f, 0.3f, 0f));

            if (hasCard)
            {
                SetScale(cardRow, Pop(time - CardAt, 0.35f, 0f));
                cardGlow.transform.localRotation = Quaternion.Euler(0f, 0f, time * 20f);
            }

            float b = Mathf.Clamp01((time - buttonsAt) / 0.25f);
            buttons.alpha = b;
            group.interactable = b > 0.3f;
            MoveSparks();
        }

        private static float Ease(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        /// <summary>Згасальне коливання після приземлення.</summary>
        private static float Spring(float t)
        {
            return t <= 0f ? 0f : Mathf.Exp(-t * 10f) * Mathf.Sin(t * 26f);
        }

        /// <summary>Поява з невеликим перельотом: from → 1.</summary>
        private static float Pop(float t, float length, float from)
        {
            t = Mathf.Clamp01(t / length) - 1f;
            return Mathf.LerpUnclamped(from, 1f, 1f + t * t * (2.7f * t + 1.7f));
        }

        private static void SetScale(Transform t, float s)
        {
            t.localScale = new Vector3(s, s, 1f);
        }

        private static void SetAlpha(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
        }

        // ---------------------------------------------------------------- святкові іскри (лише перемога)

        /// <summary>Місце для іскор — щонайменше повний екран 1080×1920.</summary>
        private Rect SparkArea()
        {
            Rect r = sparkRoot.rect;
            float w = Mathf.Max(r.width, 1080f), h = Mathf.Max(r.height, 1920f);
            return new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h);
        }

        private void MakeSparks()
        {
            if (sparkSprite == null || sparks != null) return;
            sparks = new Spark[SparkCount];
            Rect area = SparkArea();
            for (int i = 0; i < SparkCount; i++)
            {
                GameObject go = new GameObject("Spark", typeof(RectTransform));
                go.transform.SetParent(sparkRoot, false);
                Image im = go.AddComponent<Image>();
                im.sprite = sparkSprite;
                im.raycastTarget = false;
                im.color = SparkColors[i % SparkColors.Length];
                float size = Random.Range(14f, 34f);
                im.rectTransform.sizeDelta = new Vector2(size * 0.7f, size);
                sparks[i] = new Spark
                {
                    Rt = im.rectTransform,
                    X = Random.Range(area.xMin, area.xMax),
                    Y = area.yMax + Random.Range(30f, area.height),
                    Speed = Random.Range(260f, 460f),
                    Sway = Random.Range(20f, 60f),
                    Phase = Random.Range(0f, 6f),
                    Spin = Random.Range(-160f, 160f)
                };
            }
        }

        private void MoveSparks()
        {
            if (sparks == null) return;
            Rect area = SparkArea();
            for (int i = 0; i < sparks.Length; i++)
            {
                Spark s = sparks[i];
                float span = area.height + 80f;
                float fallen = s.Speed * time - (s.Y - area.yMax);
                float y = fallen < 0f ? area.yMax + 60f : area.yMax + 40f - fallen % span;
                s.Rt.anchoredPosition = new Vector2(s.X + Mathf.Sin(time * 1.6f + s.Phase) * s.Sway, y);
                s.Rt.localRotation = Quaternion.Euler(0f, 0f, s.Spin * time);
                // Кристалик ніби обертається: ширина «дихає».
                s.Rt.localScale = new Vector3(0.35f + 0.65f * Mathf.Abs(Mathf.Cos(time * 2.4f + s.Phase)), 1f, 1f);
            }
        }
    }
}

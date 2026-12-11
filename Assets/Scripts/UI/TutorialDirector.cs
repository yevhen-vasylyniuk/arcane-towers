using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>Кроки навчального бою в сцені Arena.</summary>
    public enum TutorialStep
    {
        Inactive = 0,
        EnergyIntro = 1,
        PlayKnight = 2,
        PlayArcher = 3,
        CastMeteor = 4,
        PlayPhoenix = 5,
        TowerDestroyed = 6,
        DestroyFortress = 7,
        Completed = 8
    }

    /// <summary>
    /// Режисер навчального бою в сцені Arena. Активується лише коли MatchSettings.IsTutorial == true;
    /// у звичайному матчі ховає свій оверлей і ніяк не втручається в гру.
    /// Веде гравця крізь 6 кроків (енергія -> Лицар -> Чарострілець -> Метеор -> Фенікс і вежа -> фортеця),
    /// затемнює зайві ділянки, підсвічує ціль, показує підказку та кнопку «Пропустити навчання».
    /// </summary>
    public class TutorialDirector : MonoBehaviour
    {
        private const string TutorialDoneKey = "tutorial_done";
        private const float CanvasW = 1080f;
        private const float CanvasH = 1920f;

        [Header("Кореневий оверлей та затемнення (4 смуги навколо вікна)")]
        [SerializeField] private GameObject overlayRoot;
        [SerializeField] private Image dimTop;
        [SerializeField] private Image dimBottom;
        [SerializeField] private Image dimLeft;
        [SerializeField] private Image dimRight;

        [Header("Підсвітка, стрілка та мітка на арені")]
        [SerializeField] private RectTransform highlightFrame;
        [SerializeField] private RectTransform pointerArrow;
        [SerializeField] private RectTransform arenaTargetRing;

        [Header("Панель підказки та кнопки")]
        [SerializeField] private RectTransform hintPanel;
        [SerializeField] private Text hintText;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button skipButton;

        [Header("Фінальне вікно «Навчання пройдено!»")]
        [SerializeField] private GameObject completePanel;
        [SerializeField] private Button completeMenuButton;

        /// <summary>Єдиний екземпляр у сцені Arena.</summary>
        public static TutorialDirector Instance { get; private set; }

        /// <summary>Чи проходив або пропускав гравець навчання раніше (PlayerPrefs).</summary>
        public static bool IsTutorialDone => PlayerPrefs.GetInt(TutorialDoneKey, 0) != 0;

        /// <summary>Зберігає прапорець проходження навчання в PlayerPrefs.</summary>
        public static void SetTutorialDone(bool done)
        {
            PlayerPrefs.SetInt(TutorialDoneKey, done ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Поточний крок навчання.</summary>
        public TutorialStep CurrentStep { get; private set; } = TutorialStep.Inactive;

        /// <summary>Лінія, у яку гравець поставив Рунного лицаря на кроці 2.</summary>
        public Lane ChosenLane { get; private set; } = Lane.Left;

        /// <summary>Світова позиція групи ворожих Кістяків для кроку 4 (Метеор).</summary>
        public Vector2 MeteorTargetWorld { get; private set; } = new Vector2(-3f, 1.55f);

        /// <summary>Чи показане фінальне вікно «Навчання пройдено!».</summary>
        public bool IsCompletePanelVisible => completePanel != null && completePanel.activeSelf;

        private GameManager gm;
        private ArenaLayout arena;
        private int knightSlot;
        private int archerSlot = 1;
        private int meteorSlot = 2;
        private int phoenixSlot = 3;
        private bool phoenixPlayed;
        private bool towerDestroyedSubscribed;
        private Vector2 arrowBasePos;
        private bool arrowVisible;
        private bool highlightVisible;
        private bool ringVisible;

        private void Awake()
        {
            Instance = this;
            if (overlayRoot != null) overlayRoot.SetActive(false);
            if (completePanel != null) completePanel.SetActive(false);
        }

        private void Start()
        {
            if (!MatchSettings.IsTutorial)
            {
                enabled = false;
                return;
            }

            gm = GameManager.Instance;
            arena = ArenaLayout.Instance;
            if (gm == null || arena == null)
            {
                enabled = false;
                return;
            }

            if (nextButton != null) nextButton.onClick.AddListener(OnNextClicked);
            if (skipButton != null) skipButton.onClick.AddListener(OnSkipClicked);
            if (completeMenuButton != null) completeMenuButton.onClick.AddListener(OnCompleteMenuClicked);

            if (gm.PlayerSide != null) gm.PlayerSide.CardPlayed += OnPlayerCardPlayed;
            SubscribeEnemyTowers(true);

            // На перших кроках ворожі споруди невразливі, щоб юніти не зруйнували вежу раніше кроку 5.
            SetEnemyBuildingsInvulnerable(true, true);

            if (overlayRoot != null) overlayRoot.SetActive(true);
            if (completePanel != null) completePanel.SetActive(false);
            if (skipButton != null) skipButton.gameObject.SetActive(true);

            EnterStep(TutorialStep.EnergyIntro);
        }

        private void OnDestroy()
        {
            if (nextButton != null) nextButton.onClick.RemoveListener(OnNextClicked);
            if (skipButton != null) skipButton.onClick.RemoveListener(OnSkipClicked);
            if (completeMenuButton != null) completeMenuButton.onClick.RemoveListener(OnCompleteMenuClicked);
            if (gm != null && gm.PlayerSide != null)
            {
                gm.PlayerSide.CardPlayed -= OnPlayerCardPlayed;
                gm.PlayerSide.PlaySlotFilter = null;
            }
            SubscribeEnemyTowers(false);
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (CurrentStep == TutorialStep.Inactive) return;

            float t = Time.unscaledTime;
            if (highlightVisible && highlightFrame != null)
            {
                float s = 1f + 0.03f * Mathf.Sin(t * 5f);
                highlightFrame.localScale = new Vector3(s, s, 1f);
            }
            if (arrowVisible && pointerArrow != null)
            {
                float bob = Mathf.Sin(t * 6f) * 14f;
                pointerArrow.anchoredPosition = arrowBasePos + new Vector2(0f, bob);
            }
            if (ringVisible && arenaTargetRing != null)
            {
                float s = 1f + 0.08f * Mathf.Sin(t * 5f);
                arenaTargetRing.localScale = new Vector3(s, s, 1f);
            }

            // Страхівка на випадок, якщо фортеця вже впала на кроці 7.
            if (CurrentStep == TutorialStep.DestroyFortress && gm != null)
            {
                Tower ef = arena != null ? arena.GetFortress(Team.Enemy) : null;
                if ((ef != null && ef.IsDestroyed) || gm.State == MatchState.Finished)
                    EnterStep(TutorialStep.Completed);
            }
        }

        // ------------------------------------------------------------------ керування кроками

        /// <summary>Кнопка «Далі» на кроці 1 та після знищення вежі на кроці 5.</summary>
        public void OnNextClicked()
        {
            AudioManager.Play(SfxId.Click);
            if (CurrentStep == TutorialStep.EnergyIntro) EnterStep(TutorialStep.PlayKnight);
            else if (CurrentStep == TutorialStep.TowerDestroyed) EnterStep(TutorialStep.DestroyFortress);
        }

        /// <summary>Кнопка «Пропустити навчання»: ставить tutorial_done і повертає в меню без зміни PlayerStats.</summary>
        public void OnSkipClicked()
        {
            AudioManager.Play(SfxId.Click);
            SetTutorialDone(true);
            MatchSettings.IsTutorial = false;
            if (gm != null) gm.LoadMenu();
        }

        /// <summary>Кнопка «В МЕНЮ» на фінальному вікні «Навчання пройдено!».</summary>
        public void OnCompleteMenuClicked()
        {
            AudioManager.Play(SfxId.Click);
            SetTutorialDone(true);
            MatchSettings.IsTutorial = false;
            if (gm != null) gm.LoadMenu();
        }

        private void EnterStep(TutorialStep step)
        {
            CurrentStep = step;
            PlayerSide side = gm != null ? gm.PlayerSide : null;

            switch (step)
            {
                case TutorialStep.EnergyIntro:
                    if (side != null)
                    {
                        if (side.Energy != null) side.Energy.FillToMax();
                        side.PlaySlotFilter = _ => false;
                    }
                    SetHint("Це енергія. Вона накопичується з часом — кожна карта коштує енергію.", 610f, true);
                    SetSpotlight(152f, 2f, 1068f, 74f, 0.65f, true);
                    SetHighlight(152f, 2f, 1068f, 74f, true);
                    SetArrow(new Vector2(610f, 122f), 180f, true);
                    SetArenaRing(Vector2.zero, 0f, false);
                    break;

                case TutorialStep.PlayKnight:
                    knightSlot = FindSlotByCardId("knight", 0);
                    if (side != null)
                    {
                        if (side.Energy != null) side.Energy.EnsureAtLeast(5f);
                        side.PlaySlotFilter = s => s == knightSlot;
                    }
                    SetHint("Перетягни Рунного лицаря на свою половину поля.", 1430f, false);
                    // Затемнюємо лише ворожу половину, залишаючи поле гравця і карти світлими й клікабельними.
                    SetSpotlight(0f, 0f, CanvasW, 1020f, 0.52f, false);
                    HighlightCardSlot(knightSlot);
                    SetArenaRing(Vector2.zero, 0f, false);
                    break;

                case TutorialStep.PlayArcher:
                    archerSlot = FindSlotByCardId("archer", 1);
                    SpawnTutorialSkeletons(2, LaneX(ChosenLane), 2.35f);
                    if (side != null)
                    {
                        if (side.Energy != null) side.Energy.EnsureAtLeast(5f);
                        side.PlaySlotFilter = s => s == archerSlot;
                    }
                    SetHint("Вороги йдуть! Твої вежі стріляють самі, а лицар захищає. Додай Чарострільця позаду лицаря.", 1470f, false);
                    SetSpotlight(0f, 0f, CanvasW, 1240f, 0.45f, false);
                    HighlightCardSlot(archerSlot);
                    SetArenaRing(Vector2.zero, 0f, false);
                    break;

                case TutorialStep.CastMeteor:
                    meteorSlot = FindSlotByCardId("meteor", 2);
                    MeteorTargetWorld = new Vector2(LaneX(ChosenLane), 1.55f);
                    SpawnTutorialSkeletons(3, MeteorTargetWorld.x, MeteorTargetWorld.y);
                    if (side != null)
                    {
                        if (side.Energy != null) side.Energy.EnsureAtLeast(6f);
                        side.PlaySlotFilter = s => s == meteorSlot;
                    }
                    SetHint("Закляття б'ють по області. Кинь Метеор на групу ворогів.", 1530f, false);
                    SetSpotlight(0f, 0f, CanvasW, 1320f, 0.45f, false);
                    HighlightCardSlot(meteorSlot);
                    SetArenaRing(WorldToCanvas(MeteorTargetWorld), 270f, true);
                    break;

                case TutorialStep.PlayPhoenix:
                    phoenixSlot = FindSlotByCardId("drake", 3);
                    phoenixPlayed = false;
                    // Відкриваємо ворожі вежі для атаки й знижуємо HP, щоб Фенікс впевнено добив вежу.
                    SetEnemyBuildingsInvulnerable(false, true);
                    LowerEnemyLaneTowers(160f);
                    if (side != null)
                    {
                        if (side.Energy != null) side.Energy.EnsureAtLeast(6f);
                        side.PlaySlotFilter = s => s == phoenixSlot;
                    }
                    SetHint("Фенікс літає й відроджується з яйця. Відправ його на ворожу вежу.", 640f, false);
                    SetSpotlight(0f, 0f, CanvasW, CanvasH, 0f, false);
                    HighlightCardSlot(phoenixSlot);
                    Tower targetTower = arena != null ? arena.GetLaneTower(Team.Enemy, ChosenLane) : null;
                    if (targetTower != null && !targetTower.IsDestroyed)
                        SetArenaRing(WorldToCanvas((Vector2)targetTower.transform.position + new Vector2(0f, 0.8f)), 240f, true);
                    else
                        SetArenaRing(Vector2.zero, 0f, false);
                    break;

                case TutorialStep.TowerDestroyed:
                    if (side != null) side.PlaySlotFilter = _ => false;
                    SetHint("Вежа знищена — це 1 зірка!", 980f, true);
                    SetSpotlight(0f, 0f, 0f, 0f, 0.45f, true);
                    SetHighlight(0f, 0f, 0f, 0f, false);
                    SetArrow(Vector2.zero, 0f, false);
                    SetArenaRing(Vector2.zero, 0f, false);
                    break;

                case TutorialStep.DestroyFortress:
                    SetEnemyBuildingsInvulnerable(false, false);
                    Tower fortress = arena != null ? arena.GetFortress(Team.Enemy) : null;
                    if (fortress != null && !fortress.IsDestroyed)
                        fortress.Health.SetCurrent(Mathf.Min(fortress.Health.Current, 220f));
                    if (side != null)
                    {
                        if (side.Energy != null) side.Energy.FillToMax();
                        side.PlaySlotFilter = null;
                    }
                    SetHint("Зруйнуй ворожу фортецю — це перемога і 3 зірки.", 620f, false);
                    SetSpotlight(0f, 0f, CanvasW, CanvasH, 0f, false);
                    SetHighlight(0f, 0f, 0f, 0f, false);
                    if (fortress != null)
                    {
                        Vector2 fc = WorldToCanvas((Vector2)fortress.transform.position + new Vector2(0f, 0.85f));
                        SetArenaRing(fc, 300f, true);
                        SetArrow(fc + new Vector2(0f, -185f), 0f, true);
                    }
                    break;

                case TutorialStep.Completed:
                    SetTutorialDone(true);
                    if (side != null) side.PlaySlotFilter = _ => false;
                    if (hintPanel != null) hintPanel.gameObject.SetActive(false);
                    if (skipButton != null) skipButton.gameObject.SetActive(false);
                    SetSpotlight(0f, 0f, CanvasW, CanvasH, 0f, false);
                    SetHighlight(0f, 0f, 0f, 0f, false);
                    SetArrow(Vector2.zero, 0f, false);
                    SetArenaRing(Vector2.zero, 0f, false);
                    if (completePanel != null) completePanel.SetActive(true);
                    break;
            }
        }

        // ------------------------------------------------------------------ реакція на дії гравця

        private void OnPlayerCardPlayed(CardData card, Vector2 worldPos)
        {
            if (card == null) return;

            switch (CurrentStep)
            {
                case TutorialStep.PlayKnight:
                    if (card.id == "knight")
                    {
                        ChosenLane = arena != null ? arena.LaneOf(worldPos) : (worldPos.x < 0f ? Lane.Left : Lane.Right);
                        EnterStep(TutorialStep.PlayArcher);
                    }
                    break;

                case TutorialStep.PlayArcher:
                    if (card.id == "archer")
                        EnterStep(TutorialStep.CastMeteor);
                    break;

                case TutorialStep.CastMeteor:
                    if (card.id == "meteor")
                        EnterStep(TutorialStep.PlayPhoenix);
                    break;

                case TutorialStep.PlayPhoenix:
                    if (card.id == "drake" && !phoenixPlayed)
                    {
                        phoenixPlayed = true;
                        // Після виклику Фенікса відкриваємо всі карти і знімаємо виділення слота, доки впаде вежа.
                        if (gm != null && gm.PlayerSide != null)
                        {
                            gm.PlayerSide.PlaySlotFilter = null;
                            if (gm.PlayerSide.Energy != null) gm.PlayerSide.Energy.EnsureAtLeast(6f);
                        }
                        SetHighlight(0f, 0f, 0f, 0f, false);
                        SetArrow(Vector2.zero, 0f, false);

                        // Якщо гравець послав Фенікса в іншу лінію — оновлюємо мітку на її вежу.
                        Lane phoenixLane = arena != null ? arena.LaneOf(worldPos) : ChosenLane;
                        Tower t = arena != null ? arena.GetLaneTower(Team.Enemy, phoenixLane) : null;
                        if (t != null && !t.IsDestroyed)
                            SetArenaRing(WorldToCanvas((Vector2)t.transform.position + new Vector2(0f, 0.8f)), 240f, true);
                    }
                    break;
            }
        }

        private void OnEnemyTowerDestroyed(Tower tower)
        {
            if (tower == null || tower.Team != Team.Enemy) return;
            if (tower.IsFortress)
            {
                if (CurrentStep != TutorialStep.Completed && CurrentStep != TutorialStep.Inactive)
                    EnterStep(TutorialStep.Completed);
                return;
            }

            if (CurrentStep == TutorialStep.PlayPhoenix)
                EnterStep(TutorialStep.TowerDestroyed);
        }

        // ------------------------------------------------------------------ допоміжні для бою

        private void SubscribeEnemyTowers(bool subscribe)
        {
            if (arena == null) return;
            if (subscribe && towerDestroyedSubscribed) return;
            if (!subscribe && !towerDestroyedSubscribed) return;

            Tower[] enemyBuildings = arena.GetBuildings(Team.Enemy);
            for (int i = 0; i < enemyBuildings.Length; i++)
            {
                if (enemyBuildings[i] == null) continue;
                if (subscribe) enemyBuildings[i].Destroyed += OnEnemyTowerDestroyed;
                else enemyBuildings[i].Destroyed -= OnEnemyTowerDestroyed;
            }
            towerDestroyedSubscribed = subscribe;
        }

        private void SetEnemyBuildingsInvulnerable(bool laneTowers, bool fortress)
        {
            if (arena == null) return;
            Tower[] buildings = arena.GetBuildings(Team.Enemy);
            for (int i = 0; i < buildings.Length; i++)
            {
                if (buildings[i] == null || buildings[i].Health == null) continue;
                buildings[i].Health.Invulnerable = buildings[i].IsFortress ? fortress : laneTowers;
            }
        }

        private void LowerEnemyLaneTowers(float targetHp)
        {
            if (arena == null) return;
            Tower left = arena.GetLaneTower(Team.Enemy, Lane.Left);
            Tower right = arena.GetLaneTower(Team.Enemy, Lane.Right);
            if (left != null && !left.IsDestroyed) left.Health.SetCurrent(Mathf.Min(left.Health.Current, targetHp));
            if (right != null && !right.IsDestroyed) right.Health.SetCurrent(Mathf.Min(right.Health.Current, targetHp));
        }

        private void SpawnTutorialSkeletons(int count, float x, float y)
        {
            if (gm == null || gm.Config == null || UnitSpawner.Instance == null) return;
            UnitData skeleton = FindUnitByCardId("imps");
            if (skeleton == null) return;
            UnitSpawner.Instance.SpawnUnits(skeleton, count, new Vector2(x, y), Team.Enemy);
        }

        private UnitData FindUnitByCardId(string cardId)
        {
            if (gm == null || gm.Config == null || gm.Config.allCards == null) return null;
            for (int i = 0; i < gm.Config.allCards.Length; i++)
            {
                CardData c = gm.Config.allCards[i];
                if (c != null && c.id == cardId) return c.unit;
            }
            return null;
        }

        private int FindSlotByCardId(string cardId, int fallback)
        {
            if (gm == null || gm.PlayerSide == null || gm.PlayerSide.Cards == null) return fallback;
            var hand = gm.PlayerSide.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
                if (hand[i] != null && hand[i].id == cardId) return i;
            return fallback;
        }

        private static float LaneX(Lane lane) => lane == Lane.Left ? -3f : 3f;

        /// <summary>Перетворює світові координати арени в піксельні координати Canvas (0..1080, 0..1920).</summary>
        private static Vector2 WorldToCanvas(Vector2 worldPos)
        {
            return new Vector2(CanvasW * 0.5f + worldPos.x * 100f, CanvasH * 0.5f + worldPos.y * 100f);
        }

        // ------------------------------------------------------------------ візуальна підсвітка

        private void SetHint(string text, float centerY, bool showNext)
        {
            if (hintPanel == null) return;
            hintPanel.gameObject.SetActive(true);
            float height = showNext ? 268f : 196f;
            hintPanel.anchoredPosition = new Vector2(0f, centerY);
            hintPanel.sizeDelta = new Vector2(960f, height);

            if (hintText != null)
            {
                hintText.text = text;
                RectTransform rt = hintText.rectTransform;
                rt.offsetMin = new Vector2(44f, showNext ? 104f : 26f);
                rt.offsetMax = new Vector2(-44f, -26f);
            }
            if (nextButton != null) nextButton.gameObject.SetActive(showNext);
        }

        private void HighlightCardSlot(int slot)
        {
            float cx = 304f + Mathf.Clamp(slot, 0, 3) * 216f;
            float cy = 197f;
            SetHighlight(cx - 108f, cy - 139f, cx + 108f, cy + 139f, true);
            SetArrow(new Vector2(cx, cy + 188f), 180f, true);
        }

        /// <summary>Розташовує 4 темні прямокутники навколо світлого вікна [xMin..xMax, yMin..yMax].</summary>
        private void SetSpotlight(float xMin, float yMin, float xMax, float yMax, float alpha, bool blockRays)
        {
            bool visible = alpha > 0.005f;
            Color col = new Color(0.02f, 0.01f, 0.06f, alpha);
            xMin = Mathf.Clamp(xMin, 0f, CanvasW);
            xMax = Mathf.Clamp(xMax, xMin, CanvasW);
            yMin = Mathf.Clamp(yMin, 0f, CanvasH);
            yMax = Mathf.Clamp(yMax, yMin, CanvasH);

            PlaceDimRect(dimTop, 0f, yMax, CanvasW, CanvasH, col, visible && CanvasH - yMax > 1f, blockRays);
            PlaceDimRect(dimBottom, 0f, 0f, CanvasW, yMin, col, visible && yMin > 1f, blockRays);
            PlaceDimRect(dimLeft, 0f, yMin, xMin, yMax, col, visible && xMin > 1f && yMax > yMin, blockRays);
            PlaceDimRect(dimRight, xMax, yMin, CanvasW, yMax, col, visible && CanvasW - xMax > 1f && yMax > yMin, blockRays);
        }

        private static void PlaceDimRect(Image img, float x0, float y0, float x1, float y1, Color col, bool on, bool raycast)
        {
            if (img == null) return;
            img.gameObject.SetActive(on);
            if (!on) return;
            img.color = col;
            img.raycastTarget = raycast;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x0, y0);
            rt.sizeDelta = new Vector2(Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
        }

        private void SetHighlight(float x0, float y0, float x1, float y1, bool on)
        {
            highlightVisible = on;
            if (highlightFrame == null) return;
            highlightFrame.gameObject.SetActive(on);
            if (!on) return;
            highlightFrame.anchorMin = Vector2.zero;
            highlightFrame.anchorMax = Vector2.zero;
            highlightFrame.pivot = new Vector2(0.5f, 0.5f);
            highlightFrame.anchoredPosition = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
            highlightFrame.sizeDelta = new Vector2(Mathf.Max(20f, x1 - x0), Mathf.Max(20f, y1 - y0));
        }

        private void SetArrow(Vector2 canvasPos, float zRotation, bool on)
        {
            arrowVisible = on;
            arrowBasePos = canvasPos;
            if (pointerArrow == null) return;
            pointerArrow.gameObject.SetActive(on);
            if (!on) return;
            pointerArrow.anchorMin = Vector2.zero;
            pointerArrow.anchorMax = Vector2.zero;
            pointerArrow.pivot = new Vector2(0.5f, 0.5f);
            pointerArrow.anchoredPosition = canvasPos;
            pointerArrow.localRotation = Quaternion.Euler(0f, 0f, zRotation);
        }

        private void SetArenaRing(Vector2 canvasPos, float diameter, bool on)
        {
            ringVisible = on;
            if (arenaTargetRing == null) return;
            arenaTargetRing.gameObject.SetActive(on);
            if (!on) return;
            arenaTargetRing.anchorMin = Vector2.zero;
            arenaTargetRing.anchorMax = Vector2.zero;
            arenaTargetRing.pivot = new Vector2(0.5f, 0.5f);
            arenaTargetRing.anchoredPosition = canvasPos;
            arenaTargetRing.sizeDelta = new Vector2(diameter, diameter);
        }
    }
}

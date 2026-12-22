using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// HUD арени: таймер, енергія (смуга + число + 10 точок), 4 карти, наступна карта,
    /// зворотний відлік, банер "x2 енергія", короткі повідомлення, панель результату та гарячі клавіші.
    /// Усе читає з GameManager кожен кадр (опитування), тому порядок ініціалізації не важливий.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("Таймер і енергія")]
        [SerializeField] private GameObject timerPill;
        [SerializeField] private Text timerText;
        [SerializeField] private Image energyFill;
        [SerializeField] private Text energyText;
        [SerializeField] private Image[] energyPips;

        [Header("Карти")]
        [SerializeField] private CardView[] cardViews;
        [SerializeField] private Image nextCardIcon;
        [SerializeField] private Text nextCardCost;

        [Header("Банери та повідомлення")]
        [SerializeField] private GameObject lastMinuteBanner;
        [SerializeField] private Image countdownImage;
        [SerializeField] private Image countdownBurst;
        [SerializeField] private Sprite[] countdownSprites;   // [0] — «БІЙ!», [1..3] — цифри
        [SerializeField] private Text messageText;

        [Header("Результат")]
        [SerializeField] private ResultScreen resultScreen;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button menuButton;

        [Header("Ввід")]
        [SerializeField] private DeployInput deployInput;

        [Header("Гучність у матчі")]
        [SerializeField] private Button settingsButton;   // шестерня справа вгорі
        [SerializeField] private GameObject settingsPanel; // панель із повзунками
        [SerializeField] private Button exitToMenuButton;  // "Вийти в меню" в цій панелі

        private static readonly Color PipFull = new Color(0.75f, 0.35f, 1f, 1f);
        private static readonly Color PipEmpty = new Color(0.15f, 0.1f, 0.2f, 0.7f);

        private GameManager gm;
        private CardData[] shownCards;
        private MatchState prevState = MatchState.Countdown;
        private int lastCountNumber = -1;
        private const float GoTime = 1.1f;   // скільки видно «БІЙ!»
        private float countT = -1f;          // час показу знака відліку (<0 = не показується)
        private float countLife;
        private float countFrom = 1f;        // з якого розміру влітає
        private float bannerT = -1f;    // час життя банера (<0 = не показується)
        private float messageTimer;
        private bool resultShown;
        private Color timerBaseColor = Color.white;

        /// <summary>Ввід розгортання (потрібен CardView / іншим).</summary>
        public DeployInput DeployInput => deployInput;

        /// <summary>Ввід заблокований (матч завершено або GameManager відсутній).</summary>
        public bool InputBlocked => gm == null || gm.State == MatchState.Finished;

        private void Start()
        {
            gm = GameManager.Instance;
            shownCards = new CardData[cardViews != null ? cardViews.Length : 0];

            for (int i = 0; i < shownCards.Length; i++)
                if (cardViews[i] != null) cardViews[i].Bind(this, i);

            if (deployInput != null)
            {
                deployInput.Bind(this);
                deployInput.SelectionChanged += OnSelectionChanged;
            }

            if (timerText != null) timerBaseColor = timerText.color;
            if (timerPill != null && MatchSettings.IsTutorial) timerPill.SetActive(false);
            if (lastMinuteBanner != null) lastMinuteBanner.SetActive(false);
            HideCountdown();
            if (messageText != null) SetAlpha(messageText, 0f);

            if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
            if (menuButton != null) menuButton.onClick.AddListener(OnMenuClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
            if (exitToMenuButton != null) exitToMenuButton.onClick.AddListener(OnMenuClicked);
            if (settingsPanel != null) settingsPanel.SetActive(false);

            if (gm != null)
            {
                gm.LastMinuteStarted += OnLastMinuteStarted;
                gm.MatchEnded += OnMatchEnded;
            }
        }

        private void OnDestroy()
        {
            if (deployInput != null) deployInput.SelectionChanged -= OnSelectionChanged;
            if (restartButton != null) restartButton.onClick.RemoveListener(OnRestartClicked);
            if (menuButton != null) menuButton.onClick.RemoveListener(OnMenuClicked);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(OnSettingsClicked);
            if (exitToMenuButton != null) exitToMenuButton.onClick.RemoveListener(OnMenuClicked);
            if (gm != null)
            {
                gm.LastMinuteStarted -= OnLastMinuteStarted;
                gm.MatchEnded -= OnMatchEnded;
            }
        }

        // ---------------------------------------------------------------- публічний "клей"

        /// <summary>Коротке повідомлення-відмова (напр. "Недостатньо енергії"), яке згасає.</summary>
        public void ShowMessage(string text)
        {
            if (messageText == null) return;
            messageText.text = text;
            messageTimer = 1.8f;
            SetAlpha(messageText, 1f);
        }

        /// <summary>Клік по слоту: вибрати карту або зняти вибір, якщо вона вже вибрана.</summary>
        public void OnCardClicked(int slot)
        {
            if (InputBlocked || deployInput == null) return;
            if (!IsSlotAllowedByTutorial(slot)) { RejectLockedSlot(slot); return; }
            AudioManager.Play(SfxId.Click);
            if (deployInput.SelectedSlot == slot) deployInput.Deselect();
            else deployInput.Select(slot);
        }

        /// <summary>Початок перетягування карти: вибрати її і показати превʼю.</summary>
        public void OnCardDragBegin(int slot, Vector2 screenPos)
        {
            if (InputBlocked || deployInput == null) return;
            if (!IsSlotAllowedByTutorial(slot)) { RejectLockedSlot(slot); return; }
            deployInput.Select(slot);
            deployInput.UpdatePointer(screenPos);
        }

        private bool IsSlotAllowedByTutorial(int slot)
        {
            if (gm == null || gm.PlayerSide == null || gm.PlayerSide.PlaySlotFilter == null) return true;
            return gm.PlayerSide.PlaySlotFilter(slot);
        }

        private void RejectLockedSlot(int slot)
        {
            AudioManager.Play(SfxId.Error);
            ShowMessage("Виконай поточну підказку");
            ShakeCard(slot);
        }

        /// <summary>Рух під час перетягування: превʼю слідує за пальцем/мишею.</summary>
        public void OnCardDrag(Vector2 screenPos)
        {
            if (deployInput != null) deployInput.UpdatePointer(screenPos);
        }

        /// <summary>Відпускання карти над ареною: розіграти її в цій точці.</summary>
        public void OnCardDragEnd(int slot, Vector2 screenPos)
        {
            if (InputBlocked || deployInput == null) return;
            deployInput.PlayAt(slot, screenPos);
        }

        /// <summary>Струснути карту у слоті (відмова).</summary>
        public void ShakeCard(int slot)
        {
            if (cardViews != null && slot >= 0 && slot < cardViews.Length && cardViews[slot] != null)
                cardViews[slot].Shake();
        }

        // ---------------------------------------------------------------- події

        private void OnSelectionChanged(int slot)
        {
            if (cardViews == null) return;
            for (int i = 0; i < cardViews.Length; i++)
                if (cardViews[i] != null) cardViews[i].SetSelected(i == slot);
        }

        private void OnLastMinuteStarted()
        {
            if (bannerT >= 0f) return;
            bannerT = 0f;
            if (lastMinuteBanner != null) lastMinuteBanner.SetActive(true);
        }

        private void OnMatchEnded(MatchResult result)
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
            ShowResult(result);
        }

        /// <summary>Шестерня: показує або ховає панель гучності. Матч триває далі.</summary>
        private void OnSettingsClicked()
        {
            AudioManager.Play(SfxId.Click);
            if (settingsPanel != null) settingsPanel.SetActive(!settingsPanel.activeSelf);
        }

        private void OnRestartClicked()
        {
            AudioManager.Play(SfxId.Click);
            if (gm != null) gm.Restart();
        }

        private void OnMenuClicked()
        {
            AudioManager.Play(SfxId.Click);
            if (gm != null) gm.LoadMenu();
        }

        // ---------------------------------------------------------------- щокадрове оновлення

        private void Update()
        {
            if (gm == null) { gm = GameManager.Instance; if (gm == null) return; }
            float dt = Time.unscaledDeltaTime;

            UpdateTimer();
            UpdateEnergy();
            UpdateHand();
            UpdateCountdown();
            UpdateBanner(dt);
            UpdateMessage(dt);
            HandleKeyboard();

            // Страхівка: якщо подію MatchEnded пропущено, все одно покажемо результат.
            if (!resultShown && gm.State == MatchState.Finished) ShowResult(gm.Result);
            prevState = gm.State;
        }

        /// <summary>Таймер m:ss; в останню хвилину червоніє й пульсує.</summary>
        private void UpdateTimer()
        {
            if (timerText == null) return;
            int sec = Mathf.Max(0, Mathf.CeilToInt(gm.TimeLeft));
            timerText.text = (sec / 60) + ":" + (sec % 60).ToString("00");

            bool hot = gm.IsLastMinute && gm.State == MatchState.Playing;
            timerText.color = hot ? new Color(1f, 0.25f, 0.2f, 1f) : timerBaseColor;
            float s = hot ? 1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) : 1f;
            timerText.transform.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>Смуга енергії, число та 10 точок (часткова точка — напівпрозора).</summary>
        private void UpdateEnergy()
        {
            PlayerSide side = gm.PlayerSide;
            if (side == null || side.Energy == null) return;
            float cur = side.Energy.Current;
            int max = Mathf.Max(1, side.Energy.Max);

            if (energyFill != null) energyFill.fillAmount = Mathf.Clamp01(cur / max);
            if (energyText != null) energyText.text = Mathf.FloorToInt(cur).ToString();

            if (energyPips == null) return;
            for (int i = 0; i < energyPips.Length; i++)
            {
                if (energyPips[i] == null) continue;
                float fill = Mathf.Clamp01(cur - i);            // 0..1 для цієї точки
                Color c = Color.Lerp(PipEmpty, PipFull, fill);
                energyPips[i].color = c;
            }
        }

        /// <summary>Рука: показує змінені карти, доступність, прогрес і наступну карту.</summary>
        private void UpdateHand()
        {
            PlayerSide side = gm.PlayerSide;
            if (side == null || side.Cards == null || side.Cards.Hand == null || side.Energy == null) return;
            var hand = side.Cards.Hand;

            for (int i = 0; i < shownCards.Length; i++)
            {
                if (cardViews[i] == null) continue;
                CardData card = i < hand.Count ? hand[i] : null;
                if (card != shownCards[i])
                {
                    shownCards[i] = card;
                    cardViews[i].Show(card);
                }
                if (card != null)
                {
                    bool allowed = side.PlaySlotFilter == null || side.PlaySlotFilter(i);
                    float progress = !allowed ? 0f : (card.cost <= 0 ? 1f : Mathf.Clamp01(side.Energy.Current / card.cost));
                    cardViews[i].SetAffordable(allowed && side.Energy.CanAfford(card.cost), progress);
                }
                else cardViews[i].SetAffordable(true, 0f);
            }

            CardData next = side.Cards.NextCard;
            if (nextCardIcon != null)
            {
                nextCardIcon.enabled = next != null;
                if (next != null) nextCardIcon.sprite = next.icon;
            }
            if (nextCardCost != null) nextCardCost.text = next != null ? next.cost.ToString() : "";
        }

        /// <summary>
        /// Відлік «3, 2, 1, БІЙ!»: знак влітає великим, пружинить на місці й тане перед наступним.
        /// Іде за ігровим часом, як і сам відлік у GameManager.
        /// </summary>
        private void UpdateCountdown()
        {
            if (gm.State == MatchState.Countdown)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(gm.CountdownLeft));
                if (n != lastCountNumber) { lastCountNumber = n; ShowCount(n, 1f); }
            }
            else if (prevState == MatchState.Countdown && gm.State == MatchState.Playing)
            {
                ShowCount(0, GoTime);
            }

            if (countT < 0f || countdownImage == null) return;
            countT += Time.deltaTime;
            if (countT >= countLife) { HideCountdown(); return; }

            float land = Mathf.Clamp01(countT / 0.16f);
            float spring = countT > 0.16f ? 0.12f * Mathf.Exp(-(countT - 0.16f) * 11f) * Mathf.Sin((countT - 0.16f) * 26f) : 0f;
            float leave = Mathf.Clamp01((countT - (countLife - 0.22f)) / 0.22f);
            float scale = Mathf.Lerp(countFrom, 1f, land * land) - spring + 0.18f * leave * leave;
            countdownImage.transform.localScale = new Vector3(scale, scale, 1f);
            SetAlpha(countdownImage, land * (1f - leave));

            if (countdownBurst == null) return;
            float age = Mathf.Clamp01((countT - 0.12f) / (countLife - 0.12f));     // спалахує в мить приземлення
            float size = Mathf.Lerp(0.55f, 1.05f, 1f - (1f - age) * (1f - age));
            countdownBurst.transform.localScale = new Vector3(size, size, 1f);
            countdownBurst.transform.localRotation = Quaternion.Euler(0f, 0f, age * 7f);
            SetAlpha(countdownBurst, countT < 0.12f ? 0f : (1f - age) * (1f - leave));
        }

        /// <summary>Показує знак відліку: 0 — «БІЙ!», 1–3 — цифри.</summary>
        private void ShowCount(int index, float life)
        {
            if (countdownImage == null || countdownSprites == null || index >= countdownSprites.Length || countdownSprites[index] == null)
            {
                HideCountdown();
                return;
            }
            countdownImage.sprite = countdownSprites[index];
            countdownImage.SetNativeSize();
            SetAlpha(countdownImage, 0f);
            countdownImage.gameObject.SetActive(true);
            if (countdownBurst != null)
            {
                SetAlpha(countdownBurst, 0f);
                countdownBurst.gameObject.SetActive(true);
            }
            countLife = life;
            countFrom = index == 0 ? 1.2f : 2.1f;     // широкий напис не має вилазити за екран
            countT = 0f;
        }

        private void HideCountdown()
        {
            countT = -1f;
            if (countdownImage != null) countdownImage.gameObject.SetActive(false);
            if (countdownBurst != null) countdownBurst.gameObject.SetActive(false);
        }

        /// <summary>Банер "x2 ЕНЕРГІЯ": з'являється з відскоком і зникає за ~3 с.</summary>
        private void UpdateBanner(float dt)
        {
            // Якщо подію пропущено — запускаємо за станом.
            if (bannerT < 0f && gm.IsLastMinute && gm.State == MatchState.Playing && !bannerDone) OnLastMinuteStarted();
            if (bannerT < 0f || lastMinuteBanner == null) return;

            bannerT += dt;
            float pop = Mathf.Clamp01(bannerT / 0.4f);
            float s = pop < 0.6f ? Mathf.Lerp(0f, 1.25f, pop / 0.6f) : Mathf.Lerp(1.25f, 1f, (pop - 0.6f) / 0.4f);
            lastMinuteBanner.transform.localScale = new Vector3(s, s, 1f);

            if (bannerT > 3f)
            {
                lastMinuteBanner.SetActive(false);
                bannerT = -1f;
                bannerDone = true;
            }
        }
        private bool bannerDone;

        /// <summary>Повідомлення повільно згасає в кінці свого часу.</summary>
        private void UpdateMessage(float dt)
        {
            if (messageText == null || messageTimer <= 0f) return;
            messageTimer -= dt;
            SetAlpha(messageText, Mathf.Clamp01(messageTimer / 0.5f));
        }

        /// <summary>Показує екран результату (один раз; у навчанні не показується).</summary>
        private void ShowResult(MatchResult result)
        {
            if (resultShown || MatchSettings.IsTutorial) return;
            resultShown = true;

            if (deployInput != null) deployInput.Deselect();
            if (lastMinuteBanner != null) lastMinuteBanner.SetActive(false);
            HideCountdown();
            if (resultScreen == null) return;

            // Впала фортеця: спершу даємо побачити обвал, потім показуємо результат.
            bool playerFell = FortressFell(Team.Player), enemyFell = FortressFell(Team.Enemy);
            MatchStats stats = gm.Stats;
            resultScreen.Show(result, gm.PlayerStars,
                stats != null ? stats.Get(Team.Player).towersDestroyed : 0,
                stats != null ? stats.Get(Team.Enemy).towersDestroyed : 0,
                playerFell, enemyFell, gm.NewlyUnlockedCards, playerFell || enemyFell ? CollapseDelay : 0f);
        }

        private const float CollapseDelay = 1.2f;   // скільки секунд видно обвал фортеці до екрана результату

        private static bool FortressFell(Team team)
        {
            ArenaLayout arena = ArenaLayout.Instance;
            Tower fortress = arena != null ? arena.GetFortress(team) : null;
            return fortress != null && fortress.IsDestroyed;
        }

        /// <summary>Клавіші 1-4 вибирають карту, Esc знімає вибір, R — рестарт після матчу.</summary>
        private void HandleKeyboard()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (gm.State == MatchState.Finished)
            {
                if (kb.rKey.wasPressedThisFrame) OnRestartClicked();
                return;
            }
            if (deployInput == null) return;

            if (kb.digit1Key.wasPressedThisFrame) OnCardClicked(0);
            else if (kb.digit2Key.wasPressedThisFrame) OnCardClicked(1);
            else if (kb.digit3Key.wasPressedThisFrame) OnCardClicked(2);
            else if (kb.digit4Key.wasPressedThisFrame) OnCardClicked(3);
            else if (kb.escapeKey.wasPressedThisFrame) deployInput.Deselect();
        }

        private static void SetAlpha(Graphic t, float a)
        {
            Color c = t.color;
            c.a = a;
            t.color = c;
        }
    }
}

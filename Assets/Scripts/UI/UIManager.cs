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
        [SerializeField] private Text countdownText;
        [SerializeField] private Text messageText;

        [Header("Результат")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultTitle;
        [SerializeField] private Text resultSubtitle;
        [SerializeField] private Text resultStats;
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
        private float countPopT = 1f;
        private float goTimer;          // скільки ще показувати "БІЙ!"
        private float bannerT = -1f;    // час життя банера (<0 = не показується)
        private float messageTimer;
        private bool resultShown;
        private float resultT;
        private CanvasGroup resultGroup;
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
            if (resultPanel != null) resultPanel.SetActive(false);
            if (lastMinuteBanner != null) lastMinuteBanner.SetActive(false);
            if (countdownText != null) countdownText.gameObject.SetActive(false);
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
            AudioManager.Play(SfxId.Click);
            if (deployInput.SelectedSlot == slot) deployInput.Deselect();
            else deployInput.Select(slot);
        }

        /// <summary>Початок перетягування карти: вибрати її і показати превʼю.</summary>
        public void OnCardDragBegin(int slot, Vector2 screenPos)
        {
            if (InputBlocked || deployInput == null) return;
            deployInput.Select(slot);
            deployInput.UpdatePointer(screenPos);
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
            UpdateCountdown(dt);
            UpdateBanner(dt);
            UpdateMessage(dt);
            UpdateResult(dt);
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
                    float progress = card.cost <= 0 ? 1f : Mathf.Clamp01(side.Energy.Current / card.cost);
                    cardViews[i].SetAffordable(side.Energy.CanAfford(card.cost), progress);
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

        /// <summary>Відлік "3, 2, 1, БІЙ!" з анімацією "поп" при кожній зміні.</summary>
        private void UpdateCountdown(float dt)
        {
            if (countdownText == null) return;

            if (gm.State == MatchState.Countdown)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(gm.CountdownLeft));
                countdownText.gameObject.SetActive(true);
                countdownText.text = n.ToString();
                SetAlpha(countdownText, 1f);
                if (n != lastCountNumber) { lastCountNumber = n; countPopT = 0f; }
            }
            else if (prevState == MatchState.Countdown && gm.State == MatchState.Playing)
            {
                goTimer = 0.9f;
                countdownText.text = "БІЙ!";
                countPopT = 0f;
            }

            if (goTimer > 0f && gm.State != MatchState.Countdown)
            {
                goTimer -= dt;
                countdownText.gameObject.SetActive(true);
                SetAlpha(countdownText, Mathf.Clamp01(goTimer / 0.4f));
                if (goTimer <= 0f) countdownText.gameObject.SetActive(false);
            }
            else if (gm.State != MatchState.Countdown && goTimer <= 0f && countdownText.gameObject.activeSelf)
            {
                countdownText.gameObject.SetActive(false);
            }

            if (countPopT < 1f) countPopT = Mathf.Min(1f, countPopT + dt / 0.35f);
            float s = Mathf.Lerp(1.7f, 1f, 1f - (1f - countPopT) * (1f - countPopT));
            countdownText.transform.localScale = new Vector3(s, s, 1f);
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

        /// <summary>Показує панель результату зі статистикою (один раз).</summary>
        private void ShowResult(MatchResult result)
        {
            if (resultShown) return;
            resultShown = true;
            resultT = 0f;

            if (deployInput != null) deployInput.Deselect();
            if (lastMinuteBanner != null) lastMinuteBanner.SetActive(false);
            if (countdownText != null) countdownText.gameObject.SetActive(false);

            string title, subtitle;
            Color color;
            switch (result)
            {
                case MatchResult.Victory:
                    title = "VICTORY"; subtitle = "Перемога!"; color = new Color(1f, 0.85f, 0.25f); break;
                case MatchResult.Defeat:
                    title = "DEFEAT"; subtitle = "Поразка"; color = new Color(1f, 0.3f, 0.25f); break;
                default:
                    title = "DRAW"; subtitle = "Нічия"; color = new Color(0.8f, 0.85f, 0.9f); break;
            }
            if (resultTitle != null) { resultTitle.text = title; resultTitle.color = color; }
            if (resultSubtitle != null) resultSubtitle.text = subtitle;
            if (resultStats != null) resultStats.text = BuildStatsText();

            if (resultPanel != null)
            {
                resultGroup = resultPanel.GetComponent<CanvasGroup>();
                if (resultGroup == null) resultGroup = resultPanel.AddComponent<CanvasGroup>();
                resultGroup.alpha = 0f;
                resultPanel.transform.localScale = Vector3.one * 0.8f;
                resultPanel.SetActive(true);
            }
        }

        /// <summary>Складає текст статистики обох сторін.</summary>
        private string BuildStatsText()
        {
            MatchStats stats = gm.Stats;
            if (stats == null) return "";
            TeamStats p = stats.Get(Team.Player);
            TeamStats e = stats.Get(Team.Enemy);
            return PlayerProfile.Nickname + "  —  Ворог\n\n"
                 + "Знищено веж:  " + p.towersDestroyed + "  —  " + e.towersDestroyed + "\n"
                 + "Завдано шкоди:  " + Mathf.RoundToInt(p.damageDealt) + "  —  " + Mathf.RoundToInt(e.damageDealt) + "\n"
                 + "Війська:  " + p.unitsDeployed + "  —  " + e.unitsDeployed + "\n"
                 + "Закляття:  " + p.spellsCast + "  —  " + e.spellsCast + "\n"
                 + "Витрачено енергії:  " + Mathf.RoundToInt(p.energySpent) + "  —  " + Mathf.RoundToInt(e.energySpent);
        }

        /// <summary>Поява панелі результату: згасання + збільшення за 0.4 с.</summary>
        private void UpdateResult(float dt)
        {
            if (!resultShown || resultGroup == null || resultT >= 1f) return;
            resultT = Mathf.Min(1f, resultT + dt / 0.4f);
            float e = 1f - (1f - resultT) * (1f - resultT);
            resultGroup.alpha = e;
            resultPanel.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, e);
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

            if (kb.digit1Key.wasPressedThisFrame) deployInput.Select(0);
            else if (kb.digit2Key.wasPressedThisFrame) deployInput.Select(1);
            else if (kb.digit3Key.wasPressedThisFrame) deployInput.Select(2);
            else if (kb.digit4Key.wasPressedThisFrame) deployInput.Select(3);
            else if (kb.escapeKey.wasPressedThisFrame) deployInput.Deselect();
        }

        private static void SetAlpha(Text t, float a)
        {
            Color c = t.color;
            c.a = a;
            t.color = c;
        }
    }
}

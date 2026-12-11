using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Головне лобі гри: верхня панель (профіль гравця та шестерня налаштувань),
    /// нижня панель із двома вкладками ("Карти" і "Бій"), сторінка бою, сторінка колоди,
    /// спливні вікна налаштувань (нікнейм, складність, гучність, "Як грати", "Вихід") та правил.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [Header("Дані")]
        [SerializeField] private GameConfig config;

        [Header("Сторінки та нижні вкладки")]
        [SerializeField] private GameObject battlePage;
        [SerializeField] private GameObject cardsPage;
        [SerializeField] private Button cardsTabButton;
        [SerializeField] private Button battleTabButton;
        [SerializeField] private GameObject cardsTabSelected;
        [SerializeField] private GameObject battleTabSelected;
        [SerializeField] private RectTransform cardsTabContent;
        [SerializeField] private RectTransform battleTabContent;
        [SerializeField] private Text cardsTabLabel;
        [SerializeField] private Text battleTabLabel;

        [Header("Сторінка «Бій»")]
        [SerializeField] private Button playButton;
        [SerializeField] private Text playHintText;
        [SerializeField] private Text difficultyLabel;

        [Header("Сторінка «Карти»")]
        [SerializeField] private DeckBuilderUI deckBuilder;

        [Header("Верхня панель")]
        [SerializeField] private Text profileNameText;
        [SerializeField] private Button settingsButton;

        [Header("Налаштування та правила")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private InputField nicknameInput;
        [SerializeField] private Button[] difficultyButtons;
        [SerializeField] private Button howToButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button settingsCloseButton;
        [SerializeField] private GameObject howToPanel;
        [SerializeField] private Button howToCloseButton;

        private static readonly string[] DifficultyNames = { "Легко", "Нормально", "Важко" };
        private static readonly Color SelectedBtn = Color.white;
        private static readonly Color UnselectedBtn = new Color(0.5f, 0.55f, 0.7f, 1f);
        private static readonly Color TabActiveText = new Color(1f, 0.87f, 0.35f, 1f);
        private static readonly Color TabIdleText = new Color(0.75f, 0.78f, 0.9f, 1f);

        private UnityEngine.Events.UnityAction[] difficultyActions;
        private int activeTab = 1; // 0 = Карти, 1 = Бій
        private CanvasGroup battleGroup;
        private CanvasGroup cardsGroup;
        private float pageFadeT = 1f;

        private void Start()
        {
            Time.timeScale = 1f;

            if (playButton != null) playButton.onClick.AddListener(OnPlay);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuit);
            if (cardsTabButton != null) cardsTabButton.onClick.AddListener(OnCardsTab);
            if (battleTabButton != null) battleTabButton.onClick.AddListener(OnBattleTab);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(CloseSettings);
            if (howToButton != null) howToButton.onClick.AddListener(OpenHowTo);
            if (howToCloseButton != null) howToCloseButton.onClick.AddListener(CloseHowTo);

            if (nicknameInput != null)
            {
                nicknameInput.characterLimit = PlayerProfile.MaxLength;
                nicknameInput.SetTextWithoutNotify(PlayerProfile.Nickname);
                nicknameInput.onValueChanged.AddListener(OnNicknameValueChanged);
                nicknameInput.onEndEdit.AddListener(OnNicknameEndEdit);
            }

            if (difficultyButtons != null)
            {
                difficultyActions = new UnityEngine.Events.UnityAction[difficultyButtons.Length];
                for (int i = 0; i < difficultyButtons.Length; i++)
                {
                    if (difficultyButtons[i] == null) continue;
                    int index = i;
                    difficultyActions[i] = () => SetDifficulty(index);
                    difficultyButtons[i].onClick.AddListener(difficultyActions[i]);
                }
            }

            if (deckBuilder != null)
            {
                deckBuilder.ValidityChanged += OnDeckValidityChanged;
                deckBuilder.Refresh();
            }

            PlayerProfile.Changed += RefreshProfile;

            if (battlePage != null) battleGroup = EnsureCanvasGroup(battlePage);
            if (cardsPage != null) cardsGroup = EnsureCanvasGroup(cardsPage);

            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (howToPanel != null) howToPanel.SetActive(false);

            RefreshProfile();
            RefreshDifficulty();
            if (deckBuilder != null) OnDeckValidityChanged(deckBuilder.IsCurrentDeckValid, deckBuilder.InvalidReason);
            SelectTab(1, false); // гра відкривається на вкладці "БІЙ"
        }

        private void OnDestroy()
        {
            if (playButton != null) playButton.onClick.RemoveListener(OnPlay);
            if (quitButton != null) quitButton.onClick.RemoveListener(OnQuit);
            if (cardsTabButton != null) cardsTabButton.onClick.RemoveListener(OnCardsTab);
            if (battleTabButton != null) battleTabButton.onClick.RemoveListener(OnBattleTab);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(OpenSettings);
            if (settingsCloseButton != null) settingsCloseButton.onClick.RemoveListener(CloseSettings);
            if (howToButton != null) howToButton.onClick.RemoveListener(OpenHowTo);
            if (howToCloseButton != null) howToCloseButton.onClick.RemoveListener(CloseHowTo);
            if (nicknameInput != null)
            {
                nicknameInput.onValueChanged.RemoveListener(OnNicknameValueChanged);
                nicknameInput.onEndEdit.RemoveListener(OnNicknameEndEdit);
            }
            if (deckBuilder != null) deckBuilder.ValidityChanged -= OnDeckValidityChanged;
            PlayerProfile.Changed -= RefreshProfile;

            if (difficultyButtons != null && difficultyActions != null)
                for (int i = 0; i < difficultyButtons.Length; i++)
                    if (difficultyButtons[i] != null && difficultyActions[i] != null)
                        difficultyButtons[i].onClick.RemoveListener(difficultyActions[i]);
        }

        private void Update()
        {
            if (pageFadeT >= 1f) return;
            pageFadeT = Mathf.Min(1f, pageFadeT + Time.unscaledDeltaTime / 0.16f);
            CanvasGroup active = activeTab == 1 ? battleGroup : cardsGroup;
            if (active != null) active.alpha = pageFadeT;
        }

        // ------------------------------------------------------------------ вкладки

        private void OnCardsTab() { SelectTab(0, true); }
        private void OnBattleTab() { SelectTab(1, true); }

        /// <summary>Перемикає активну сторінку (0 = Карти, 1 = Бій) та підсвітку вкладок.</summary>
        private void SelectTab(int index, bool playSound)
        {
            if (playSound && index != activeTab) AudioManager.Play(SfxId.Click);
            else if (playSound) AudioManager.Play(SfxId.Click);

            activeTab = index;
            bool isCards = index == 0;

            if (cardsPage != null) cardsPage.SetActive(isCards);
            if (battlePage != null) battlePage.SetActive(!isCards);
            if (cardsTabSelected != null) cardsTabSelected.SetActive(isCards);
            if (battleTabSelected != null) battleTabSelected.SetActive(!isCards);

            if (cardsTabLabel != null) cardsTabLabel.color = isCards ? TabActiveText : TabIdleText;
            if (battleTabLabel != null) battleTabLabel.color = !isCards ? TabActiveText : TabIdleText;

            if (cardsTabContent != null) cardsTabContent.anchoredPosition = new Vector2(0f, isCards ? 12f : 0f);
            if (battleTabContent != null) battleTabContent.anchoredPosition = new Vector2(0f, !isCards ? 12f : 0f);

            pageFadeT = playSound ? 0f : 1f;
            CanvasGroup active = isCards ? cardsGroup : battleGroup;
            if (active != null) active.alpha = pageFadeT;
        }

        // ------------------------------------------------------------------ профіль і нікнейм

        /// <summary>Оновлює нікнейм у верхній плашці профілю.</summary>
        private void RefreshProfile()
        {
            if (profileNameText != null) profileNameText.text = PlayerProfile.Nickname;
        }

        /// <summary>Під час введення одразу оновлює нікнейм, щойно довжина коректна (3–14) або поле очищено.</summary>
        private void OnNicknameValueChanged(string raw)
        {
            string trimmed = string.IsNullOrEmpty(raw) ? "" : raw.Trim();
            if (trimmed.Length >= PlayerProfile.MinLength || trimmed.Length == 0)
                PlayerProfile.Nickname = trimmed;
        }

        /// <summary>Після завершення редагування фіксує очищений нікнейм і синхронізує поле.</summary>
        private void OnNicknameEndEdit(string raw)
        {
            PlayerProfile.Nickname = raw;
            if (nicknameInput != null) nicknameInput.SetTextWithoutNotify(PlayerProfile.Nickname);
        }

        // ------------------------------------------------------------------ колода і бій

        /// <summary>Блокує кнопку "В БІЙ" і показує підказку, якщо колода невалідна.</summary>
        private void OnDeckValidityChanged(bool valid, string reason)
        {
            if (playButton != null) playButton.interactable = valid;
            if (playHintText != null)
            {
                playHintText.gameObject.SetActive(!valid);
                playHintText.text = valid ? "" : reason;
            }
        }

        private void OnPlay()
        {
            if (deckBuilder != null && !deckBuilder.IsCurrentDeckValid)
            {
                AudioManager.Play(SfxId.Error);
                return;
            }
            AudioManager.Play(SfxId.Click);
            GameManager.StartMatchScene();
        }

        // ------------------------------------------------------------------ складність і вікна

        /// <summary>Обрати складність (0 = Легко, 1 = Нормально, 2 = Важко).</summary>
        private void SetDifficulty(int index)
        {
            AudioManager.Play(SfxId.Click);
            MatchSettings.Difficulty = (Difficulty)index;
            RefreshDifficulty();
        }

        /// <summary>Підсвічує вибрану складність і оновлює підпис на сторінці "Бій".</summary>
        private void RefreshDifficulty()
        {
            int current = (int)MatchSettings.Difficulty;
            if (difficultyLabel != null)
                difficultyLabel.text = "Складність: " + DifficultyNames[Mathf.Clamp(current, 0, 2)];
            if (difficultyButtons == null) return;
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                if (difficultyButtons[i] == null) continue;
                Graphic g = difficultyButtons[i].targetGraphic;
                if (g != null) g.color = i == current ? SelectedBtn : UnselectedBtn;
            }
        }

        private void OpenSettings()
        {
            AudioManager.Play(SfxId.Click);
            if (nicknameInput != null) nicknameInput.SetTextWithoutNotify(PlayerProfile.Nickname);
            RefreshDifficulty();
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        private void CloseSettings()
        {
            AudioManager.Play(SfxId.Click);
            if (nicknameInput != null) PlayerProfile.Nickname = nicknameInput.text;
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }

        private void OpenHowTo()
        {
            AudioManager.Play(SfxId.Click);
            if (howToPanel != null) howToPanel.SetActive(true);
        }

        private void CloseHowTo()
        {
            AudioManager.Play(SfxId.Click);
            if (howToPanel != null) howToPanel.SetActive(false);
        }

        private void OnQuit()
        {
            AudioManager.Play(SfxId.Click);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static CanvasGroup EnsureCanvasGroup(GameObject go)
        {
            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            return cg;
        }
    }
}

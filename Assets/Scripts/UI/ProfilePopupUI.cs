using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Модальне вікно профілю гравця у головному меню:
    /// аватар, нікнейм із кнопкою-олівцем (перемикає на InputField + «ЗБЕРЕГТИ» з валідацією 3–14 символів,
    /// Enter зберігає, Escape скасовує) та блок «ARCANE STATS» 2×2 (відкрито карт, перемог, 3 зірки, серія).
    /// </summary>
    public class ProfilePopupUI : MonoBehaviour
    {
        [Header("Дані")]
        [SerializeField] private GameConfig config;

        [Header("Вікно та нікнейм")]
        [SerializeField] private GameObject rootPanel;
        [SerializeField] private GameObject viewRow;
        [SerializeField] private Text nicknameText;
        [SerializeField] private Button editButton;
        [SerializeField] private GameObject editRow;
        [SerializeField] private InputField nicknameInput;
        [SerializeField] private Button saveButton;
        [SerializeField] private Text errorText;
        [SerializeField] private Button closeButton;

        [Header("ARCANE STATS (плитки 2×2)")]
        [SerializeField] private Text cardsValueText;
        [SerializeField] private Text winsValueText;
        [SerializeField] private Text battlesSubText;
        [SerializeField] private Text threeStarValueText;
        [SerializeField] private Text streakValueText;

        private bool editing;

        /// <summary>Чи відкрите вікно профілю зараз.</summary>
        public bool IsOpen => rootPanel != null && rootPanel.activeSelf;

        /// <summary>Чи активний режим редагування нікнейму.</summary>
        public bool IsEditing => editing;

        private void Awake()
        {
            if (editButton != null) editButton.onClick.AddListener(BeginEditNickname);
            if (saveButton != null) saveButton.onClick.AddListener(SaveNickname);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (nicknameInput != null) nicknameInput.characterLimit = PlayerProfile.MaxLength;

            PlayerProfile.Changed += RefreshAll;
            PlayerStats.Changed += RefreshAll;
        }

        private void OnDestroy()
        {
            if (editButton != null) editButton.onClick.RemoveListener(BeginEditNickname);
            if (saveButton != null) saveButton.onClick.RemoveListener(SaveNickname);
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);

            PlayerProfile.Changed -= RefreshAll;
            PlayerStats.Changed -= RefreshAll;
        }

        private void Update()
        {
            if (!IsOpen) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (editing)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    SaveNickname();
                else if (kb.escapeKey.wasPressedThisFrame)
                    CancelEditNickname();
            }
            else if (kb.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        /// <summary>Відкриває вікно профілю та оновлює всі числа статистики.</summary>
        public void Open()
        {
            AudioManager.Play(SfxId.Click);
            SetEditing(false);
            RefreshAll();
            if (rootPanel != null) rootPanel.SetActive(true);
        }

        /// <summary>Закриває вікно профілю без збереження незавершеного редагування.</summary>
        public void Close()
        {
            AudioManager.Play(SfxId.Click);
            SetEditing(false);
            if (rootPanel != null) rootPanel.SetActive(false);
        }

        /// <summary>Перемикає блок нікнейму в режим редагування (олівець).</summary>
        public void BeginEditNickname()
        {
            AudioManager.Play(SfxId.Click);
            SetEditing(true);
            if (nicknameInput != null)
            {
                nicknameInput.SetTextWithoutNotify(PlayerProfile.Nickname);
                nicknameInput.Select();
                nicknameInput.ActivateInputField();
            }
            ShowError(null);
        }

        /// <summary>Перевіряє введений нікнейм (3–14 символів) і зберігає його або показує помилку.</summary>
        public void SaveNickname()
        {
            string raw = nicknameInput != null ? nicknameInput.text : "";
            string trimmed = string.IsNullOrEmpty(raw) ? "" : raw.Replace("\n", "").Replace("\r", "").Replace("\t", " ").Trim();

            if (trimmed.Length < PlayerProfile.MinLength)
            {
                AudioManager.Play(SfxId.Error);
                ShowError("Мінімум " + PlayerProfile.MinLength + " символи");
                return;
            }
            if (trimmed.Length > PlayerProfile.MaxLength)
            {
                AudioManager.Play(SfxId.Error);
                ShowError("Максимум " + PlayerProfile.MaxLength + " символів");
                return;
            }

            AudioManager.Play(SfxId.Click);
            PlayerProfile.Nickname = trimmed;
            ShowError(null);
            SetEditing(false);
            RefreshAll();
        }

        /// <summary>Скасовує редагування нікнейму й повертає текст.</summary>
        public void CancelEditNickname()
        {
            AudioManager.Play(SfxId.Click);
            ShowError(null);
            SetEditing(false);
        }

        /// <summary>Оновлює нікнейм та всі 4 плитки блоку ARCANE STATS.</summary>
        public void RefreshAll()
        {
            if (nicknameText != null) nicknameText.text = PlayerProfile.Nickname;

            int unlocked = CardUnlocks.CountUnlocked(config);
            int total = CardUnlocks.TotalCards(config);
            if (total <= 0) total = 8;

            if (cardsValueText != null) cardsValueText.text = unlocked + " / " + total;
            if (winsValueText != null) winsValueText.text = PlayerStats.Wins.ToString();
            if (battlesSubText != null) battlesSubText.text = FormatBattlesSubtext(PlayerStats.BattlesPlayed);
            if (threeStarValueText != null) threeStarValueText.text = PlayerStats.ThreeStarWins.ToString();
            if (streakValueText != null) streakValueText.text = PlayerStats.BestStreak.ToString();
        }

        private void SetEditing(bool on)
        {
            editing = on;
            if (viewRow != null) viewRow.SetActive(!on);
            if (editRow != null) editRow.SetActive(on);
            if (!on) ShowError(null);
        }

        private void ShowError(string message)
        {
            if (errorText == null) return;
            bool has = !string.IsNullOrEmpty(message);
            errorText.gameObject.SetActive(has);
            if (has) errorText.text = message;
        }

        private static string FormatBattlesSubtext(int battles)
        {
            int mod100 = battles % 100;
            int mod10 = battles % 10;
            if (mod100 != 11 && mod10 == 1) return "з " + battles + " бою";
            return "з " + battles + " боїв";
        }
    }
}

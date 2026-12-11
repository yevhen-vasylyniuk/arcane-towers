using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Будує сцену MainMenu (лобі v2): верхня панель профілю й шестерня налаштувань,
    /// нижня панель із двома вкладками ("Карти" і "Бій"), сторінки бою та колоди,
    /// вікна налаштувань (нікнейм, складність, гучність, "Як грати", "Вихід") та правил.
    /// </summary>
    public static class BuilderMenuScene
    {
        public const string ScenePath = "Assets/Scenes/MainMenu.unity";

        private const string HowToText =
            "• Енергія росте сама (макс. 10); в останню хвилину — вдвічі швидше.\n" +
            "• Карти: 4 в руці, нова з'являється після кожної зіграної. Війська розміщуй на своїй половині, закляття — будь-де.\n" +
            "• Війська самі йдуть двома дорогами й б'ються. Через річку — лише мостами, літуни летять навпростець.\n" +
            "• Перемога: знищ ворожу фортецю. За часом перемагає той, хто знищив більше веж, далі — у кого більше HP споруд.\n" +
            "• Керування: клацни по карті, потім по арені — або перетягни карту. Клавіші 1–4 вибирають карту, Esc скасовує.";

        public static void Build()
        {
            BuilderCore.EnsureFolder("Assets/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera cam = BuilderArenaScene.MakeCamera(false);
            BuilderArenaScene.MakeEventSystem();

            GameObject audioGo = new GameObject("AudioManager");
            AudioManager audio = audioGo.AddComponent<AudioManager>();
            BuilderArenaScene.WireAudio(audio, false, "music_menu", null);

            Canvas canvas = BuilderArenaScene.MakeCanvas(cam);
            Transform root = canvas.transform;
            Vector2 top = new Vector2(0.5f, 1f);
            Vector2 bottom = new Vector2(0.5f, 0f);

            // 1. Фон
            Image bg = BuilderUi.Img(root, "Background", BuilderArt.MenuBg, Color.white);
            BuilderUi.Stretch(bg.rectTransform);

            // 2. Контейнер сторінок між верхньою панеллю (152 px) та нижньою панеллю вкладок (172 px)
            RectTransform pagesRoot = BuilderUi.Rect("Pages", root);
            BuilderUi.Stretch(pagesRoot, 0, 172, 0, 152);

            // 2а. Сторінка "БІЙ"
            RectTransform battlePage = BuilderUi.Rect("BattlePage", pagesRoot);
            BuilderUi.Stretch(battlePage);

            if (BuilderArt.Logo != null)
            {
                Image logo = BuilderUi.Img(battlePage, "Logo", BuilderArt.Logo, Color.white);
                logo.preserveAspect = true;
                BuilderUi.Center(logo.rectTransform, top, new Vector2(0, -250), new Vector2(920, 380));
            }
            else
            {
                Text logo = BuilderUi.Txt(battlePage, "Logo", "ARCANE\nTOWERS", 180, BuilderUi.Gold, TextAnchor.MiddleCenter, true);
                logo.lineSpacing = 0.85f;
                BuilderUi.Center(logo.rectTransform, top, new Vector2(0, -250), new Vector2(920, 440));
                BuilderUi.AddOutline(logo, 6f);
            }

            Button play = BuilderUi.MakeButton(battlePage, "PlayButton", "В БІЙ", 84, new Vector2(660, 176));
            BuilderUi.Center((RectTransform)play.transform, bottom, new Vector2(0, 345), new Vector2(660, 176));

            Text diffLabel = BuilderUi.Txt(battlePage, "DifficultyLabel", "Складність: Нормально", 44, Color.white);
            BuilderUi.Center(diffLabel.rectTransform, bottom, new Vector2(0, 208), new Vector2(880, 62));

            Text playHint = BuilderUi.Txt(battlePage, "PlayHintText", "", 34, new Color(1f, 0.56f, 0.46f), TextAnchor.MiddleCenter, true);
            BuilderUi.Center(playHint.rectTransform, bottom, new Vector2(0, 122), new Vector2(920, 82));
            playHint.gameObject.SetActive(false);

            // 2б. Сторінка "КАРТИ" (повноекранний редактор колоди з автозбереженням)
            DeckCardToggle togglePrefab = BuilderPrefabs.BuildTogglePrefab();
            RectTransform cardsPage = BuilderUi.Rect("CardsPage", pagesRoot);
            BuilderUi.Stretch(cardsPage);

            Image cardsDim = BuilderUi.Img(cardsPage, "Backdrop", BuilderArt.WhiteSquare, new Color(0.03f, 0.02f, 0.08f, 0.58f));
            BuilderUi.Stretch(cardsDim.rectTransform);

            Image deckPanel = BuilderUi.Img(cardsPage, "DeckPanel", BuilderArt.Panel, Color.white, true, true);
            deckPanel.pixelsPerUnitMultiplier = 1.4f;
            BuilderUi.Stretch(deckPanel.rectTransform, 24, 54, 24, 34);

            Text deckTitle = BuilderUi.Txt(deckPanel.transform, "Title", "КОЛОДА (6 ІЗ 8)", 62, BuilderUi.Gold);
            BuilderUi.Center(deckTitle.rectTransform, top, new Vector2(0, -82), new Vector2(900, 86));

            Text deckStatus = BuilderUi.Txt(deckPanel.transform, "StatusText", "", 34, Color.white, TextAnchor.MiddleCenter, true, false);
            deckStatus.resizeTextMinSize = 20;
            BuilderUi.Center(deckStatus.rectTransform, top, new Vector2(0, -190), new Vector2(930, 112));

            RectTransform grid = BuilderUi.Rect("Grid", deckPanel.transform);
            BuilderUi.Center(grid, top, new Vector2(0, -724), new Vector2(960, 844));
            GridLayoutGroup glg = grid.gameObject.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(228, 408);
            glg.spacing = new Vector2(16, 28);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 4;
            glg.childAlignment = TextAnchor.UpperCenter;

            Text deckNote = BuilderUi.Txt(deckPanel.transform, "AutoSaveNote",
                "Обери 6 карт (мінімум 4 війська і 1 закляття).\nЗміни зберігаються автоматично.",
                32, new Color(0.84f, 0.87f, 0.98f), TextAnchor.MiddleCenter, true, false);
            deckNote.fontStyle = FontStyle.Normal;
            BuilderUi.Center(deckNote.rectTransform, bottom, new Vector2(0, 134), new Vector2(900, 108));

            DeckBuilderUI deckBuilder = cardsPage.gameObject.AddComponent<DeckBuilderUI>();
            BuilderCore.SetRef(deckBuilder, "config", BuilderData.Config);
            BuilderCore.SetRef(deckBuilder, "gridRoot", grid);
            BuilderCore.SetRef(deckBuilder, "cardTogglePrefab", togglePrefab);
            BuilderCore.SetRef(deckBuilder, "statusText", deckStatus);
            BuilderCore.SetRef(deckBuilder, "confirmButton", null);
            cardsPage.gameObject.SetActive(false);

            // 3. Верхня панель (обидві вкладки): зліва профіль гравця, справа шестерня налаштувань
            RectTransform topBar = BuilderUi.Rect("TopBar", root);
            topBar.anchorMin = new Vector2(0, 1);
            topBar.anchorMax = new Vector2(1, 1);
            topBar.pivot = new Vector2(0.5f, 1);
            topBar.anchoredPosition = Vector2.zero;
            topBar.sizeDelta = new Vector2(0, 152);

            Image profilePlate = BuilderUi.Img(topBar, "ProfilePlate", BuilderArt.Panel, Color.white, true);
            profilePlate.pixelsPerUnitMultiplier = 2.4f;
            BuilderUi.At(profilePlate.rectTransform, new Vector2(0, 1), new Vector2(24, -18), new Vector2(580, 118));

            RectTransform avatarBox = BuilderUi.Rect("Avatar", profilePlate.transform);
            BuilderUi.At(avatarBox, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(92, 92));
            Image avatarImg = BuilderUi.Img(avatarBox, "AvatarImage", BuilderArt.AvatarDefault, Color.white);
            BuilderUi.Stretch(avatarImg.rectTransform, 6, 6, 6, 6);
            Image avatarFrame = BuilderUi.Img(avatarBox, "AvatarFrame", BuilderArt.AvatarFrame, Color.white);
            BuilderUi.Stretch(avatarFrame.rectTransform);

            Text profileName = BuilderUi.Txt(profilePlate.transform, "ProfileNameText", PlayerProfile.DefaultNickname, 44, Color.white, TextAnchor.MiddleLeft, true);
            profileName.resizeTextMinSize = 24;
            BuilderUi.Stretch(profileName.rectTransform, 124, 16, 26, 16);

            Image gearBg = BuilderUi.Img(topBar, "SettingsButton", BuilderArt.Panel, Color.white, true, true);
            gearBg.pixelsPerUnitMultiplier = 2.4f;
            BuilderUi.At(gearBg.rectTransform, new Vector2(1, 1), new Vector2(-24, -18), new Vector2(118, 118));
            Image gearIcon = BuilderUi.Img(gearBg.transform, "Icon", BuilderArt.Gear, BuilderUi.Gold);
            BuilderUi.Stretch(gearIcon.rectTransform, 22, 22, 22, 22);
            Button settingsBtn = gearBg.gameObject.AddComponent<Button>();
            settingsBtn.targetGraphic = gearBg;
            DisableNav(settingsBtn);

            // 4. Нижня панель вкладок (~172 px): ліворуч "КАРТИ", праворуч "БІЙ"
            Image tabBar = BuilderUi.Img(root, "TabBar", BuilderArt.TabBar, Color.white, true, true);
            RectTransform tabBarRt = tabBar.rectTransform;
            tabBarRt.anchorMin = new Vector2(0, 0);
            tabBarRt.anchorMax = new Vector2(1, 0);
            tabBarRt.pivot = new Vector2(0.5f, 0);
            tabBarRt.anchoredPosition = Vector2.zero;
            tabBarRt.sizeDelta = new Vector2(0, 172);

            GameObject cardsSel, battleSel;
            RectTransform cardsContent, battleContent;
            Text cardsLbl, battleLbl;
            Button cardsTab = MakeTabButton(tabBarRt, "TabCardsButton", "КАРТИ", BuilderArt.IconCards, -266f,
                out cardsSel, out cardsContent, out cardsLbl);
            Button battleTab = MakeTabButton(tabBarRt, "TabBattleButton", "БІЙ", BuilderArt.IconBattle, 266f,
                out battleSel, out battleContent, out battleLbl);

            // 5. Панель налаштувань (попап): нікнейм, складність, гучність, "Як грати", "Вихід з гри", "Готово"
            Image setRoot = BuilderUi.Img(root, "SettingsPanel", null, new Color(0.02f, 0.01f, 0.06f, 0.86f), false, true);
            BuilderUi.Stretch(setRoot.rectTransform);
            Image sp = BuilderUi.Img(setRoot.transform, "Panel", BuilderArt.Panel, Color.white, true, true);
            sp.pixelsPerUnitMultiplier = 1.2f;
            BuilderUi.Center(sp.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 1460));

            Text sTitle = BuilderUi.Txt(sp.transform, "Title", "НАЛАШТУВАННЯ", 68, BuilderUi.Gold);
            BuilderUi.Center(sTitle.rectTransform, top, new Vector2(0, -88), new Vector2(820, 92));

            // Нікнейм
            Text sNick = BuilderUi.Txt(sp.transform, "NicknameTitle", "Нікнейм", 44, Color.white);
            BuilderUi.Center(sNick.rectTransform, top, new Vector2(0, -196), new Vector2(800, 58));
            InputField nickInput = MakeInputField(sp.transform, "NicknameInput", "Введи нікнейм (3–14 символів)", new Vector2(780, 96));
            BuilderUi.Center((RectTransform)nickInput.transform, top, new Vector2(0, -282), new Vector2(780, 96));

            // Складність
            Text sDiff = BuilderUi.Txt(sp.transform, "DifficultyTitle", "Складність", 44, Color.white);
            BuilderUi.Center(sDiff.rectTransform, top, new Vector2(0, -406), new Vector2(800, 58));
            string[] names = { "Легко", "Нормально", "Важко" };
            List<Object> diffButtons = new List<Object>();
            for (int i = 0; i < 3; i++)
            {
                Button b = BuilderUi.MakeButton(sp.transform, "Difficulty" + names[i], names[i], 34, new Vector2(276, 98));
                BuilderUi.Center((RectTransform)b.transform, top, new Vector2((i - 1) * 284, -496), new Vector2(276, 98));
                diffButtons.Add(b);
            }

            // Гучність
            Text sVol = BuilderUi.Txt(sp.transform, "VolumeTitle", "Гучність", 44, Color.white);
            BuilderUi.Center(sVol.rectTransform, top, new Vector2(0, -622), new Vector2(800, 58));
            Slider musicSlider, sfxSlider;
            Text musicValue, sfxValue;
            BuilderUi.MakeVolumeRow(sp.transform, "Music", "Музика", -710, 390, out musicSlider, out musicValue);
            BuilderUi.MakeVolumeRow(sp.transform, "Sfx", "Ефекти", -800, 390, out sfxSlider, out sfxValue);
            VolumeSettingsUI volumeUi = setRoot.gameObject.AddComponent<VolumeSettingsUI>();
            BuilderCore.SetRef(volumeUi, "musicSlider", musicSlider);
            BuilderCore.SetRef(volumeUi, "sfxSlider", sfxSlider);
            BuilderCore.SetRef(volumeUi, "musicValueText", musicValue);
            BuilderCore.SetRef(volumeUi, "sfxValueText", sfxValue);

            // Кнопки "Як грати" і "Вихід з гри" всередині налаштувань
            Button howToBtn = BuilderUi.MakeButton(sp.transform, "HowToButton", "ЯК ГРАТИ", 48, new Vector2(680, 106));
            BuilderUi.Center((RectTransform)howToBtn.transform, top, new Vector2(0, -952), new Vector2(680, 106));

            Button quitBtn = BuilderUi.MakeButton(sp.transform, "QuitButton", "ВИХІД З ГРИ", 48, new Vector2(680, 106));
            BuilderUi.Center((RectTransform)quitBtn.transform, top, new Vector2(0, -1082), new Vector2(680, 106));
            Image quitImg = quitBtn.GetComponent<Image>();
            if (quitImg != null) quitImg.color = new Color(1f, 0.72f, 0.72f, 1f);

            // Кнопка "Готово"
            Button setClose = BuilderUi.MakeButton(sp.transform, "SettingsCloseButton", "ГОТОВО", 54, new Vector2(460, 114));
            BuilderUi.Center((RectTransform)setClose.transform, bottom, new Vector2(0, 118), new Vector2(460, 114));
            setRoot.gameObject.SetActive(false);

            // 6. Панель "Як грати" (поверх налаштувань)
            Image howRoot = BuilderUi.Img(root, "HowToPanel", null, new Color(0.02f, 0.01f, 0.06f, 0.86f), false, true);
            BuilderUi.Stretch(howRoot.rectTransform);
            Image hp = BuilderUi.Img(howRoot.transform, "Panel", BuilderArt.Panel, Color.white, true, true);
            hp.pixelsPerUnitMultiplier = 1.2f;
            BuilderUi.Center(hp.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 1040));
            Text hTitle = BuilderUi.Txt(hp.transform, "Title", "ЯК ГРАТИ", 72, BuilderUi.Gold);
            BuilderUi.Center(hTitle.rectTransform, top, new Vector2(0, -100), new Vector2(800, 96));
            Text hText = BuilderUi.Txt(hp.transform, "Text", HowToText, 38, new Color(0.92f, 0.94f, 1f), TextAnchor.UpperLeft, true, false);
            BuilderUi.Center(hText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -12), new Vector2(820, 640));
            hText.fontStyle = FontStyle.Normal;
            Button howClose = BuilderUi.MakeButton(hp.transform, "HowToCloseButton", "ЗАКРИТИ", 52, new Vector2(420, 116));
            BuilderUi.Center((RectTransform)howClose.transform, bottom, new Vector2(0, 108), new Vector2(420, 116));
            howRoot.gameObject.SetActive(false);

            // 7. Прив'язка MainMenu
            GameObject menuGo = new GameObject("MainMenu");
            MainMenu menu = menuGo.AddComponent<MainMenu>();
            BuilderCore.SetRef(menu, "config", BuilderData.Config);
            BuilderCore.SetRef(menu, "battlePage", battlePage.gameObject);
            BuilderCore.SetRef(menu, "cardsPage", cardsPage.gameObject);
            BuilderCore.SetRef(menu, "cardsTabButton", cardsTab);
            BuilderCore.SetRef(menu, "battleTabButton", battleTab);
            BuilderCore.SetRef(menu, "cardsTabSelected", cardsSel);
            BuilderCore.SetRef(menu, "battleTabSelected", battleSel);
            BuilderCore.SetRef(menu, "cardsTabContent", cardsContent);
            BuilderCore.SetRef(menu, "battleTabContent", battleContent);
            BuilderCore.SetRef(menu, "cardsTabLabel", cardsLbl);
            BuilderCore.SetRef(menu, "battleTabLabel", battleLbl);
            BuilderCore.SetRef(menu, "playButton", play);
            BuilderCore.SetRef(menu, "playHintText", playHint);
            BuilderCore.SetRef(menu, "difficultyLabel", diffLabel);
            BuilderCore.SetRef(menu, "deckBuilder", deckBuilder);
            BuilderCore.SetRef(menu, "profileNameText", profileName);
            BuilderCore.SetRef(menu, "settingsButton", settingsBtn);
            BuilderCore.SetRef(menu, "settingsPanel", setRoot.gameObject);
            BuilderCore.SetRef(menu, "nicknameInput", nickInput);
            BuilderCore.SetRefArray(menu, "difficultyButtons", diffButtons);
            BuilderCore.SetRef(menu, "howToButton", howToBtn);
            BuilderCore.SetRef(menu, "quitButton", quitBtn);
            BuilderCore.SetRef(menu, "settingsCloseButton", setClose);
            BuilderCore.SetRef(menu, "howToPanel", howRoot.gameObject);
            BuilderCore.SetRef(menu, "howToCloseButton", howClose);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Створює одну кнопку нижньої панелі вкладок (підсвітка, іконка, підпис).</summary>
        private static Button MakeTabButton(Transform parent, string name, string label, Sprite iconSprite, float offsetX,
            out GameObject selectedPlate, out RectTransform content, out Text labelText)
        {
            Image hit = BuilderUi.Img(parent, name, BuilderArt.WhiteSquare, new Color(1, 1, 1, 0), false, true);
            BuilderUi.Center(hit.rectTransform, new Vector2(0.5f, 0f), new Vector2(offsetX, 82), new Vector2(516, 156));
            Button btn = hit.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            DisableNav(btn);

            Image sel = BuilderUi.Img(hit.transform, "SelectedPlate", BuilderArt.TabSelected, Color.white, true);
            BuilderUi.Stretch(sel.rectTransform, 10, 6, 10, -14);
            selectedPlate = sel.gameObject;

            content = BuilderUi.Rect("Content", hit.transform);
            BuilderUi.Stretch(content);

            Image icon = BuilderUi.Img(content, "Icon", iconSprite, Color.white);
            icon.preserveAspect = true;
            BuilderUi.Center(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 22), new Vector2(82, 82));

            labelText = BuilderUi.Txt(content, "Label", label, 36, Color.white);
            BuilderUi.Center(labelText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(420, 48));

            return btn;
        }

        /// <summary>Створює поле введення тексту (legacy InputField) на спрайті ui_input_field.</summary>
        private static InputField MakeInputField(Transform parent, string name, string placeholderStr, Vector2 size)
        {
            Image bg = BuilderUi.Img(parent, name, BuilderArt.InputField, Color.white, true, true);
            bg.rectTransform.sizeDelta = size;

            Text placeholder = BuilderUi.Txt(bg.transform, "Placeholder", placeholderStr, 36, new Color(0.55f, 0.58f, 0.72f, 0.85f), TextAnchor.MiddleLeft, false, false);
            placeholder.fontStyle = FontStyle.Italic;
            placeholder.horizontalOverflow = HorizontalWrapMode.Overflow;
            placeholder.verticalOverflow = VerticalWrapMode.Truncate;
            BuilderUi.Stretch(placeholder.rectTransform, 32, 12, 32, 12);

            Text text = BuilderUi.Txt(bg.transform, "Text", "", 42, Color.white, TextAnchor.MiddleLeft, false, false);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            BuilderUi.Stretch(text.rectTransform, 32, 12, 32, 12);

            InputField input = bg.gameObject.AddComponent<InputField>();
            input.targetGraphic = bg;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.characterLimit = PlayerProfile.MaxLength;
            input.lineType = InputField.LineType.SingleLine;
            input.contentType = InputField.ContentType.Standard;
            input.caretColor = BuilderUi.Gold;
            input.selectionColor = new Color(0.3f, 0.65f, 1f, 0.45f);
            DisableNav(input);
            return input;
        }

        private static void DisableNav(Selectable s)
        {
            Navigation nav = s.navigation;
            nav.mode = Navigation.Mode.None;
            s.navigation = nav;
        }
    }
}

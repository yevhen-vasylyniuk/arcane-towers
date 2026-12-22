using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArcaneTowers.EditorTools
{
    /// <summary>Будує сцену Arena: камера, фон, споруди, менеджери, помічники вводу та HUD.</summary>
    public static class BuilderArenaScene
    {
        public const string ScenePath = "Assets/Scenes/Arena.unity";
        private const string PostProcessProfilePath = "Assets/Settings/ArcanePostProcessProfile.asset";
        private static readonly string[] SfxNames =
        {
            "click", "error", "card_play", "spawn", "melee_hit", "arrow", "tower_shot", "fire_shot", "explosion",
            "heal", "freeze", "unit_death", "tower_destroyed", "victory", "defeat", "draw", "last_minute", "countdown",
            "metal_hit", "stone_hit"
        };

        // ------------------------------------------------------------------ спільні допоміжні

        /// <summary>Створює камеру 9:16 (ортографічна, розмір 9.6).</summary>
        public static Camera MakeCamera(bool withShake)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.position = new Vector3(0, 0, -10);
            Camera cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9.6f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            go.AddComponent<AudioListener>();
            go.AddComponent<AspectEnforcer>();
            if (withShake) go.AddComponent<CameraShake>();
            AddPostProcessing(cam);
            return cam;
        }

        /// <summary>
        /// Вмикає постобробку URP на камері та додає глобальний Volume (Bloom, Color Adjustments, Vignette).
        /// Профіль створюється/оновлюється в Assets/Settings з коду.
        /// </summary>
        private static void AddPostProcessing(Camera cam)
        {
            UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            VolumeProfile profile = EnsurePostProcessProfile();
            GameObject volGo = new GameObject("GlobalVolume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
        }

        /// <summary>Створює або оновлює URP VolumeProfile у Assets/Settings (Bloom, контраст/насиченість, віньєтка).</summary>
        private static VolumeProfile EnsurePostProcessProfile()
        {
            BuilderCore.EnsureFolder("Assets/Settings");
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProcessProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProcessProfilePath);
            }

            Bloom bloom = GetOrAddOverride<Bloom>(profile);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.8f);
            bloom.scatter.Override(0.6f);

            ColorAdjustments color = GetOrAddOverride<ColorAdjustments>(profile);
            color.contrast.Override(15f);
            color.saturation.Override(10f);

            Vignette vignette = GetOrAddOverride<Vignette>(profile);
            vignette.color.Override(new Color(0.03f, 0.04f, 0.08f, 1f));
            vignette.intensity.Override(0.25f);
            vignette.smoothness.Override(0.35f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static T GetOrAddOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T existing)) return existing;
            T comp = profile.Add<T>(true);
            AssetDatabase.AddObjectToAsset(comp, profile);
            return comp;
        }

        public static void MakeEventSystem()
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            InputSystemUIInputModule module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        /// <summary>Canvas Screen Space - Camera 1080x1920, plane distance 5, sorting order 20000.</summary>
        public static Canvas MakeCanvas(Camera cam)
        {
            GameObject go = new GameObject("Canvas", typeof(RectTransform));
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            canvas.sortingOrder = 20000;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>Заповнює AudioManager: звукові ефекти (з Assets/Audio) і музику.</summary>
        public static void WireAudio(AudioManager am, bool allSfx, string music, string musicIntense)
        {
            SerializedObject so = new SerializedObject(am);
            SerializedProperty sfx = so.FindProperty("sfx");
            if (sfx == null) { BuilderCore.Error("AudioManager.sfx не знайдено"); return; }
            List<int> ids = new List<int>();
            for (int i = 0; i < SfxNames.Length; i++) if (allSfx || i == 0) ids.Add(i);
            sfx.arraySize = ids.Count;
            for (int k = 0; k < ids.Count; k++)
            {
                int i = ids[k];
                SerializedProperty e = sfx.GetArrayElementAtIndex(k);
                e.FindPropertyRelative("id").enumValueIndex = i;
                e.FindPropertyRelative("volume").floatValue = 1f;
                List<AudioClip> clips = new List<AudioClip>();
                AudioClip main = BuilderCore.LoadAudio("sfx_" + SfxNames[i]);
                if (main != null) clips.Add(main);
                for (int v = 1; v <= 5; v++)
                {
                    AudioClip variant = BuilderCore.LoadAudio("sfx_" + SfxNames[i] + "_" + v);
                    if (variant != null) clips.Add(variant);
                }
                if (clips.Count == 0) Debug.LogWarning("[Builder] Немає звуку sfx_" + SfxNames[i]);
                SerializedProperty arr = e.FindPropertyRelative("clips");
                arr.arraySize = clips.Count;
                for (int c = 0; c < clips.Count; c++) arr.GetArrayElementAtIndex(c).objectReferenceValue = clips[c];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!string.IsNullOrEmpty(music)) BuilderCore.SetRef(am, "music", BuilderCore.LoadAudio(music));
            if (!string.IsNullOrEmpty(musicIntense)) BuilderCore.SetRef(am, "musicIntense", BuilderCore.LoadAudio(musicIntense));
        }

        // ------------------------------------------------------------------ споруди

        private static Tower MakeTower(Transform parent, string name, BuildingData data, Team team, bool fortress, Lane lane, Vector2 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y, 0);
            Tower tower = go.AddComponent<Tower>();

            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(go.transform, false);
            SpriteRenderer body = bodyGo.AddComponent<SpriteRenderer>();
            body.sprite = team == Team.Player ? data.spritePlayer : data.spriteEnemy;

            GameObject muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(go.transform, false);
            // Висоту дула виставляє Tower.Awake за BuildingData.muzzleFraction (кристал нагорі спрайта).

            // Сяйво заряду й спалах пострілу — діти дула; розмір і колір задає Tower.
            SpriteRenderer glow = MakeMuzzleSprite(muzzle.transform, "ChargeGlow", BuilderArt.SoftGlow);
            SpriteRenderer flash = MakeMuzzleSprite(muzzle.transform, "ShotFlash", BuilderArt.CrystalFlash);

            // Смужка HP з числом: для ворожих споруд — над будівлею, для споруд гравця — під будівлею.
            float barY = team == Team.Enemy
                ? (fortress ? 2.08f : 1.78f)
                : (fortress ? -1.0f : -0.78f);
            BuilderPrefabs.MakeWorldBar(go.transform, new Vector2(fortress ? 210 : 172, 36), true, false, new Vector3(0, barY, 0));

            BuilderCore.SetRef(tower, "data", data);
            BuilderCore.SetEnum(tower, "team", (int)team);
            BuilderCore.SetBool(tower, "isFortress", fortress);
            BuilderCore.SetEnum(tower, "lane", (int)lane);
            BuilderCore.SetRef(tower, "body", body);
            BuilderCore.SetRef(tower, "muzzle", muzzle.transform);
            BuilderCore.SetRef(tower, "projectilePrefab", null);
            BuilderCore.SetRef(tower, "chargeGlow", glow);
            BuilderCore.SetRef(tower, "flashRenderer", flash);
            return tower;
        }

        /// <summary>Колба енергії 948×80 (розміри як у Tools/art/make_energy_bar.py). Анімацію веде EnergyBar.</summary>
        private static EnergyBar MakeEnergyBar(RectTransform parent)
        {
            Vector2 left = new Vector2(0f, 0.5f), mid = new Vector2(0.5f, 0.5f);
            const float start = 78f, length = 852f, hidden = 44f, height = 42f, period = 320f;
            RectTransform root = BuilderUi.Rect("EnergyBar", parent);
            BuilderUi.At(root, Vector2.zero, new Vector2(118, -2), new Vector2(948, 80));
            EnergyBar bar = root.gameObject.AddComponent<EnergyBar>();
            BuilderUi.Stretch(BuilderUi.Img(root, "Back", BuilderArt.EnergyBack, Color.white).rectTransform);

            // Рідина починається під гніздом кристала, тому ліворуч немає щілини.
            RectTransform liquid = BuilderUi.Rect("Liquid", root);
            LeftStrip(liquid, hidden, start - hidden + length * 0.5f, height);
            liquid.gameObject.AddComponent<RectMask2D>();
            BuilderUi.Stretch(BuilderUi.Img(liquid, "Body", BuilderArt.EnergyLiquid, Color.white).rectTransform);
            List<Object> flows = new List<Object>();
            for (int i = 0; i < 2; i++)
            {
                RectTransform flow = BuilderUi.Rect("Flow" + (i + 1), liquid);
                LeftStrip(flow, 0f, period * 4f, height);
                for (int k = 0; k < 4; k++)
                {
                    Image part = BuilderUi.Img(flow, "Part" + (k + 1), BuilderArt.EnergyFlow, new Color(1f, 1f, 1f, i == 0 ? 0.42f : 0.26f));
                    LeftStrip(part.rectTransform, period * k, period, height);
                    if (i == 1) part.rectTransform.localScale = new Vector3(1f, -1f, 1f);   // другий шар — той самий малюнок догори дном
                }
                flows.Add(flow);
            }
            List<Object> bubbles = new List<Object>();
            for (int i = 0; i < 12; i++)
            {
                Image bubble = BuilderUi.Img(liquid, "Bubble" + (i + 1), BuilderArt.EnergyBubble, new Color(1f, 1f, 1f, 0.85f));
                BuilderUi.Center(bubble.rectTransform, left, Vector2.zero, new Vector2(15, 15));
                bubbles.Add(bubble.rectTransform);
            }
            Image unfinished = BuilderUi.Img(liquid, "Unfinished", BuilderArt.WhiteSquare, new Color(0.13f, 0.02f, 0.25f, 0.5f));
            LeftStrip(unfinished.rectTransform, 0f, 0f, height);
            Image shine = BuilderUi.Img(liquid, "Shine", BuilderArt.EnergyGlow, new Color(1f, 0.92f, 1f, 0.8f));
            BuilderUi.Center(shine.rectTransform, left, Vector2.zero, new Vector2(170, 130));

            Image spent = BuilderUi.Img(root, "Spent", BuilderArt.WhiteSquare, new Color(1f, 0.82f, 1f, 0f));
            LeftStrip(spent.rectTransform, start, 0f, height);
            Image front = BuilderUi.Img(root, "Front", BuilderArt.EnergyFront, Color.white);
            LeftStrip(front.rectTransform, start, 16f, height);
            Image flash = BuilderUi.Img(root, "Flash", BuilderArt.WhiteSquare, new Color(1f, 0.9f, 1f, 0f));
            LeftStrip(flash.rectTransform, start, 0f, height);
            BuilderUi.Stretch(BuilderUi.Img(root, "Frame", BuilderArt.EnergyFrame, Color.white).rectTransform);

            Image glow = BuilderUi.Img(root, "GemGlow", BuilderArt.EnergyGlow, new Color(0.85f, 0.45f, 1f, 0.35f));
            BuilderUi.Center(glow.rectTransform, left, new Vector2(40, 0), new Vector2(150, 150));
            Image gem = BuilderUi.Img(root, "Gem", BuilderArt.EnergyGem, Color.white);
            BuilderUi.Center(gem.rectTransform, left, new Vector2(40, 0), new Vector2(64, 66));
            Text label = BuilderUi.Txt(gem.transform, "EnergyText", "5", 42, Color.white);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            BuilderUi.Stretch(label.rectTransform, 0, 2, 0, 0);

            BuilderCore.SetRef(bar, "liquid", liquid);
            BuilderCore.SetRef(bar, "front", front.rectTransform);
            BuilderCore.SetRefArray(bar, "flows", flows);
            BuilderCore.SetRefArray(bar, "bubbles", bubbles);
            BuilderCore.SetRef(bar, "unfinished", unfinished.rectTransform);
            BuilderCore.SetRef(bar, "spent", spent);
            BuilderCore.SetRef(bar, "flash", flash);
            BuilderCore.SetRef(bar, "shine", shine.rectTransform);
            BuilderCore.SetRef(bar, "gem", gem.rectTransform);
            BuilderCore.SetRef(bar, "gemGlow", glow);
            BuilderCore.SetRef(bar, "label", label);
            BuilderCore.SetFloat(bar, "startX", start);
            BuilderCore.SetFloat(bar, "length", length);
            BuilderCore.SetFloat(bar, "flowPeriod", period);
            return bar;
        }

        /// <summary>Смуга, що росте праворуч від лівого краю; по висоті — посередині.</summary>
        private static void LeftStrip(RectTransform rt, float x, float width, float height)
        {
            BuilderUi.Center(rt, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, height));
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
        }

        /// <summary>Екран кінця бою: табличка, зірки, фортеці з рахунком, нова карта, кнопки. Анімацію веде ResultScreen.</summary>
        private static ResultScreen MakeResultScreen(Transform parent, out Button restart, out Button menu)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            Image dim = BuilderUi.Img(parent, "ResultPanel", null, new Color(0.02f, 0.02f, 0.06f, 0.87f), false, true);
            BuilderUi.Stretch(dim.rectTransform);
            RectTransform root = dim.rectTransform;
            ResultScreen screen = dim.gameObject.AddComponent<ResultScreen>();
            BuilderCore.SetRef(screen, "group", dim.gameObject.AddComponent<CanvasGroup>());

            Image rays = BuilderUi.Img(root, "Rays", BuilderArt.ResultRays, Color.white);
            BuilderUi.Center(rays.rectTransform, mid, new Vector2(0, 430), new Vector2(1900, 1900));
            RectTransform sparkRoot = BuilderUi.Rect("Sparks", root);
            BuilderUi.Stretch(sparkRoot);

            // Зірки: темне місце завжди видно, золота влітає в нього.
            List<Object> starIcons = new List<Object>();
            Vector2[] starPos = { new Vector2(-250, 640), new Vector2(0, 700), new Vector2(250, 640) };
            float[] starSize = { 220f, 280f, 220f };
            float[] starTilt = { 12f, 0f, -12f };
            for (int i = 0; i < 3; i++)
            {
                Image slot = BuilderUi.Img(root, "ResultStarSlot" + (i + 1), BuilderArt.StarOff, new Color(0.5f, 0.54f, 0.66f, 0.9f));
                slot.preserveAspect = true;
                BuilderUi.Center(slot.rectTransform, mid, starPos[i], new Vector2(starSize[i], starSize[i]));
                slot.rectTransform.localRotation = Quaternion.Euler(0, 0, starTilt[i]);
                Image star = BuilderUi.Img(slot.transform, "ResultStar" + (i + 1), BuilderArt.StarOn, Color.white);
                star.preserveAspect = true;
                BuilderUi.Stretch(star.rectTransform);
                starIcons.Add(star);
            }

            Image plate = BuilderUi.Img(root, "Plate", BuilderArt.ResultPlate, Color.white);
            BuilderUi.Center(plate.rectTransform, mid, new Vector2(0, 420), new Vector2(1032, 276));
            Image title = BuilderUi.Img(plate.transform, "ResultTitle", BuilderArt.ResultTitles[0], Color.white);
            title.preserveAspect = true;
            BuilderUi.Center(title.rectTransform, mid, new Vector2(0, -8), new Vector2(790, 190));

            // Фортеці обох сторін і рахунок знищених веж між ними.
            RectTransform battle = BuilderUi.Rect("BattleRow", root);
            BuilderUi.Center(battle, mid, new Vector2(0, 70), new Vector2(1080, 420));
            Text playerName, enemyName;
            Image playerFortress = MakeResultSide(battle, "Player", -330, BuilderArt.FortressBlue, new Color(0.45f, 0.82f, 1f), out playerName);
            Image enemyFortress = MakeResultSide(battle, "Enemy", 330, BuilderArt.FortressRed, new Color(1f, 0.5f, 0.42f), out enemyName);
            enemyName.text = "Ворог";
            Text score = BuilderUi.Txt(battle, "Score", "1 : 0", 130, Color.white);
            score.horizontalOverflow = HorizontalWrapMode.Overflow;
            BuilderUi.Center(score.rectTransform, mid, new Vector2(0, 40), new Vector2(320, 170));

            // Нова карта: справжня картка зі сяйвом.
            RectTransform cardRow = BuilderUi.Rect("NewCard", root);
            BuilderUi.Center(cardRow, mid, new Vector2(0, -400), new Vector2(900, 480));
            Image cardGlow = BuilderUi.Img(cardRow, "Glow", BuilderArt.ResultRays, new Color(0.72f, 0.42f, 1f, 0.95f));
            BuilderUi.Center(cardGlow.rectTransform, mid, new Vector2(0, -10), new Vector2(760, 760));
            Text cardCaption = BuilderUi.Txt(cardRow, "Caption", "НОВА КАРТА!", 60, BuilderUi.Gold);
            BuilderUi.Center(cardCaption.rectTransform, mid, new Vector2(0, 200), new Vector2(900, 80));
            Image cardIcon = BuilderUi.Img(cardRow, "Icon", null, Color.white);
            BuilderUi.Center(cardIcon.rectTransform, mid, new Vector2(0, 0), new Vector2(270, 270));
            Image cardFrame = BuilderUi.Img(cardRow, "Frame", BuilderArt.Border, new Color(0.95f, 0.74f, 0.34f), true);
            cardFrame.pixelsPerUnitMultiplier = 1.4f;
            BuilderUi.Center(cardFrame.rectTransform, mid, new Vector2(0, 0), new Vector2(286, 286));
            Text cardName = BuilderUi.Txt(cardRow, "Name", "Кістяки", 52, Color.white, TextAnchor.MiddleCenter, true);
            BuilderUi.Center(cardName.rectTransform, mid, new Vector2(0, -190), new Vector2(900, 76));

            RectTransform buttons = BuilderUi.Rect("Buttons", root);
            BuilderUi.Center(buttons, mid, new Vector2(0, -780), new Vector2(1000, 140));
            restart = BuilderUi.MakeButton(buttons, "RestartButton", "ЩЕ РАЗ", 60, new Vector2(440, 132));
            BuilderUi.Center((RectTransform)restart.transform, mid, new Vector2(-240, 0), new Vector2(440, 132));
            menu = BuilderUi.MakeButton(buttons, "MenuButton", "МЕНЮ", 60, new Vector2(440, 132));
            BuilderUi.Center((RectTransform)menu.transform, mid, new Vector2(240, 0), new Vector2(440, 132));

            BuilderCore.SetRef(screen, "rays", rays);
            BuilderCore.SetRef(screen, "plate", plate.rectTransform);
            BuilderCore.SetRef(screen, "title", title);
            BuilderCore.SetRefArray(screen, "titleSprites", BuilderArt.ResultTitles);
            BuilderCore.SetRefArray(screen, "stars", starIcons);
            BuilderCore.SetRef(screen, "battleRow", battle.gameObject.AddComponent<CanvasGroup>());
            BuilderCore.SetRef(screen, "playerSide", (RectTransform)playerFortress.transform.parent);
            BuilderCore.SetRef(screen, "enemySide", (RectTransform)enemyFortress.transform.parent);
            BuilderCore.SetRef(screen, "playerFortress", playerFortress);
            BuilderCore.SetRef(screen, "enemyFortress", enemyFortress);
            BuilderCore.SetRefArray(screen, "fortressSprites", new Object[]
                { BuilderArt.FortressBlue, BuilderArt.FortressRuinsBlue, BuilderArt.FortressRed, BuilderArt.FortressRuinsRed });
            BuilderCore.SetRef(screen, "playerName", playerName);
            BuilderCore.SetRef(screen, "score", score);
            BuilderCore.SetRef(screen, "cardRow", cardRow);
            BuilderCore.SetRef(screen, "cardIcon", cardIcon);
            BuilderCore.SetRef(screen, "cardGlow", cardGlow);
            BuilderCore.SetRef(screen, "cardCaption", cardCaption);
            BuilderCore.SetRef(screen, "cardName", cardName);
            BuilderCore.SetRef(screen, "buttons", buttons.gameObject.AddComponent<CanvasGroup>());
            BuilderCore.SetRef(screen, "sparkRoot", sparkRoot);
            BuilderCore.SetRef(screen, "sparkSprite", BuilderArt.HpGem);
            dim.gameObject.SetActive(false);
            return screen;
        }

        /// <summary>Одна сторона рахунку: фортеця й ім'я під нею.</summary>
        private static Image MakeResultSide(RectTransform parent, string name, float x, Sprite fortress, Color color, out Text label)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            RectTransform side = BuilderUi.Rect(name + "Side", parent);
            BuilderUi.Center(side, mid, new Vector2(x, 0), new Vector2(380, 420));
            Image image = BuilderUi.Img(side, "Fortress", fortress, Color.white);
            image.preserveAspect = true;
            BuilderUi.Center(image.rectTransform, mid, new Vector2(0, 40), new Vector2(330, 330));
            label = BuilderUi.Txt(side, "Name", "", 48, color, TextAnchor.MiddleCenter, true);
            BuilderUi.Center(label.rectTransform, mid, new Vector2(0, -160), new Vector2(390, 70));
            return image;
        }

        /// <summary>Дочірній спрайт дула (вимкнений), який Tower вмикає під час заряду й пострілу.</summary>
        private static SpriteRenderer MakeMuzzleSprite(Transform muzzle, string name, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(muzzle, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = new Color(1f, 1f, 1f, 0f);
            sr.enabled = false;
            return sr;
        }

        private static Transform[] MakeWaypoints(Transform parent, string name, float x)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent, false);
            Vector2[] pts =
            {
                new Vector2(0, -5.1f), new Vector2(x, -3.2f), new Vector2(x, 0.3f),
                new Vector2(x, 1.5f), new Vector2(x, 5.0f), new Vector2(0, 6.9f)
            };
            Transform[] result = new Transform[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                GameObject w = new GameObject("WP" + i);
                w.transform.SetParent(group.transform, false);
                w.transform.position = new Vector3(pts[i].x, pts[i].y, 0);
                result[i] = w.transform;
            }
            return result;
        }

        // ------------------------------------------------------------------ «жива» арена

        // Вимикачі окремих шарів (декор, на гру не впливає).
        private const bool AmbienceRiver = true;
        private const bool AmbienceButterflies = true;
        private const bool AmbienceClouds = true;
        private const bool AmbienceCrystalGlow = true;

        private const float RiverCenterY = 0.8f;   // смуга 770..990 px фону → y від -0.3 до 1.9

        // Центри кристалів-маркерів на краях фону (друкує Tools/generate_ambience.py).
        private static readonly Vector3[] CrystalGlows =
        {
            new Vector3(-4.98f, 7.59f, 0), new Vector3(4.97f, 7.59f, 0), new Vector3(-5.03f, 2.83f, 0), new Vector3(5.01f, 2.83f, 0),
            new Vector3(-5.01f, -0.83f, 1), new Vector3(5.03f, -0.83f, 1), new Vector3(-4.97f, -5.51f, 1), new Vector3(4.99f, -5.51f, 1),
        };   // z: 0 — червоний, 1 — синій

        private static void BuildAmbience()
        {
            GameObject root = new GameObject("ArenaAmbience");
            ArenaAmbience amb = root.AddComponent<ArenaAmbience>();

            // Річка: маска видимої води + два шари відблисків, що пливуть праворуч.
            if (AmbienceRiver && BuilderArt.RiverMask != null && BuilderArt.WaterFlowA != null && BuilderArt.WaterFlowB != null)
            {
                GameObject maskGo = new GameObject("RiverMask");
                maskGo.transform.SetParent(root.transform, false);
                maskGo.transform.position = new Vector3(0f, RiverCenterY, 0f);
                SpriteMask mask = maskGo.AddComponent<SpriteMask>();
                mask.sprite = BuilderArt.RiverMask;
                mask.alphaCutoff = 0.5f;

                Sprite[] sprites = { BuilderArt.WaterFlowB, BuilderArt.WaterFlowA };
                float[] speeds = { 0.16f, 0.42f };
                float[] alphas = { 1f, 0.85f };
                var layers = new List<Object>();
                var renderers = new List<Object>();
                for (int l = 0; l < sprites.Length; l++)
                {
                    GameObject layer = new GameObject("WaterFlow" + l);
                    layer.transform.SetParent(root.transform, false);
                    layer.transform.position = new Vector3(Random.Range(0f, 10.8f), RiverCenterY, 0f);
                    for (int k = 0; k < 2; k++)
                    {
                        GameObject copy = new GameObject("Copy" + k);
                        copy.transform.SetParent(layer.transform, false);
                        copy.transform.localPosition = new Vector3(-10.8f * k, 0f, 0f);
                        SpriteRenderer sr = copy.AddComponent<SpriteRenderer>();
                        sr.sprite = sprites[l];
                        sr.color = new Color(1f, 1f, 1f, alphas[l]);
                        sr.sortingOrder = -29000 + l;
                        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                        renderers.Add(sr);
                    }
                    layers.Add(layer.transform);
                }
                BuilderCore.SetRefArray(amb, "flowLayers", layers);
                BuilderCore.SetRefArray(amb, "flowRenderers", renderers);
                BuilderCore.SetFloatArray(amb, "flowSpeeds", speeds);
                BuilderCore.SetFloatArray(amb, "flowAlpha", alphas);
            }

            // Тіні хмар: великі м'які плями, повільно пливуть навскіс; під юнітами й будівлями.
            if (AmbienceClouds && BuilderArt.CloudShadow != null)
            {
                var clouds = new List<Object>();
                Vector3[] start = { new Vector3(-2.5f, 6.5f, 0), new Vector3(3.5f, 0.5f, 0), new Vector3(-1f, -5.5f, 0) };
                float[] scale = { 1.5f, 1.25f, 1.7f };
                for (int i = 0; i < start.Length; i++)
                {
                    GameObject c = new GameObject("CloudShadow" + i);
                    c.transform.SetParent(root.transform, false);
                    c.transform.position = start[i];
                    c.transform.localScale = new Vector3(scale[i], scale[i] * 0.8f, 1f);
                    SpriteRenderer sr = c.AddComponent<SpriteRenderer>();
                    sr.sprite = BuilderArt.CloudShadow;
                    sr.color = new Color(1f, 1f, 1f, 0.2f);
                    sr.sortingOrder = -1600;
                    clouds.Add(c.transform);
                }
                BuilderCore.SetRefArray(amb, "cloudShadows", clouds);
            }

            // Кристали-маркери на краях повільно «дихають» світлом.
            if (AmbienceCrystalGlow && BuilderArt.SoftGlow != null)
            {
                var glows = new List<Object>();
                for (int i = 0; i < CrystalGlows.Length; i++)
                {
                    Vector3 p = CrystalGlows[i];
                    GameObject g = new GameObject("CrystalGlow" + i);
                    g.transform.SetParent(root.transform, false);
                    g.transform.position = new Vector3(p.x, p.y, 0f);
                    SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
                    sr.sprite = BuilderArt.SoftGlow;
                    sr.color = p.z < 0.5f ? new Color(1f, 0.42f, 0.22f, 0.7f) : new Color(0.35f, 0.8f, 1f, 0.7f);
                    sr.sortingOrder = -1700;
                    glows.Add(sr);
                }
                BuilderCore.SetRefArray(amb, "crystalGlows", glows);
            }

            // Метелики: по три сині й жовті, літають над усім полем; тінь — на землі під юнітами.
            if (AmbienceButterflies && BuilderArt.ButterflyBlue != null && BuilderArt.ButterflyYellow != null)
            {
                var flies = new List<Object>();
                var shadows = new List<Object>();
                for (int i = 0; i < 6; i++)
                {
                    Sprite s = i % 2 == 0 ? BuilderArt.ButterflyBlue : BuilderArt.ButterflyYellow;
                    float size = i < 4 ? 0.19f : 0.16f;   // 128 px = 1.28 од. → ~0.2–0.24 од. на арені

                    GameObject b = new GameObject("Butterfly" + i);
                    b.transform.SetParent(root.transform, false);
                    b.transform.localScale = new Vector3(size, size, 1f);
                    SpriteRenderer sr = b.AddComponent<SpriteRenderer>();
                    sr.sprite = s;
                    sr.sortingOrder = 9000;
                    flies.Add(b.transform);

                    GameObject sh = new GameObject("ButterflyShadow" + i);
                    sh.transform.SetParent(root.transform, false);
                    sh.transform.localScale = new Vector3(size, size, 1f);
                    SpriteRenderer ssr = sh.AddComponent<SpriteRenderer>();
                    ssr.sprite = s;
                    ssr.color = new Color(0f, 0.05f, 0f, 0.28f);
                    ssr.sortingOrder = -1500;
                    shadows.Add(sh.transform);
                }
                BuilderCore.SetRefArray(amb, "butterflies", flies);
                BuilderCore.SetRefArray(amb, "butterflyShadows", shadows);
            }
        }

        private static SpriteRenderer MakeHelperSprite(Transform parent, string name, Sprite sprite, Color color, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            go.SetActive(false);
            return sr;
        }

        private static PlayerSide MakeSide(Transform parent, string name, Team team)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            PlayerSide side = go.AddComponent<PlayerSide>();
            EnergySystem energy = go.AddComponent<EnergySystem>();
            CardSystem cards = go.AddComponent<CardSystem>();
            BuilderCore.SetEnum(side, "team", (int)team);
            BuilderCore.SetRef(side, "energy", energy);
            BuilderCore.SetRef(side, "cards", cards);
            return side;
        }

        // ------------------------------------------------------------------ сцена

        public static void Build()
        {
            BuilderCore.EnsureFolder("Assets/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Camera cam = MakeCamera(true);

            // Фон
            GameObject bg = new GameObject("ArenaBackground");
            SpriteRenderer bgSr = bg.AddComponent<SpriteRenderer>();
            bgSr.sprite = BuilderArt.ArenaBg;
            bgSr.sortingOrder = -30000;
            Vector2 bs = BuilderArt.ArenaBg.bounds.size;
            bg.transform.localScale = new Vector3(10.8f / bs.x, 19.2f / bs.y, 1f);
            BuildAmbience();

            // Арена і споруди
            GameObject arenaGo = new GameObject("Arena");
            ArenaLayout layout = arenaGo.AddComponent<ArenaLayout>();
            Transform[] left = MakeWaypoints(arenaGo.transform, "LeftLane", -3f);
            Transform[] right = MakeWaypoints(arenaGo.transform, "RightLane", 3f);

            GameObject buildings = new GameObject("Buildings");
            Tower pF = MakeTower(buildings.transform, "Player_Fortress", BuilderData.Fortress, Team.Player, true, Lane.Left, new Vector2(0, -5.1f));
            Tower pL = MakeTower(buildings.transform, "Player_Tower_Left", BuilderData.Tower, Team.Player, false, Lane.Left, new Vector2(-3, -3.2f));
            Tower pR = MakeTower(buildings.transform, "Player_Tower_Right", BuilderData.Tower, Team.Player, false, Lane.Right, new Vector2(3, -3.2f));
            Tower eF = MakeTower(buildings.transform, "Enemy_Fortress", BuilderData.Fortress, Team.Enemy, true, Lane.Left, new Vector2(0, 6.9f));
            Tower eL = MakeTower(buildings.transform, "Enemy_Tower_Left", BuilderData.Tower, Team.Enemy, false, Lane.Left, new Vector2(-3, 5.0f));
            Tower eR = MakeTower(buildings.transform, "Enemy_Tower_Right", BuilderData.Tower, Team.Enemy, false, Lane.Right, new Vector2(3, 5.0f));

            BuilderCore.SetFloat(layout, "riverY", 0.9f);
            BuilderCore.SetFloat(layout, "riverHalfWidth", 0.45f);
            BuilderCore.SetFloat(layout, "bridgeHalfWidth", 0.6f);
            BuilderCore.SetVector2(layout, "arenaMin", new Vector2(-5.2f, -6.5f));
            BuilderCore.SetVector2(layout, "arenaMax", new Vector2(5.2f, 8.5f));
            BuilderCore.SetRefArray(layout, "leftLaneWaypoints", new List<Object>(left));
            BuilderCore.SetRefArray(layout, "rightLaneWaypoints", new List<Object>(right));
            BuilderCore.SetRef(layout, "playerFortress", pF);
            BuilderCore.SetRef(layout, "playerLeftTower", pL);
            BuilderCore.SetRef(layout, "playerRightTower", pR);
            BuilderCore.SetRef(layout, "enemyFortress", eF);
            BuilderCore.SetRef(layout, "enemyLeftTower", eL);
            BuilderCore.SetRef(layout, "enemyRightTower", eR);

            // Менеджери
            GameObject managers = new GameObject("Managers");
            GameObject gmGo = new GameObject("GameManager");
            gmGo.transform.SetParent(managers.transform, false);
            GameManager gm = gmGo.AddComponent<GameManager>();
            PlayerSide player = MakeSide(managers.transform, "PlayerSide", Team.Player);
            PlayerSide enemy = MakeSide(managers.transform, "EnemySide", Team.Enemy);
            GameObject aiGo = new GameObject("AIController");
            aiGo.transform.SetParent(managers.transform, false);
            AIController ai = aiGo.AddComponent<AIController>();
            BuilderCore.SetRef(ai, "side", enemy);
            BuilderCore.SetRef(gm, "config", BuilderData.Config);
            BuilderCore.SetRef(gm, "playerSide", player);
            BuilderCore.SetRef(gm, "enemySide", enemy);
            BuilderCore.SetRef(gm, "arena", layout);
            BuilderCore.SetRef(gm, "ai", ai);

            GameObject spawnerGo = new GameObject("UnitSpawner");
            spawnerGo.transform.SetParent(managers.transform, false);
            UnitSpawner spawner = spawnerGo.AddComponent<UnitSpawner>();
            BuilderCore.SetRef(spawner, "unitPrefab", BuilderPrefabs.BuildUnitPrefab());
            BuilderCore.SetRef(spawner, "phoenixEggPrefab", BuilderPrefabs.BuildEggPrefab());
            BuilderCore.SetRef(spawner, "placedBuildingPrefab", BuilderPrefabs.BuildPlacedBuildingPrefab());

            GameObject spellGo = new GameObject("SpellCaster");
            spellGo.transform.SetParent(managers.transform, false);
            spellGo.AddComponent<SpellCaster>();

            GameObject vfxGo = new GameObject("VfxManager");
            vfxGo.transform.SetParent(managers.transform, false);
            VfxManager vfx = vfxGo.AddComponent<VfxManager>();
            BuilderCore.SetRef(vfx, "explosion", BuilderArt.Explosion);
            BuilderCore.SetRef(vfx, "smoke", BuilderArt.Smoke);
            BuilderCore.SetRef(vfx, "spark", BuilderArt.Spark);
            BuilderCore.SetRef(vfx, "slash", BuilderArt.Slash);
            BuilderCore.SetRef(vfx, "spawnCircle", BuilderArt.SpawnCircle);
            BuilderCore.SetRef(vfx, "healCircle", BuilderArt.HealCircle);
            BuilderCore.SetRef(vfx, "freezeCircle", BuilderArt.FreezeCircle);
            BuilderCore.SetRef(vfx, "iceBlock", BuilderArt.IceBlock);
            BuilderCore.SetRef(vfx, "meteor", BuilderArt.Meteor);
            BuilderCore.SetRef(vfx, "softGlow", BuilderArt.SoftGlow);
            BuilderCore.SetRef(vfx, "energyDrop", BuilderArt.EnergyDrop);
            BuilderCore.SetRef(vfx, "energySplash", BuilderArt.EnergySplash);
            BuilderCore.SetRef(vfx, "crystalFlash", BuilderArt.CrystalFlash);
            BuilderCore.SetRef(vfx, "trailMaterial", BuilderArt.TrailMaterial);
            BuilderCore.SetRef(vfx, "particleDot", BuilderArt.WhiteCircle);
            BuilderCore.SetRef(vfx, "particleShard", BuilderArt.Rock != null ? BuilderArt.Rock : BuilderArt.WhiteSquare);
            BuilderCore.SetRef(vfx, "particleFlame", BuilderArt.Flame);
            BuilderCore.SetRef(vfx, "particlePlus", BuilderArt.Plus);
            BuilderCore.SetRef(vfx, "particleIce", BuilderArt.IceShard);
            BuilderCore.SetRef(vfx, "scorch", BuilderArt.Scorch);
            BuilderCore.SetRef(vfx, "scorchHot", BuilderArt.ScorchHot);

            GameObject audioGo = new GameObject("AudioManager");
            audioGo.transform.SetParent(managers.transform, false);
            AudioManager audio = audioGo.AddComponent<AudioManager>();
            WireAudio(audio, true, "music_battle", "music_battle_intense");

            MakeEventSystem();

            // Помічники DeployInput у світі
            GameObject helpers = new GameObject("DeployHelpers");
            SpriteRenderer zone = MakeHelperSprite(helpers.transform, "DeployZoneHighlight", BuilderArt.WhiteSquare, new Color(0.2f, 0.9f, 1f, 0.18f), 7000);
            float sq = BuilderArt.WhiteSquare.bounds.size.x;
            zone.transform.position = new Vector3(0, (-6.5f + 0.05f) * 0.5f, 0);
            zone.transform.localScale = new Vector3(10.4f / sq, 6.55f / sq, 1f);
            SpriteRenderer radius = MakeHelperSprite(helpers.transform, "SpellRadiusPreview", BuilderArt.Ring, new Color(0.85f, 0.95f, 1f, 0.9f), 7001);
            SpriteRenderer ghost = MakeHelperSprite(helpers.transform, "UnitGhost", null, Color.white, 7003);

            // Сітка розміщення 0.5 над зоною розгортання (тайлінг клітинки helper_grid_cell) і квадрат основи будівлі.
            // Сітка вирівняна з кутами клітинок: x -5..5, y -6.5..0.5 (20 x 14 клітинок).
            SpriteRenderer grid = MakeHelperSprite(helpers.transform, "PlacementGrid", BuilderArt.GridCell, new Color(0.85f, 0.95f, 1f, 0.22f), 7001);
            grid.drawMode = SpriteDrawMode.Tiled;
            float cellWorld = BuilderArt.GridCell.bounds.size.x;
            float gridScale = ArenaLayout.TileSize / cellWorld;
            grid.transform.localScale = new Vector3(gridScale, gridScale, 1f);
            grid.size = new Vector2(10f / gridScale, 7f / gridScale);
            grid.transform.position = new Vector3(0f, -3f, 0f);
            SpriteRenderer footprint = MakeHelperSprite(helpers.transform, "BuildingFootprint", BuilderArt.WhiteSquare, new Color(0.35f, 1f, 0.45f, 0.38f), 7002);

            // Інтерфейс
            Canvas canvas = MakeCanvas(cam);
            BuildHud(canvas, cam, zone, radius, ghost, grid, footprint);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // ------------------------------------------------------------------ HUD

        private static void BuildHud(Canvas canvas, Camera cam, SpriteRenderer zone, SpriteRenderer radius, SpriteRenderer ghost, SpriteRenderer grid, SpriteRenderer footprint)
        {
            Transform root = canvas.transform;
            Color purple = new Color(0.78f, 0.3f, 1f, 1f);

            // 1. Вхід розгортання
            Image inputImg = BuilderUi.Img(root, "DeployInput", null, new Color(0, 0, 0, 0), false, true);
            BuilderUi.Stretch(inputImg.rectTransform);
            DeployInput deploy = inputImg.gameObject.AddComponent<DeployInput>();
            BuilderCore.SetRef(deploy, "worldCamera", cam);
            BuilderCore.SetRef(deploy, "deployZoneHighlight", zone);
            BuilderCore.SetRef(deploy, "spellRadiusPreview", radius);
            BuilderCore.SetRef(deploy, "ghost", ghost);
            BuilderCore.SetRef(deploy, "gridOverlay", grid);
            BuilderCore.SetRef(deploy, "footprintMarker", footprint);

            // 2. Нижня панель
            Image bar = BuilderUi.Img(root, "BottomBar", BuilderArt.Panel, new Color(1, 1, 1, 0.97f), true, true);
            bar.pixelsPerUnitMultiplier = 2f;
            RectTransform barRt = bar.rectTransform;
            barRt.anchorMin = new Vector2(0, 0); barRt.anchorMax = new Vector2(1, 0); barRt.pivot = new Vector2(0.5f, 0);
            barRt.anchoredPosition = Vector2.zero; barRt.sizeDelta = new Vector2(0, 320);

            // Наступна карта
            Text nextLabel = BuilderUi.Txt(barRt, "NextLabel", "ДАЛІ", 30, new Color(0.8f, 0.85f, 1f));
            BuilderUi.At(nextLabel.rectTransform, Vector2.zero, new Vector2(20, 256), new Vector2(150, 40));
            RectTransform nextBox = BuilderUi.Rect("NextCard", barRt);
            BuilderUi.At(nextBox, Vector2.zero, new Vector2(30, 84), new Vector2(130, 165));
            RectTransform nextMask = BuilderUi.Rect("IconMask", nextBox);
            BuilderUi.At(nextMask, new Vector2(0.5f, 1f), new Vector2(0, -14), new Vector2(102, 111));
            nextMask.gameObject.AddComponent<RectMask2D>();
            Image nextIcon = BuilderUi.Img(nextMask, "Icon", null, Color.white);
            BuilderUi.Center(nextIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(112, 112));
            Image nextFrame = BuilderUi.Img(nextBox, "Frame", BuilderArt.CardFrame, Color.white);
            BuilderUi.Stretch(nextFrame.rectTransform);
            Image nextBadge = BuilderUi.Img(nextBox, "CostBadge", BuilderArt.EnergyIcon, Color.white);
            BuilderUi.At(nextBadge.rectTransform, new Vector2(0, 1), new Vector2(-8, 8), new Vector2(46, 46));
            Text nextCost = BuilderUi.Txt(nextBadge.transform, "CostText", "3", 28, Color.white);
            BuilderUi.Stretch(nextCost.rectTransform, 0, 3, 0, 0);

            // Карти
            CardView[] cardViews = new CardView[4];
            for (int i = 0; i < 4; i++)
                cardViews[i] = MakeCardView(barRt, "Card" + (i + 1), new Vector2(304 + i * 216, 197));

            EnergyBar energyBar = MakeEnergyBar(barRt);

            // 3. Таймер у лівому верхньому куті (ті самі відступи, що й шестерня справа вгорі)
            Image pill = BuilderUi.Img(root, "TimerPill", BuilderArt.Panel, Color.white, true);
            pill.pixelsPerUnitMultiplier = 2.2f;
            RectTransform pillRt = pill.rectTransform;
            pillRt.anchorMin = pillRt.anchorMax = pillRt.pivot = new Vector2(0f, 1f);
            pillRt.anchoredPosition = new Vector2(14, -10); pillRt.sizeDelta = new Vector2(236, 84);
            Text timer = BuilderUi.Txt(pillRt, "TimerText", "4:00", 56, Color.white);
            BuilderUi.Stretch(timer.rectTransform, 10, 4, 10, 4);

            // 3а. Шестерня справа вгорі та невелика панель гучності під нею (матч при цьому не зупиняється)
            Image gearBack = BuilderUi.Img(root, "SettingsButton", BuilderArt.WhiteCircle, new Color(0.05f, 0.04f, 0.14f, 0.8f), false, true);
            RectTransform gearRt = gearBack.rectTransform;
            gearRt.anchorMin = gearRt.anchorMax = gearRt.pivot = new Vector2(1f, 1f);
            gearRt.anchoredPosition = new Vector2(-14, -10); gearRt.sizeDelta = new Vector2(84, 84);
            Image gearIcon = BuilderUi.Img(gearBack.transform, "Icon", BuilderArt.Gear, BuilderUi.Gold);
            BuilderUi.Stretch(gearIcon.rectTransform, 14, 14, 14, 14);
            Button gearButton = gearBack.gameObject.AddComponent<Button>();
            gearButton.targetGraphic = gearBack;
            Navigation gearNav = gearButton.navigation;
            gearNav.mode = Navigation.Mode.None;
            gearButton.navigation = gearNav;

            Image volPanel = BuilderUi.Img(root, "VolumePanel", BuilderArt.Panel, Color.white, true, true);
            volPanel.pixelsPerUnitMultiplier = 2.2f;
            RectTransform volRt = volPanel.rectTransform;
            volRt.anchorMin = volRt.anchorMax = volRt.pivot = new Vector2(1f, 1f);
            volRt.anchoredPosition = new Vector2(-14, -104); volRt.sizeDelta = new Vector2(720, 360);
            Slider musicSlider, sfxSlider;
            Text musicValue, sfxValue;
            BuilderUi.MakeVolumeRow(volRt, "Music", "Музика", -70, 290, out musicSlider, out musicValue);
            BuilderUi.MakeVolumeRow(volRt, "Sfx", "Ефекти", -160, 290, out sfxSlider, out sfxValue);
            VolumeSettingsUI volumeUi = volPanel.gameObject.AddComponent<VolumeSettingsUI>();
            BuilderCore.SetRef(volumeUi, "musicSlider", musicSlider);
            BuilderCore.SetRef(volumeUi, "sfxSlider", sfxSlider);
            BuilderCore.SetRef(volumeUi, "musicValueText", musicValue);
            BuilderCore.SetRef(volumeUi, "sfxValueText", sfxValue);
            // Дострокове повернення в меню (матч при цьому просто завершується без результату)
            Button exitToMenu = BuilderUi.MakeButton(volRt, "ExitToMenuButton", "ВИЙТИ В МЕНЮ", 44, new Vector2(460, 100));
            BuilderUi.Center((RectTransform)exitToMenu.transform, new Vector2(0.5f, 0f), new Vector2(0, 85), new Vector2(460, 100));
            volPanel.gameObject.SetActive(false);

            // 4. Повідомлення, банер, відлік
            Text message = BuilderUi.Txt(root, "MessageText", "", 46, new Color(1f, 0.85f, 0.5f));
            BuilderUi.Center(message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 372), new Vector2(960, 70));

            Image banner = BuilderUi.Img(root, "LastMinuteBanner", BuilderArt.Panel, new Color(0.75f, 0.45f, 1f, 1f), true);
            banner.pixelsPerUnitMultiplier = 2f;
            BuilderUi.Center(banner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 360), new Vector2(780, 160));
            Image bannerText = BuilderUi.Img(banner.transform, "Text", BuilderArt.EnergyTitle, Color.white);
            bannerText.preserveAspect = true;
            BuilderUi.Stretch(bannerText.rectTransform, 24, 6, 24, 6);
            banner.gameObject.SetActive(false);

            // Відлік намальовано картинками (Tools/art/make_countdown.py): спалах і цифра поверх нього.
            Image countBurst = BuilderUi.Img(root, "CountdownBurst", BuilderArt.CountdownBurst, Color.white);
            BuilderUi.Center(countBurst.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(1150, 1150));
            Image countdown = BuilderUi.Img(root, "Countdown", BuilderArt.Countdown[3], Color.white);
            BuilderUi.Center(countdown.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(430, 541));

            // 5. Результат бою
            Button restart, menu;
            ResultScreen resultScreen = MakeResultScreen(root, out restart, out menu);
            BuilderCore.SetRefArray(resultScreen, "hideOnShow", new Object[] { barRt.gameObject, pill.gameObject, gearButton.gameObject });

            // UIManager
            UIManager ui = canvas.gameObject.AddComponent<UIManager>();
            BuilderCore.SetRef(ui, "timerPill", pill.gameObject);
            BuilderCore.SetRef(ui, "timerText", timer);
            BuilderCore.SetRef(ui, "energyBar", energyBar);
            List<Object> cv = new List<Object>(cardViews);
            BuilderCore.SetRefArray(ui, "cardViews", cv);
            BuilderCore.SetRef(ui, "nextCardIcon", nextIcon);
            BuilderCore.SetRef(ui, "nextCardCost", nextCost);
            BuilderCore.SetRef(ui, "lastMinuteBanner", banner.gameObject);
            BuilderCore.SetRef(ui, "countdownImage", countdown);
            BuilderCore.SetRef(ui, "countdownBurst", countBurst);
            BuilderCore.SetRefArray(ui, "countdownSprites", BuilderArt.Countdown);
            BuilderCore.SetRef(ui, "messageText", message);
            BuilderCore.SetRef(ui, "resultScreen", resultScreen);
            BuilderCore.SetRef(ui, "restartButton", restart);
            BuilderCore.SetRef(ui, "menuButton", menu);
            BuilderCore.SetRef(ui, "deployInput", deploy);
            BuilderCore.SetRef(ui, "settingsButton", gearButton);
            BuilderCore.SetRef(ui, "settingsPanel", volPanel.gameObject);
            BuilderCore.SetRef(ui, "exitToMenuButton", exitToMenu);

            // 6. Оверлей навчального бою (вимкнений у звичайних матчах)
            BuildTutorialOverlay(canvas);
        }

        /// <summary>Будує інтерфейс навчання: 4 смуги затемнення, золоту рамку, стрілку, підказку, «Пропустити» і фінальне вікно.</summary>
        private static void BuildTutorialOverlay(Canvas canvas)
        {
            Transform root = canvas.transform;
            RectTransform overlay = BuilderUi.Rect("TutorialOverlay", root);
            BuilderUi.Stretch(overlay);

            Image dimTop = BuilderUi.Img(overlay, "DimTop", BuilderArt.WhiteSquare, new Color(0.02f, 0.01f, 0.06f, 0.6f), false, false);
            Image dimBottom = BuilderUi.Img(overlay, "DimBottom", BuilderArt.WhiteSquare, new Color(0.02f, 0.01f, 0.06f, 0.6f), false, false);
            Image dimLeft = BuilderUi.Img(overlay, "DimLeft", BuilderArt.WhiteSquare, new Color(0.02f, 0.01f, 0.06f, 0.6f), false, false);
            Image dimRight = BuilderUi.Img(overlay, "DimRight", BuilderArt.WhiteSquare, new Color(0.02f, 0.01f, 0.06f, 0.6f), false, false);

            Image ring = BuilderUi.Img(overlay, "ArenaTargetRing", BuilderArt.Ring, new Color(1f, 0.88f, 0.35f, 0.95f), false, false);
            ring.gameObject.SetActive(false);

            Image hl = BuilderUi.Img(overlay, "HighlightFrame", BuilderArt.Border, new Color(1f, 0.9f, 0.35f, 1f), true, false);
            hl.pixelsPerUnitMultiplier = 1.4f;
            hl.gameObject.SetActive(false);

            Image arrow = BuilderUi.Img(overlay, "PointerArrow", BuilderArt.PointerArrow, Color.white, false, false);
            arrow.preserveAspect = true;
            arrow.rectTransform.sizeDelta = new Vector2(96, 96);
            arrow.gameObject.SetActive(false);

            // Панель підказки (якір знизу по центру, висота задається динамічно в TutorialDirector)
            Image hintBg = BuilderUi.Img(overlay, "TutorialHintPanel", BuilderArt.Panel, Color.white, true, true);
            hintBg.pixelsPerUnitMultiplier = 1.6f;
            BuilderUi.Center(hintBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 620), new Vector2(960, 210));
            Text hintText = BuilderUi.Txt(hintBg.transform, "HintText", "", 36, Color.white, TextAnchor.MiddleCenter, true);
            hintText.font = BuilderCore.GetTextFont();
            hintText.resizeTextMinSize = 22;
            BuilderUi.Stretch(hintText.rectTransform, 44, 26, 44, 26);

            Button nextBtn = BuilderUi.MakeButton(hintBg.transform, "TutorialNextButton", "ДАЛІ", 40, new Vector2(300, 78));
            BuilderUi.Center((RectTransform)nextBtn.transform, new Vector2(0.5f, 0f), new Vector2(0, 54), new Vector2(300, 78));
            nextBtn.gameObject.SetActive(false);

            // Кнопка «Пропустити навчання» — завжди видима у лівому верхньому куті (на місці схованого таймера)
            Button skipBtn = BuilderUi.MakeButton(overlay, "TutorialSkipButton", "ПРОПУСТИТИ НАВЧАННЯ", 26, new Vector2(400, 78));
            BuilderUi.At((RectTransform)skipBtn.transform, new Vector2(0f, 1f), new Vector2(14, -10), new Vector2(400, 78));
            Text skipLbl = skipBtn.GetComponentInChildren<Text>();
            if (skipLbl != null)
            {
                skipLbl.resizeTextMinSize = 16;
                BuilderUi.Stretch(skipLbl.rectTransform, 36, 8, 36, 8);
            }

            // Фінальний попап «Навчання пройдено!»
            Image completeRoot = BuilderUi.Img(overlay, "TutorialCompletePanel", null, new Color(0.02f, 0.01f, 0.06f, 0.82f), false, true);
            BuilderUi.Stretch(completeRoot.rectTransform);
            Image cp = BuilderUi.Img(completeRoot.transform, "Panel", BuilderArt.Panel, Color.white, true, true);
            cp.pixelsPerUnitMultiplier = 1.2f;
            BuilderUi.Center(cp.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 760));

            Vector2[] cStarPos = { new Vector2(-148, 218), new Vector2(0, 240), new Vector2(148, 218) };
            float[] cStarSize = { 122f, 144f, 122f };
            for (int i = 0; i < 3; i++)
            {
                Image st = BuilderUi.Img(cp.transform, "Star" + (i + 1), BuilderArt.StarOn, Color.white);
                st.preserveAspect = true;
                BuilderUi.Center(st.rectTransform, new Vector2(0.5f, 0.5f), cStarPos[i], new Vector2(cStarSize[i], cStarSize[i]));
            }

            Text cTitle = BuilderUi.Txt(cp.transform, "Title", "НАВЧАННЯ ПРОЙДЕНО!", 64, BuilderUi.Gold, TextAnchor.MiddleCenter, true);
            cTitle.resizeTextMinSize = 34;
            BuilderUi.Center(cTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 72), new Vector2(760, 110));

            Text cSub = BuilderUi.Txt(cp.transform, "Subtitle", "Тепер ти знаєш основи бою та готовий до справжніх поєдинків!", 36, new Color(0.9f, 0.93f, 1f), TextAnchor.MiddleCenter, true, false);
            cSub.resizeTextMinSize = 22;
            BuilderUi.Center(cSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -64), new Vector2(740, 120));

            Button cMenuBtn = BuilderUi.MakeButton(cp.transform, "TutorialCompleteMenuButton", "В МЕНЮ", 52, new Vector2(440, 114));
            BuilderUi.Center((RectTransform)cMenuBtn.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -254), new Vector2(440, 114));
            completeRoot.gameObject.SetActive(false);
            overlay.gameObject.SetActive(false);

            TutorialDirector director = canvas.gameObject.AddComponent<TutorialDirector>();
            BuilderCore.SetRef(director, "overlayRoot", overlay.gameObject);
            BuilderCore.SetRef(director, "dimTop", dimTop);
            BuilderCore.SetRef(director, "dimBottom", dimBottom);
            BuilderCore.SetRef(director, "dimLeft", dimLeft);
            BuilderCore.SetRef(director, "dimRight", dimRight);
            BuilderCore.SetRef(director, "highlightFrame", hl.rectTransform);
            BuilderCore.SetRef(director, "pointerArrow", arrow.rectTransform);
            BuilderCore.SetRef(director, "arenaTargetRing", ring.rectTransform);
            BuilderCore.SetRef(director, "hintPanel", hintBg.rectTransform);
            BuilderCore.SetRef(director, "hintText", hintText);
            BuilderCore.SetRef(director, "nextButton", nextBtn);
            BuilderCore.SetRef(director, "skipButton", skipBtn);
            BuilderCore.SetRef(director, "completePanel", completeRoot.gameObject);
            BuilderCore.SetRef(director, "completeMenuButton", cMenuBtn);
        }

        /// <summary>Слот картки 200x262: підсвітка, іконка у вікні, рамка, вартість, назва.</summary>
        private static CardView MakeCardView(Transform parent, string name, Vector2 pos)
        {
            RectTransform root = BuilderUi.Rect(name, parent);
            BuilderUi.Center(root, Vector2.zero, pos, new Vector2(200, 262));

            RectTransform hl = BuilderUi.Rect("SelectedHighlight", root);
            BuilderUi.Stretch(hl);
            Image glow = BuilderUi.Img(hl, "Glow", BuilderArt.SoftGlow, new Color(1f, 0.85f, 0.3f, 0.95f));
            BuilderUi.Stretch(glow.rectTransform, -50, -50, -50, -50);
            Image border = BuilderUi.Img(hl, "Border", BuilderArt.Border, new Color(1f, 0.9f, 0.4f, 1f), true);
            BuilderUi.Stretch(border.rectTransform, -8, -8, -8, -8);
            border.pixelsPerUnitMultiplier = 1.5f;
            hl.gameObject.SetActive(false);

            // вікно рамки: x 21..179, y 23..200 зверху (рамка 400x520 -> 200x262)
            RectTransform mask = BuilderUi.Rect("IconMask", root);
            BuilderUi.At(mask, new Vector2(0.5f, 1f), new Vector2(0, -23), new Vector2(158, 178));
            mask.gameObject.AddComponent<RectMask2D>();
            Image icon = BuilderUi.Img(mask, "Icon", null, Color.white);
            BuilderUi.Center(icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(178, 178));
            Image dim = BuilderUi.Img(mask, "DimOverlay", BuilderArt.WhiteSquare, new Color(0.03f, 0.01f, 0.08f, 0.72f));
            BuilderUi.Stretch(dim.rectTransform);
            // Поверх темної картинки — та сама світліша, відкрита знизу до рівня енергії.
            Image prog = BuilderUi.Img(mask, "EnergyProgress", null, new Color(0.74f, 0.62f, 0.9f, 1f));
            BuilderUi.Center(prog.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(178, 178));
            prog.type = Image.Type.Filled; prog.fillMethod = Image.FillMethod.Vertical; prog.fillOrigin = 0; prog.fillAmount = 0.5f;
            Image energyLine = BuilderUi.Img(mask, "EnergyLine", BuilderArt.EnergyGlow, new Color(0.95f, 0.62f, 1f, 1f));
            energyLine.rectTransform.anchorMin = new Vector2(0f, 0.5f); energyLine.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            energyLine.rectTransform.sizeDelta = new Vector2(80, 16);
            Image readyFlash = BuilderUi.Img(mask, "ReadyFlash", BuilderArt.WhiteSquare, new Color(0.95f, 0.8f, 1f, 0f));
            BuilderUi.Stretch(readyFlash.rectTransform);

            Image frame = BuilderUi.Img(root, "Frame", BuilderArt.CardFrame, Color.white, false, true);
            BuilderUi.Stretch(frame.rectTransform);

            Image badge = BuilderUi.Img(root, "CostBadge", BuilderArt.EnergyIcon, Color.white);
            BuilderUi.At(badge.rectTransform, new Vector2(0, 1), new Vector2(-10, 10), new Vector2(62, 62));
            Text cost = BuilderUi.Txt(badge.transform, "CostText", "3", 36, Color.white);
            BuilderUi.Stretch(cost.rectTransform, 0, 4, 0, 0);

            // Назва: темна підкладка на нижньому краї вікна й текст на два рядки (best-fit від 16 до 30 пт).
            Image nameBack = BuilderUi.Img(root, "NameBack", BuilderArt.WhiteSquare, new Color(0.03f, 0.02f, 0.08f, 0.62f));
            BuilderUi.Center(nameBack.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 44), new Vector2(160, 56));
            Text nameText = BuilderUi.Txt(root, "NameText", "Назва", 30, Color.white, TextAnchor.MiddleCenter, true, false);   // без контуру: фон і так темний
            nameText.resizeTextMinSize = 16;
            nameText.fontStyle = FontStyle.Normal;   // справжнє накреслення, а не штучний "жирний" — чіткіше на малих розмірах
            BuilderUi.Center(nameText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 44), new Vector2(158, 56));

            CardView cv = root.gameObject.AddComponent<CardView>();
            BuilderCore.SetRef(cv, "icon", icon);
            BuilderCore.SetRef(cv, "frame", frame);
            BuilderCore.SetRef(cv, "costText", cost);
            BuilderCore.SetRef(cv, "nameText", nameText);
            BuilderCore.SetRef(cv, "dimOverlay", dim);
            BuilderCore.SetRef(cv, "energyProgress", prog);
            BuilderCore.SetRef(cv, "energyLine", energyLine);
            BuilderCore.SetRef(cv, "readyFlash", readyFlash);
            BuilderCore.SetRef(cv, "selectedHighlight", hl.gameObject);
            return cv;
        }
    }
}

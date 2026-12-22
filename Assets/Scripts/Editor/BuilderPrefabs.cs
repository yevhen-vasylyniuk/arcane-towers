using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers.EditorTools
{
    /// <summary>Створює префаби: Unit (юніт із тінню, візуалом і смужкою HP) та DeckCardToggle (картка в колоді).</summary>
    public static class BuilderPrefabs
    {
        public const string UnitPath = "Assets/Prefabs/Unit.prefab";
        public const string EggPath = "Assets/Prefabs/PhoenixEgg.prefab";
        public const string PlacedBuildingPath = "Assets/Prefabs/PlacedBuilding.prefab";
        public const string TogglePath = "Assets/Prefabs/UI/DeckCardToggle.prefab";

        /// <summary>
        /// Світовий Canvas зі смужкою здоров'я (HealthBar). Розмір у пікселях, масштаб 0.01 → 100 пікселів = 1 одиниця.
        /// </summary>
        public static GameObject MakeWorldBar(Transform parent, Vector2 sizePx, bool withLabel, bool hideWhenFull, Vector3 localPos)
        {
            GameObject go = new GameObject("HealthBar", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * 0.01f;
            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = sizePx;
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = withLabel ? 10000 : 9000;

            HealthBar bar = go.AddComponent<HealthBar>();
            BuilderCore.SetBool(bar, "hideWhenFull", hideWhenFull);
            Sprite back = withLabel ? BuilderArt.HpTowerBack : BuilderArt.HpUnitBack;
            Sprite frame = withLabel ? BuilderArt.HpTowerFrame : BuilderArt.HpUnitFrame;
            Sprite fillSprite = withLabel ? BuilderArt.HpTowerFill : BuilderArt.HpUnitFill;
            bool painted = back != null && frame != null && fillSprite != null;

            // Мальовану смужку складено в розмірах картинки (див. Tools/art/make_hp_bars.py), ширину задає масштаб.
            Vector2 art = withLabel ? new Vector2(200, 52) : new Vector2(88, 16);
            Vector4 inset = !painted ? new Vector4(2, 2, 2, 2) : withLabel ? new Vector4(40, 14, 8, 14) : new Vector4(3, 4, 3, 4);
            if (painted)
            {
                rt.sizeDelta = art;
                go.transform.localScale = Vector3.one * (0.01f * sizePx.x / art.x);
            }

            Image bg = BuilderUi.Img(go.transform, "Background", painted ? back : BuilderArt.WhiteSquare, painted ? Color.white : new Color(0.04f, 0.03f, 0.08f, 0.9f));
            BuilderUi.Stretch(bg.rectTransform);
            Image trail = MakeBarFill(go.transform, "Trail", painted ? fillSprite : BuilderArt.WhiteSquare, inset);
            Image fill = MakeBarFill(go.transform, "Fill", painted ? fillSprite : BuilderArt.WhiteSquare, inset);
            BuilderCore.SetRef(bar, "trail", trail);
            BuilderCore.SetRef(bar, "fill", fill);
            if (painted)
            {
                Image fr = BuilderUi.Img(go.transform, "Frame", frame, Color.white);
                BuilderUi.Stretch(fr.rectTransform);
                if (withLabel && BuilderArt.HpGem != null)
                {
                    Image gem = BuilderUi.Img(go.transform, "Gem", BuilderArt.HpGem, Color.white);
                    BuilderUi.Center(gem.rectTransform, new Vector2(0f, 0.5f), new Vector2(25f, 0f), new Vector2(36f, 36f));
                    BuilderCore.SetRef(bar, "gem", gem);
                }
            }
            if (withLabel)
            {
                Text label = BuilderUi.Txt(go.transform, "Label", "0", painted ? 27 : Mathf.RoundToInt(sizePx.y * 0.78f), Color.white, TextAnchor.MiddleCenter, false);
                BuilderUi.Stretch(label.rectTransform, painted ? 44 : 0, 0, painted ? 12 : 0, 0);
                BuilderCore.SetRef(bar, "label", label);
            }
            return go;
        }

        private static Image MakeBarFill(Transform parent, string name, Sprite sprite, Vector4 inset)
        {
            Image im = BuilderUi.Img(parent, name, sprite, Color.white);
            BuilderUi.Stretch(im.rectTransform, inset.x, inset.y, inset.z, inset.w);
            im.type = Image.Type.Filled;
            im.fillMethod = Image.FillMethod.Horizontal;
            im.fillOrigin = 0;
            im.fillAmount = 1f;
            return im;
        }

        /// <summary>Будує Unit.prefab: root = ноги юніта; Shadow, VisualRoot/Body, HealthBar.</summary>
        public static Unit BuildUnitPrefab()
        {
            BuilderCore.EnsureFolder("Assets/Prefabs");
            GameObject root = new GameObject("Unit");
            Unit unit = root.AddComponent<Unit>(); // додає Health, UnitMovement, UnitCombat, UnitAnimator

            GameObject shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, false);
            SpriteRenderer shadowSr = shadow.AddComponent<SpriteRenderer>();
            shadowSr.sprite = BuilderArt.SoftShadow;

            GameObject visual = new GameObject("VisualRoot");
            visual.transform.SetParent(root.transform, false);
            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(visual.transform, false);
            SpriteRenderer body = bodyGo.AddComponent<SpriteRenderer>();

            GameObject bar = MakeWorldBar(root.transform, new Vector2(80, 11), false, true, new Vector3(0f, 1.3f, 0f));

            UnitAnimator anim = root.GetComponent<UnitAnimator>();
            BuilderCore.SetRef(anim, "body", body);
            BuilderCore.SetRef(anim, "shadow", shadowSr);
            BuilderCore.SetRef(anim, "visualRoot", visual.transform);
            BuilderCore.SetRef(anim, "healthBar", bar.transform);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, UnitPath);
            Object.DestroyImmediate(root);
            return saved.GetComponent<Unit>();
        }

        /// <summary>Будує PhoenixEgg.prefab: нерухоме яйце Фенікса з тінню, спрайтом і смужкою HP.</summary>
        public static PhoenixEgg BuildEggPrefab()
        {
            BuilderCore.EnsureFolder("Assets/Prefabs");
            GameObject root = new GameObject("PhoenixEgg");
            PhoenixEgg egg = root.AddComponent<PhoenixEgg>();

            GameObject shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, false);
            SpriteRenderer shadowSr = shadow.AddComponent<SpriteRenderer>();
            shadowSr.sprite = BuilderArt.SoftShadow;

            GameObject visual = new GameObject("VisualRoot");
            visual.transform.SetParent(root.transform, false);
            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(visual.transform, false);
            SpriteRenderer body = bodyGo.AddComponent<SpriteRenderer>();

            GameObject bar = MakeWorldBar(root.transform, new Vector2(90, 14), false, false, new Vector3(0f, 1.2f, 0f));

            BuilderCore.SetRef(egg, "body", body);
            BuilderCore.SetRef(egg, "shadow", shadowSr);
            BuilderCore.SetRef(egg, "visualRoot", visual.transform);
            BuilderCore.SetRef(egg, "healthBar", bar.transform);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, EggPath);
            Object.DestroyImmediate(root);
            return saved.GetComponent<PhoenixEgg>();
        }

        /// <summary>
        /// Будує PlacedBuilding.prefab (катапульта / сторожова вежа): Shadow, VisualRoot/Body, Rubble, Muzzle із сяйвом і спалахом, HealthBar.
        /// Спрайт, розміри й дуло виставляє PlacedBuilding.Init за PlacedBuildingData.
        /// </summary>
        public static PlacedBuilding BuildPlacedBuildingPrefab()
        {
            BuilderCore.EnsureFolder("Assets/Prefabs");
            GameObject root = new GameObject("PlacedBuilding");
            PlacedBuilding pb = root.AddComponent<PlacedBuilding>();   // додає Health

            GameObject shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, false);
            SpriteRenderer shadowSr = shadow.AddComponent<SpriteRenderer>();
            shadowSr.sprite = BuilderArt.SoftShadow;

            GameObject visual = new GameObject("VisualRoot");
            visual.transform.SetParent(root.transform, false);
            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(visual.transform, false);
            SpriteRenderer body = bodyGo.AddComponent<SpriteRenderer>();

            GameObject rubbleGo = new GameObject("Rubble");
            rubbleGo.transform.SetParent(root.transform, false);
            SpriteRenderer rubble = rubbleGo.AddComponent<SpriteRenderer>();
            rubble.enabled = false;

            GameObject muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            SpriteRenderer glow = MakeMuzzleChild(muzzle.transform, "ChargeGlow", BuilderArt.SoftGlow);
            SpriteRenderer flash = MakeMuzzleChild(muzzle.transform, "ShotFlash", BuilderArt.CrystalFlash);

            GameObject bar = MakeWorldBar(root.transform, new Vector2(90, 12), false, false, new Vector3(0f, 1.6f, 0f));

            BuilderCore.SetRef(pb, "body", body);
            BuilderCore.SetRef(pb, "shadow", shadowSr);
            BuilderCore.SetRef(pb, "rubble", rubble);
            BuilderCore.SetRef(pb, "visualRoot", visual.transform);
            BuilderCore.SetRef(pb, "healthBar", bar.transform);
            BuilderCore.SetRef(pb, "muzzle", muzzle.transform);
            BuilderCore.SetRef(pb, "chargeGlow", glow);
            BuilderCore.SetRef(pb, "flashRenderer", flash);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PlacedBuildingPath);
            Object.DestroyImmediate(root);
            return saved.GetComponent<PlacedBuilding>();
        }

        /// <summary>Дочірній спрайт дула (вимкнений); PlacedBuilding вмикає його під час заряду й пострілу.</summary>
        private static SpriteRenderer MakeMuzzleChild(Transform muzzle, string name, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(muzzle, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = new Color(1f, 1f, 1f, 0f);
            sr.enabled = false;
            return sr;
        }

        /// <summary>Будує DeckCardToggle.prefab (картка у сітці конструктора колоди), 220x330.</summary>
        public static DeckCardToggle BuildTogglePrefab()
        {
            BuilderCore.EnsureFolder("Assets/Prefabs/UI");
            GameObject temp = new GameObject("DeckCardToggle", typeof(RectTransform));
            RectTransform root = (RectTransform)temp.transform;
            root.sizeDelta = new Vector2(228, 408);
            Image bg = temp.AddComponent<Image>();
            bg.sprite = BuilderArt.Panel; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 3f; bg.raycastTarget = true;
            Button button = temp.AddComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock cb = button.colors;
            cb.highlightedColor = new Color(1.1f, 1.1f, 1.2f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.85f);
            button.colors = cb;

            Image icon = BuilderUi.Img(root, "Icon", null, Color.white);
            BuilderUi.At(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -18), new Vector2(196, 196));
            icon.preserveAspect = true;
            Image iconBorder = BuilderUi.Img(root, "IconBorder", BuilderArt.Border, new Color(0.9f, 0.7f, 0.3f), true);
            BuilderUi.At(iconBorder.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -18), new Vector2(196, 196));
            iconBorder.pixelsPerUnitMultiplier = 3f;

            Image badge = BuilderUi.Img(root, "CostBadge", BuilderArt.EnergyIcon, Color.white);
            BuilderUi.At(badge.rectTransform, new Vector2(0f, 1f), new Vector2(2, -4), new Vector2(64, 64));
            Text cost = BuilderUi.Txt(badge.transform, "CostText", "3", 36, Color.white);
            BuilderUi.Stretch(cost.rectTransform, 0, 4, 0, 0);

            Text name = BuilderUi.Txt(root, "NameText", "Назва", 30, Gold(), TextAnchor.MiddleCenter, true);
            BuilderUi.At(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -226), new Vector2(212, 46));
            Text desc = BuilderUi.Txt(root, "DescriptionText", "Опис", 24, new Color(0.85f, 0.88f, 1f), TextAnchor.UpperCenter, true, false);
            BuilderUi.At(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -278), new Vector2(204, 110));

            RectTransform mark = BuilderUi.Rect("SelectedMark", root);
            BuilderUi.Stretch(mark);
            Image glow = BuilderUi.Img(mark, "Border", BuilderArt.Border, new Color(1f, 0.85f, 0.3f), true);
            BuilderUi.Stretch(glow.rectTransform, -4, -4, -4, -4);
            glow.pixelsPerUnitMultiplier = 1.6f;
            Image tag = BuilderUi.Img(mark, "Tag", BuilderArt.WhiteSquare, new Color(1f, 0.85f, 0.3f));
            BuilderUi.At(tag.rectTransform, new Vector2(1f, 1f), new Vector2(-6, -6), new Vector2(128, 34));
            Text tagText = BuilderUi.Txt(tag.transform, "Text", "В КОЛОДІ", 22, new Color(0.15f, 0.08f, 0.02f), TextAnchor.MiddleCenter, true, false);
            BuilderUi.Stretch(tagText.rectTransform, 6, 2, 6, 2);
            mark.gameObject.SetActive(false);

            // Оверлей заблокованої карти: затемнення портрета із замком та вимога відкриття замість опису (назва лишається видимою).
            RectTransform lockOverlay = BuilderUi.Rect("LockedOverlay", root);
            BuilderUi.Stretch(lockOverlay);
            Image lockIconDim = BuilderUi.Img(lockOverlay, "IconDim", BuilderArt.WhiteSquare, new Color(0.05f, 0.05f, 0.1f, 0.58f));
            BuilderUi.At(lockIconDim.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -18), new Vector2(196, 196));
            Image lockIcon = BuilderUi.Img(lockIconDim.transform, "LockIcon", BuilderArt.IconLock, Color.white);
            lockIcon.preserveAspect = true;
            BuilderUi.Center(lockIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(106, 106));
            Text lockText = BuilderUi.Txt(lockOverlay, "LockedText", "Відкриється після 1 перемоги", 24, new Color(1f, 0.88f, 0.56f), TextAnchor.MiddleCenter, true, false);
            lockText.resizeTextMinSize = 15;
            BuilderUi.At(lockText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -278), new Vector2(204, 110));
            lockOverlay.gameObject.SetActive(false);

            DeckCardToggle t = temp.AddComponent<DeckCardToggle>();
            BuilderCore.SetRef(t, "icon", icon);
            BuilderCore.SetRef(t, "nameText", name);
            BuilderCore.SetRef(t, "costText", cost);
            BuilderCore.SetRef(t, "descriptionText", desc);
            BuilderCore.SetRef(t, "selectedMark", mark.gameObject);
            BuilderCore.SetRef(t, "lockedOverlay", lockOverlay.gameObject);
            BuilderCore.SetRef(t, "lockedText", lockText);
            BuilderCore.SetRef(t, "button", button);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, TogglePath);
            Object.DestroyImmediate(temp);
            return saved.GetComponent<DeckCardToggle>();
        }

        private static Color Gold() { return BuilderUi.Gold; }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers.EditorTools
{
    /// <summary>Допоміжні функції для швидкої побудови uGUI-ієрархій (RectTransform, Image, Text, Button).</summary>
    public static class BuilderUi
    {
        public static readonly Color Gold = new Color(1f, 0.85f, 0.3f, 1f);
        public static readonly Color OutlineCol = new Color(0.08f, 0.04f, 0.14f, 1f);

        /// <summary>Порожній об'єкт з RectTransform.</summary>
        public static RectTransform Rect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Розтягує на весь батьківський прямокутник.</summary>
        public static RectTransform Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        /// <summary>Якір в одній точці (pivot збігається з якорем), позиція й розмір у пікселях.</summary>
        public static RectTransform At(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Центр прямокутника в точці якоря (pivot = 0.5, 0.5).</summary>
        public static RectTransform Center(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color color, bool sliced = false, bool raycast = false)
        {
            RectTransform rt = Rect(name, parent);
            Image im = rt.gameObject.AddComponent<Image>();
            im.sprite = sprite;
            im.color = color;
            im.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            im.raycastTarget = raycast;
            return im;
        }

        public static Text Txt(Transform parent, string name, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, bool bestFit = false, bool outline = true)
        {
            RectTransform rt = Rect(name, parent);
            Text t = rt.gameObject.AddComponent<Text>();
            // Товсте накреслення — для написів з обводкою, тонше — для дрібного й суцільного тексту.
            t.font = size >= 27 && outline ? BuilderCore.GetFont() : BuilderCore.GetTextFont();
            t.fontStyle = BuilderCore.HasCustomFont ? FontStyle.Normal : FontStyle.Bold;   // власний шрифт уже жирний
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (bestFit)
            {
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = Mathf.Max(8, size / 2);
                t.resizeTextMaxSize = size;
                t.verticalOverflow = VerticalWrapMode.Truncate;
            }
            if (outline)
            {
                LetterStyle style = t.gameObject.AddComponent<LetterStyle>();
                BuilderCore.SetFloat(style, "outline", Mathf.Max(1.6f, size * 0.055f));
                BuilderCore.SetFloat(style, "depth", Mathf.Max(1.2f, size * 0.055f));
            }
            return t;
        }

        /// <summary>Темний контур + м'яка тінь для читабельності тексту.</summary>
        public static void AddOutline(Graphic g, float d)
        {
            Outline o = g.gameObject.AddComponent<Outline>();
            o.effectColor = OutlineCol;
            o.effectDistance = new Vector2(d, -d);
            if (d < 2f) return; // дрібний текст: лише тонкий контур, без тіні
            Shadow s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.5f);
            s.effectDistance = new Vector2(d * 0.5f, -d * 1.6f);
        }

        /// <summary>Кнопка на ui_button із текстом.</summary>
        public static Button MakeButton(Transform parent, string name, string label, int fontSize, Vector2 size)
        {
            Image im = Img(parent, name, BuilderArt.Button, Color.white, true, true);
            im.rectTransform.sizeDelta = size;
            Button b = im.gameObject.AddComponent<Button>();
            b.targetGraphic = im;
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1f, 1f, 1f, 1f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.85f, 1f);
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            Text t = Txt(im.transform, "Label", label, fontSize, Color.white, TextAnchor.MiddleCenter, true);
            Stretch(t.rectTransform, 40, 8, 40, 8);
            return b;
        }

        /// <summary>
        /// Рядок гучності: підпис, повзунок і відсотки, по центру батька.
        /// y — відстань від верхнього краю батька, sliderWidth — довжина повзунка.
        /// </summary>
        public static void MakeVolumeRow(Transform parent, string id, string label, float y, float sliderWidth,
            out Slider slider, out Text value)
        {
            const float CaptionWidth = 200f, ValueWidth = 130f, Gap = 20f;
            Vector2 top = new Vector2(0.5f, 1f);
            float left = -(CaptionWidth + Gap + sliderWidth + Gap + ValueWidth) * 0.5f;

            Text caption = Txt(parent, id + "Label", label, 44, Color.white, TextAnchor.MiddleRight);
            Center(caption.rectTransform, top, new Vector2(left + CaptionWidth * 0.5f, y), new Vector2(CaptionWidth, 70));
            float sliderLeft = left + CaptionWidth + Gap;
            slider = MakeSlider(parent, id + "Slider", new Vector2(sliderWidth, 48));
            Center((RectTransform)slider.transform, top, new Vector2(sliderLeft + sliderWidth * 0.5f, y), new Vector2(sliderWidth, 48));
            float valueLeft = sliderLeft + sliderWidth + Gap;
            value = Txt(parent, id + "Value", "100%", 40, Gold, TextAnchor.MiddleLeft);
            Center(value.rectTransform, top, new Vector2(valueLeft + ValueWidth * 0.5f, y), new Vector2(ValueWidth, 70));
        }

        /// <summary>Горизонтальний повзунок 0..1: темна доріжка, золоте заповнення, кругла ручка.</summary>
        public static Slider MakeSlider(Transform parent, string name, Vector2 size)
        {
            const float TrackHeight = 18f;
            RectTransform root = Rect(name, parent);
            root.sizeDelta = size;
            float half = size.y * 0.5f; // половина ширини ручки

            // Доріжка; ловить кліки, щоб натискання повз ручку теж рухало повзунок.
            Image track = Img(root, "Background", BuilderArt.WhiteSquare, new Color(0.06f, 0.05f, 0.16f, 0.95f), false, true);
            track.rectTransform.anchorMin = new Vector2(0f, 0f);
            track.rectTransform.anchorMax = new Vector2(1f, 1f);
            track.rectTransform.offsetMin = new Vector2(half, half - TrackHeight * 0.5f);
            track.rectTransform.offsetMax = new Vector2(-half, -(half - TrackHeight * 0.5f));

            RectTransform fillArea = Rect("Fill Area", root);
            fillArea.anchorMin = new Vector2(0f, 0f);
            fillArea.anchorMax = new Vector2(1f, 1f);
            fillArea.offsetMin = track.rectTransform.offsetMin;
            fillArea.offsetMax = track.rectTransform.offsetMax;
            Image fill = Img(fillArea, "Fill", BuilderArt.WhiteSquare, Gold);
            Stretch(fill.rectTransform);

            RectTransform handleArea = Rect("Handle Slide Area", root);
            Stretch(handleArea, half, 0, half, 0);
            Image handle = Img(handleArea, "Handle", BuilderArt.WhiteCircle, Color.white, false, true);
            handle.rectTransform.anchorMin = new Vector2(0f, 0f);
            handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            handle.rectTransform.sizeDelta = new Vector2(size.y, 0f);

            Slider slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.value = 1f;
            Navigation nav = slider.navigation;
            nav.mode = Navigation.Mode.None; // клавіатура не повинна випадково рухати повзунок
            slider.navigation = nav;
            return slider;
        }
    }
}

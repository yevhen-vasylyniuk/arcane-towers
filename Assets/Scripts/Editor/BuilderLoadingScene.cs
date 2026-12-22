using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Будує сцену Loading: повноекранний фон, логотип, смуга прогресу з відсотками та порада внизу.
    /// </summary>
    public static class BuilderLoadingScene
    {
        public const string ScenePath = "Assets/Scenes/Loading.unity";

        public static void Build()
        {
            BuilderCore.EnsureFolder("Assets/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera cam = BuilderArenaScene.MakeCamera(false);
            BuilderArenaScene.MakeEventSystem();

            Canvas canvas = BuilderArenaScene.MakeCanvas(cam);
            Transform root = canvas.transform;

            // Повноекранний фон
            Image bg = BuilderUi.Img(root, "Background", BuilderArt.LoadingBg, Color.white);
            BuilderUi.Stretch(bg.rectTransform);

            // Логотип у верхній третині
            if (BuilderArt.Logo != null)
            {
                Image logo = BuilderUi.Img(root, "Logo", BuilderArt.Logo, Color.white);
                logo.preserveAspect = true;
                BuilderUi.Center(logo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -340), new Vector2(920, 380));
            }
            else
            {
                Text logo = BuilderUi.Txt(root, "Logo", "ARCANE\nTOWERS", 180, BuilderUi.Gold, TextAnchor.MiddleCenter, true);
                logo.lineSpacing = 0.85f;
                BuilderUi.Center(logo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -340), new Vector2(920, 440));
                BuilderUi.AddOutline(logo, 6f);
            }

            // Нижня третина: напис, смуга прогресу з відсотками та ігрова порада
            Vector2 bottom = new Vector2(0.5f, 0f);
            Text caption = BuilderUi.Txt(root, "LoadingLabel", "ЗАВАНТАЖЕННЯ...", 42, new Color(0.88f, 0.92f, 1f));
            BuilderUi.Center(caption.rectTransform, bottom, new Vector2(0, 468), new Vector2(760, 60));

            RectTransform barRoot = BuilderUi.Rect("ProgressBar", root);
            BuilderUi.Center(barRoot, bottom, new Vector2(0, 386), new Vector2(880, 76));

            Image barFrame = BuilderUi.Img(barRoot, "Frame", BuilderArt.ProgressFrame, Color.white, true);
            BuilderUi.Stretch(barFrame.rectTransform);

            Image barFill = BuilderUi.Img(barRoot, "Fill", BuilderArt.ProgressFill, Color.white, false);
            BuilderUi.Stretch(barFill.rectTransform, 14, 12, 14, 12);
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillOrigin = 0;
            barFill.fillAmount = 0f;

            Text percent = BuilderUi.Txt(barRoot, "PercentText", "0%", 38, Color.white);
            BuilderUi.Stretch(percent.rectTransform, 12, 2, 12, 2);

            // Порада у темній плашці під смугою
            Image tipBox = BuilderUi.Img(root, "TipBox", BuilderArt.Panel, new Color(0.9f, 0.9f, 1f, 0.92f), true);
            tipBox.pixelsPerUnitMultiplier = 2.0f;
            BuilderUi.Center(tipBox.rectTransform, bottom, new Vector2(0, 195), new Vector2(940, 200));

            Text tipTitle = BuilderUi.Txt(tipBox.transform, "TipTitle", "ПОРАДА", 30, BuilderUi.Gold);
            BuilderUi.Center(tipTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -38), new Vector2(400, 42));

            Text tip = BuilderUi.Txt(tipBox.transform, "TipText",
                "Голем б'є лише споруди — зупиняй його дешевими військами.",
                34, new Color(0.94f, 0.95f, 1f), TextAnchor.MiddleCenter, true, false);
            tip.font = BuilderCore.GetTextFont();
            tip.fontStyle = FontStyle.Normal;
            tip.resizeTextMinSize = 22;
            BuilderUi.Stretch(tip.rectTransform, 44, 24, 44, 62);

            // Контролер екрана завантаження
            GameObject ctrlGo = new GameObject("LoadingScreen");
            LoadingScreen screen = ctrlGo.AddComponent<LoadingScreen>();
            BuilderCore.SetRef(screen, "progressFill", barFill);
            BuilderCore.SetRef(screen, "percentText", percent);
            BuilderCore.SetRef(screen, "tipText", tip);
            BuilderCore.SetFloat(screen, "menuMinDuration", 1.8f);
            BuilderCore.SetFloat(screen, "arenaMinDuration", 1.0f);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}

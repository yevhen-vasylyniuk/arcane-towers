using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Будує сцену Loading: повноекранний фон, логотип, колба прогресу з відсотками та порада внизу.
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

            // Той самий живий малюнок, що й у меню
            Image bg = BuilderUi.Img(root, "Background", BuilderArt.MenuBg, Color.white);
            BuilderUi.Stretch(bg.rectTransform);
            BuilderMenuScene.MakeStorm(bg.transform);
            Image shade = BuilderUi.Img(root, "Shade", BuilderArt.LoadingShade, Color.white);
            BuilderUi.Stretch(shade.rectTransform);
            shade.rectTransform.anchorMax = new Vector2(1f, 0.42f);

            // Логотип там само, де в меню (152 + 250), щоб перехід був без стрибка
            if (BuilderArt.Logo != null)
            {
                Image logo = BuilderUi.Img(root, "Logo", BuilderArt.Logo, Color.white);
                logo.preserveAspect = true;
                BuilderUi.Center(logo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -402), new Vector2(920, 400));
            }
            else
            {
                Text logo = BuilderUi.Txt(root, "Logo", "ARCANE\nTOWERS", 180, BuilderUi.Gold, TextAnchor.MiddleCenter, true);
                logo.lineSpacing = 0.85f;
                BuilderUi.Center(logo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -402), new Vector2(920, 440));
                BuilderUi.AddOutline(logo, 6f);
            }

            // Нижня третина: напис, колба прогресу з відсотками та ігрова порада
            Vector2 bottom = new Vector2(0.5f, 0f);
            Text caption = BuilderUi.Txt(root, "LoadingLabel", "ЗАВАНТАЖЕННЯ", 46, new Color(0.88f, 0.92f, 1f));
            BuilderUi.Center(caption.rectTransform, bottom, new Vector2(0, 432), new Vector2(760, 64));

            // Колба 900×84 (Tools/art/make_loading.py): рідина ховається під гнізда кристалів
            RectTransform barRoot = BuilderUi.Rect("ProgressBar", root);
            BuilderUi.Center(barRoot, bottom, new Vector2(0, 348), new Vector2(900, 84));
            BuilderUi.Stretch(BuilderUi.Img(barRoot, "Back", BuilderArt.LoadingBack, Color.white).rectTransform);
            RectTransform front;
            LiquidTube liquid = BuilderArenaScene.MakeLiquid(barRoot, 46f, 26f, 42f, BuilderArt.LoadingLiquid, BuilderArt.LoadingFront, out front);
            BuilderUi.Stretch(BuilderUi.Img(barRoot, "Frame", BuilderArt.LoadingFrame, Color.white).rectTransform);
            Text percent = BuilderUi.Txt(barRoot, "PercentText", "0%", 40, Color.white);
            BuilderUi.Stretch(percent.rectTransform, 12, 2, 12, 2);

            // Порада під смужкою, прямо на затемненому малюнку
            Text tipTitle = BuilderUi.Txt(root, "TipTitle", "ПОРАДА", 38, BuilderUi.Gold);
            BuilderUi.Center(tipTitle.rectTransform, bottom, new Vector2(0, 236), new Vector2(400, 52));
            Text tip = BuilderUi.Txt(root, "TipText",
                "Голем б'є лише споруди — зупиняй його дешевими військами.",
                38, new Color(0.94f, 0.95f, 1f), TextAnchor.UpperCenter, true, false);
            tip.font = BuilderCore.GetTextFont();
            tip.fontStyle = FontStyle.Normal;
            tip.resizeTextMinSize = 26;
            BuilderUi.Center(tip.rectTransform, bottom, new Vector2(0, 140), new Vector2(900, 124));

            // Контролер екрана завантаження
            GameObject ctrlGo = new GameObject("LoadingScreen");
            LoadingScreen screen = ctrlGo.AddComponent<LoadingScreen>();
            BuilderCore.SetRef(screen, "liquid", liquid);
            BuilderCore.SetRef(screen, "percentText", percent);
            BuilderCore.SetRef(screen, "tipText", tip);
            BuilderCore.SetFloat(screen, "menuMinDuration", 1.8f);
            BuilderCore.SetFloat(screen, "arenaMinDuration", 1.0f);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}

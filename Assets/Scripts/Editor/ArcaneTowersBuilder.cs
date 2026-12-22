using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Точки входу редакторського білдера: меню "Arcane Towers" і статичні методи для batch-режиму.
    /// Build All створює дані, префаби, обидві сцени та налаштування проєкту; його можна запускати повторно
    /// (заглушки графіки автоматично замінюються справжніми файлами з Assets/Art).
    /// </summary>
    public static class ArcaneTowersBuilder
    {
        [MenuItem("Arcane Towers/Build All")]
        public static void BuildAllMenu()
        {
            BuildAll();
        }

        /// <summary>Виклик із командного рядка: збирає все й завершує процес (код 0 — успіх).</summary>
        public static void BuildAllBatch()
        {
            bool ok = BuildAll();
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Відкриває сцену головного меню (з неї починається гра).</summary>
        [MenuItem("Arcane Towers/Open Main Menu Scene")]
        public static void OpenMenuScene()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BuilderMenuScene.ScenePath);
        }

        [MenuItem("Arcane Towers/Reset Balance To Defaults")]
        public static void ResetBalance()
        {
            BuilderCore.Problems.Clear();
            BuilderArt.Load();
            BuilderData.Build(true);
            AssetDatabase.SaveAssets();
            Debug.Log("[Builder] Баланс скинуто до значень із GAME_DESIGN.md");
        }

        [MenuItem("Arcane Towers/Regenerate Placeholders")]
        public static void RegeneratePlaceholders()
        {
            AssetDatabase.DeleteAsset(BuilderCore.PlaceholderDir);
            BuildAll();
        }

        [MenuItem("Arcane Towers/Capture Screenshots")]
        public static void CaptureScreenshotsMenu()
        {
            BuilderScreenshots.Start();
        }

        /// <summary>Знімки з командного рядка (запускати БЕЗ -quit: процес завершиться сам).</summary>
        public static void CaptureScreenshotsBatch()
        {
            BuilderScreenshots.Start();
        }

        /// <summary>Покадрова зйомка бою для перевірки руху (запускати БЕЗ -quit): Logs/Motion/*.jpg.</summary>
        public static void CaptureMotionBatch()
        {
            BuilderMotionCapture.Start();
        }

        /// <summary>Повна збірка. Повертає true, якщо проблем не було.</summary>
        public static bool BuildAll()
        {
            BuilderCore.Problems.Clear();
            try
            {
                AssetDatabase.Refresh();
                BuilderCore.EnsureFolder(BuilderCore.PlaceholderDir);
                BuilderArt.Load();
                BuilderData.Build(false);
                BuilderArenaScene.Build();
                BuilderMenuScene.Build();
                BuilderLoadingScene.Build();
                ApplyProjectSettings();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            catch (Exception e)
            {
                BuilderCore.Error("Виняток: " + e);
            }

            if (BuilderCore.Problems.Count == 0)
            {
                Debug.Log("ARCANE BUILD OK");
                return true;
            }
            Debug.LogError("ARCANE BUILD PROBLEMS (" + BuilderCore.Problems.Count + "):\n" + string.Join("\n", BuilderCore.Problems));
            return false;
        }

        /// <summary>Build Settings (Loading, MainMenu, Arena) і вікно 540x960 з можливістю зміни розміру.</summary>
        private static void ApplyProjectSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BuilderLoadingScene.ScenePath, true),
                new EditorBuildSettingsScene(BuilderMenuScene.ScenePath, true),
                new EditorBuildSettingsScene(BuilderArenaScene.ScenePath, true)
            };
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        }
    }
}

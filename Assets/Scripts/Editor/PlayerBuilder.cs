using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Збирає готову гру для macOS (файл .app), яку можна запускати без Unity.
    /// Результат: Builds/macOS/Arcane Towers.app у корені проєкту.
    /// </summary>
    public static class PlayerBuilder
    {
        private const string OutputPath = "Builds/macOS/Arcane Towers.app";
        private const string BundleId = "com.arcanetowers.game";

        [MenuItem("Arcane Towers/Build macOS App")]
        public static void BuildMacMenu()
        {
            bool ok = BuildMac(OutputPath);
            if (ok) EditorUtility.RevealInFinder(OutputPath);
        }

        /// <summary>
        /// Точка входу для командного рядка (-executeMethod).
        /// Необов'язковий аргумент -buildOutput "шлях/Назва.app" збирає в інше місце
        /// (корисно, коли стара версія гри ще запущена).
        /// </summary>
        public static void BuildMacBatch()
        {
            string output = OutputPath;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-buildOutput") output = args[i + 1];
            bool ok = BuildMac(output);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool BuildMac(string outputPath)
        {
            // Сцени беремо з Build Settings (їх туди додає Build All): MainMenu, Arena.
            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && File.Exists(s.path))
                .Select(s => s.path)
                .ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("ARCANE PLAYER BUILD FAILED: немає сцен у Build Settings. Спершу виконай Arcane Towers/Build All.");
                return false;
            }

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, BundleId);
            // Mono входить у стандартну установку редактора; IL2CPP потребує окремого модуля.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"ARCANE PLAYER BUILD OK: {outputPath}, {summary.totalSize / (1024 * 1024)} МБ, {summary.totalTime.TotalSeconds:0} с");
                return true;
            }

            Debug.LogError($"ARCANE PLAYER BUILD FAILED: {summary.result}, помилок: {summary.totalErrors}");
            return false;
        }
    }
}

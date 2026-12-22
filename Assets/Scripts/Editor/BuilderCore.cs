using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Спільні допоміжні функції білдера: журнал проблем, запис приватних полів через SerializedObject
    /// (з помилкою в логу, якщо поле не знайдено), пошук спрайтів (справжній файл або заглушка), шрифт.
    /// </summary>
    public static class BuilderCore
    {
        public const string ArtRoot = "Assets/Art";
        public const string PlaceholderDir = "Assets/Art/_Placeholders";
        public const string AudioRoot = "Assets/Audio";

        /// <summary>Усі проблеми поточного запуску (виводяться в підсумку).</summary>
        public static readonly List<string> Problems = new List<string>();

        /// <summary>Записує помилку в журнал і в підсумковий список.</summary>
        public static void Error(string message)
        {
            Problems.Add(message);
            Debug.LogError("[Builder] " + message);
        }

        // ------------------------------------------------------------ поля через SerializedObject

        private static SerializedProperty Find(SerializedObject so, string name)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) Error("Поле '" + name + "' не знайдено в " + so.targetObject.GetType().Name);
            return p;
        }

        /// <summary>Записує посилання на об'єкт (null теж дозволений).</summary>
        public static void SetRef(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Find(so, field);
            if (p == null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Записує масив посилань.</summary>
        public static void SetRefArray(UnityEngine.Object target, string field, IList<UnityEngine.Object> values)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Find(so, field);
            if (p == null) return;
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFloatArray(UnityEngine.Object target, string field, IList<float> values)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Find(so, field);
            if (p == null) return;
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).floatValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetInt(UnityEngine.Object target, string field, int value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Find(so, field);
            if (p == null) return;
            p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFloat(UnityEngine.Object target, string field, float value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Find(so, field);
            if (p == null) return;
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetBool(UnityEngine.Object target, string field, bool value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Find(so, field);
            if (p == null) return;
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Записує enum за числовим значенням (індексом).</summary>
        public static void SetEnum(UnityEngine.Object target, string field, int index)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Find(so, field);
            if (p == null) return;
            p.enumValueIndex = index;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetVector2(UnityEngine.Object target, string field, Vector2 value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Find(so, field);
            if (p == null) return;
            p.vector2Value = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetColor(UnityEngine.Object target, string field, Color value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = Find(so, field);
            if (p == null) return;
            p.colorValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------ файли і спрайти

        /// <summary>Створює папки Assets/... за потреби.</summary>
        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Чи існує файл (шлях від кореня проєкту).</summary>
        public static bool FileExists(string assetPath)
        {
            return File.Exists(assetPath);
        }

        /// <summary>
        /// Імпортує PNG і гарантує, що це Sprite (навіть якщо файл імпортовано раніше іншим типом).
        /// </summary>
        public static Sprite LoadSprite(string assetPath)
        {
            if (!File.Exists(assetPath)) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 100f;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        /// <summary>
        /// Слот спрайта: справжній файл, якщо є; інакше заглушка, згенерована в _Placeholders.
        /// Коли справжній файл з'явився, стара заглушка видаляється.
        /// </summary>
        public static Sprite Slot(string realPath, string placeholderName, Func<Texture2D> generator, Vector4? border = null)
        {
            string ph = PlaceholderDir + "/" + placeholderName + ".png";
            if (File.Exists(realPath))
            {
                if (File.Exists(ph)) AssetDatabase.DeleteAsset(ph);
                Sprite real = LoadSprite(realPath);
                if (real != null)
                {
                    if (border.HasValue && real.border == Vector4.zero)
                    {
                        TextureImporter ti = AssetImporter.GetAtPath(realPath) as TextureImporter;
                        if (ti != null)
                        {
                            ti.spriteBorder = border.Value;
                            ti.SaveAndReimport();
                            real = AssetDatabase.LoadAssetAtPath<Sprite>(realPath);
                        }
                    }
                    return real;
                }
                Error("Не вдалося завантажити спрайт " + realPath);
            }
            return Placeholder(ph, generator, border);
        }

        /// <summary>Заглушка або допоміжний спрайт: генерується лише якщо файлу ще немає.</summary>
        public static Sprite Placeholder(string path, Func<Texture2D> generator, Vector4? border = null)
        {
            if (!File.Exists(path))
            {
                EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
                Texture2D tex = generator();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                if (border.HasValue)
                {
                    TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti != null)
                    {
                        ti.spriteBorder = border.Value;
                        ti.SaveAndReimport();
                    }
                }
            }
            return LoadSprite(path);
        }

        /// <summary>Знаходить аудіофайл (wav/ogg/mp3) за базовою назвою без розширення.</summary>
        public static AudioClip LoadAudio(string baseName)
        {
            string[] exts = { ".wav", ".ogg", ".mp3" };
            for (int i = 0; i < exts.Length; i++)
            {
                string p = AudioRoot + "/" + baseName + exts[i];
                if (File.Exists(p))
                {
                    AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
                    return AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                }
            }
            return null;
        }

        private static Font cachedFont, cachedTextFont;

        /// <summary>Чи взято шрифт із Assets/Art/Fonts (а не вбудований).</summary>
        public static bool HasCustomFont => AssetDatabase.Contains(GetFont()) && AssetDatabase.GetAssetPath(GetFont()).StartsWith(ArtRoot);

        /// <summary>Тонше накреслення для дрібного тексту (файл «…-Text.ttf»), інакше основний шрифт.</summary>
        public static Font GetTextFont()
        {
            if (cachedTextFont != null) return cachedTextFont;
            string p = ArtRoot + "/Fonts/ArcaneTowers-Text.ttf";
            if (File.Exists(p))
            {
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
                cachedTextFont = AssetDatabase.LoadAssetAtPath<Font>(p);
            }
            if (cachedTextFont == null) cachedTextFont = GetFont();
            return cachedTextFont;
        }

        /// <summary>Шрифт: перший .ttf/.otf з Assets/Art/Fonts, інакше вбудований (з кирилицею).</summary>
        public static Font GetFont()
        {
            if (cachedFont != null) return cachedFont;
            string dir = ArtRoot + "/Fonts";
            if (Directory.Exists(dir))
            {
                string[] files = Directory.GetFiles(dir);
                Array.Sort(files);
                for (int i = 0; i < files.Length; i++)
                {
                    string ext = Path.GetExtension(files[i]).ToLowerInvariant();
                    if (ext == ".ttf" || ext == ".otf")
                    {
                        string p = files[i].Replace('\\', '/');
                        AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
                        Font f = AssetDatabase.LoadAssetAtPath<Font>(p);
                        if (f != null) { cachedFont = f; return f; }
                    }
                }
            }
            cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return cachedFont;
        }
    }
}

using UnityEditor;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Автоматично налаштовує імпорт графіки та звуку проєкту:
    /// усі картинки з Assets/Art стають спрайтами (100 пікселів = 1 ігрова одиниця),
    /// панель і кнопка інтерфейсу отримують рамки для 9-slice, музика вантажиться потоково.
    /// Налаштування застосовуються лише під час першого імпорту файлу,
    /// тому ручні зміни в Inspector потім не перезаписуються.
    /// </summary>
    public class ArtImportSettings : AssetPostprocessor
    {
        private const string ArtFolder = "Assets/Art/";
        private const string AudioFolder = "Assets/Audio/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;

            var importer = (TextureImporter)assetImporter;
            if (!importer.importSettingsMissing) return; // файл уже імпортували раніше

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;

            // Рамки для розтягування (9-slice) рахуємо від реального розміру картинки.
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);

            // Кадри анімації з відео: полотно 480 px охоплює 768 «звичайних» пікселів (запас для зброї та спалахів),
            // тому 62.5 px на одиницю — персонаж такого ж розміру, як на спрайті 512×512. Кадрів сотні, тож їх стискаємо.
            if (assetPath.StartsWith(ArtFolder + "Units/Anim/"))
            {
                if (width == 480) settings.spritePixelsPerUnit = 62.5f;
                // Кадри з 3D-моделі: 384 px охоплюють 768 «звичайних» пікселів, тому 50 px на одиницю.
                if (width == 384) settings.spritePixelsPerUnit = 50f;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            string fileName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            // Смужки HP малюються втричі дрібнішими за картинку: без mip-рівнів краї мерехтіли б.
            if (fileName.StartsWith("ui_hp_")) settings.mipmapEnabled = true;
            if (fileName == "ui_panel")
            {
                float border = Mathf.Min(width, height) * 0.19f;
                settings.spriteBorder = new Vector4(border, border, border, border);
            }
            else if (fileName == "ui_button")
            {
                float border = height * 0.4f;
                settings.spriteBorder = new Vector4(border, border, border, border);
            }
            else if (fileName == "ui_progress_frame")
            {
                settings.spriteBorder = new Vector4(32, 16, 32, 16);
            }
            else if (fileName == "ui_progress_fill")
            {
                settings.spriteBorder = new Vector4(24, 14, 24, 14);
            }
            else if (fileName == "ui_tab_bar")
            {
                settings.spriteBorder = new Vector4(36, 24, 36, 32);
            }
            else if (fileName == "ui_tab_selected")
            {
                settings.spriteBorder = new Vector4(36, 28, 36, 36);
            }
            else if (fileName == "ui_input_field")
            {
                settings.spriteBorder = new Vector4(32, 22, 32, 22);
            }

            importer.SetTextureSettings(settings);
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioFolder)) return;

            var importer = (AudioImporter)assetImporter;
            if (!importer.importSettingsMissing) return;

            bool isMusic = System.IO.Path.GetFileName(assetPath).StartsWith("music_");
            var sample = importer.defaultSampleSettings;
            sample.loadType = isMusic ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            sample.compressionFormat = isMusic ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            importer.defaultSampleSettings = sample;
            importer.forceToMono = !isMusic;
        }
    }
}

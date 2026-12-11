using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace NagaRace.EditorTools
{
    /// <summary>
    /// Art/Textures/UI/ui_*.png（Tools/make_ui_art.py の出力）を UI 用の Sprite として読み込む。
    /// 9スライスの縁は同じフォルダの ui_borders.json（素材名 → [左, 下, 右, 上] px）から設定する。
    /// </summary>
    public sealed class UiArtImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/NagaRace/Art/Textures/UI";
        private const string BordersFile = "ui_borders.json";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder + "/") || !assetPath.EndsWith(".png")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            // 和紙・青海波・麻の葉はタイルで敷くので繰り返す（1枚の四角で描ける）
            string file = Path.GetFileNameWithoutExtension(assetPath);
            importer.wrapMode = file == "ui_washi" || file == "ui_seigaiha" || file == "ui_asanoha" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.spritePixelsPerUnit = 100f;

            string name = Path.GetFileNameWithoutExtension(assetPath);
            if (name.StartsWith("ui_")) name = name.Substring(3);
            var borders = LoadBorders();
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = borders.TryGetValue(name, out var b) ? b : Vector4.zero;
            importer.SetTextureSettings(settings);
        }

        private static Dictionary<string, Vector4> LoadBorders()
        {
            var result = new Dictionary<string, Vector4>();
            string path = Path.Combine(Folder, BordersFile);
            if (!File.Exists(path)) return result;
            // 形式: { "name": [l, b, r, t], ... }（JsonUtility は辞書を読めないので手で読む）
            string text = File.ReadAllText(path);
            int i = 0;
            while (true)
            {
                int q0 = text.IndexOf('"', i);
                if (q0 < 0) break;
                int q1 = text.IndexOf('"', q0 + 1);
                int a0 = text.IndexOf('[', q1);
                int a1 = text.IndexOf(']', a0);
                if (q1 < 0 || a0 < 0 || a1 < 0) break;
                string key = text.Substring(q0 + 1, q1 - q0 - 1);
                var parts = text.Substring(a0 + 1, a1 - a0 - 1).Split(',');
                if (parts.Length == 4)
                {
                    result[key] = new Vector4(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]), float.Parse(parts[3]));
                }

                i = a1 + 1;
            }

            return result;
        }
    }
}

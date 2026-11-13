using UnityEditor;

namespace NagaRace.EditorTools
{
    /// <summary>
    /// Blender で作ったモデル（Assets/NagaRace/Art/Models/ 以下の FBX）の読み込み設定をそろえる。
    /// 色は頂点カラーで、マテリアルはゲーム側（CharacterSoft / VertexColorLit）を使うので FBX のマテリアルは取り込まない。
    /// 正式キャラは葉の模様（Q-41）を頂点カラーに重ねるため Read/Write を有効にする。
    /// </summary>
    public sealed class ModelImportSettings : AssetPostprocessor
    {
        private const string ModelFolder = "Assets/NagaRace/Art/Models/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelFolder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            // キャラは骨とアニメーション（Idle / Walk / Happy / Hurt）を持つ。背景は動かない
            bool character = assetPath.StartsWith(ModelFolder + "Characters/");
            importer.importAnimation = character;
            importer.animationType = character ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (character) importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.isReadable = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.generateSecondaryUV = false;
            importer.addCollider = false;
            importer.bakeAxisConversion = true;
        }

        /// <summary>キャラの焼いた色（A は葉脈のマスクで、透明ではない）。</summary>
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ModelFolder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}

using System.Collections.Generic;
using NagaRace.Presentation.App;
using NagaRace.Presentation.Main;
using NagaRace.Presentation.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NagaRace.EditorTools
{
    /// <summary>
    /// UI 素材の一覧（Art/UiArt.asset）を Art/Textures/UI の PNG から作り直し、Main / Race シーンへ設定する。
    /// メニュー: NagaRace / Setup / Apply UI Art
    /// バッチ: -executeMethod NagaRace.EditorTools.UiArtSetup.BatchApply
    /// </summary>
    public static class UiArtSetup
    {
        public const string CatalogPath = "Assets/NagaRace/Art/UiArt.asset";
        private const string MainScenePath = "Assets/NagaRace/Scenes/Main.unity";
        private const string RaceScenePath = "Assets/NagaRace/Scenes/Race.unity";
        private const string TrainingFolder = UiArtImporter.Folder + "/Training";
        private const string IconFolder = UiArtImporter.Folder + "/Icons";
        private const string BrushFontPath = "Assets/NagaRace/Art/Fonts/YujiSyuku-Regular.ttf";

        private static readonly string[] Weather = { "weather_sunny", "weather_cloudy", "weather_rain", "weather_heavy_rain", "weather_wind", "weather_typhoon" };
        private static readonly string[] Risk = { "risk_safe", "risk_caution", "risk_danger", "risk_extreme" };
        private static readonly string[] Grade = { "grade_debut", "grade_local", "grade_graded", "grade_g1", "grade_mhr" };
        private static readonly string[] Wound = { "wound_0", "wound_1", "wound_2", "wound_3", "wound_4" };

        [MenuItem("NagaRace/Setup/Apply UI Art")]
        public static void Apply()
        {
            var catalog = EnsureCatalog();
            AssignToScene(MainScenePath, catalog);
            AssignToScene(RaceScenePath, catalog);
        }

        public static void BatchApply()
        {
            AssetDatabase.Refresh();
            Apply();
            AssetDatabase.SaveAssets();
        }

        /// <summary>一覧を作る（あれば中身だけ更新）。</summary>
        public static UiArtCatalog EnsureCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<UiArtCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<UiArtCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            var so = new SerializedObject(catalog);
            Set(so, "_rounded", "rounded");
            Set(so, "_roundedSmall", "rounded_small");
            Set(so, "_card", "card");
            Set(so, "_glass", "glass");
            Set(so, "_glassRim", "glass_rim");
            Set(so, "_buttonFill", "button_fill");
            Set(so, "_buttonFrame", "button_frame");
            Set(so, "_buttonFrameLight", "button_frame_light");
            Set(so, "_pill", "pill");
            Set(so, "_tab", "tab");
            Set(so, "_bubble", "bubble");
            Set(so, "_bubbleTail", "bubble_tail");
            Set(so, "_minimapFrame", "minimap_frame");
            Set(so, "_clock", "clock");
            Set(so, "_rankSlot", "rank_slot");
            Set(so, "_rankSlotBack", "rank_slot_back");
            Set(so, "_medalGold", "medal_gold");
            Set(so, "_medalSilver", "medal_silver");
            Set(so, "_medalBronze", "medal_bronze");
            Set(so, "_medalPlain", "medal_plain");
            Set(so, "_furnaceRing", "furnace_ring");
            Set(so, "_furnaceCore", "furnace_core");
            Set(so, "_furnaceGloss", "furnace_gloss");
            Set(so, "_furnaceEmblem", "furnace_emblem");
            Set(so, "_furnacePlate", "furnace_plate");
            Set(so, "_laurel", "laurel");
            // 【2026-11-27】ユーザー提供のロゴ（art_reference/ロゴ/rogo.png を切り抜き）。白・黒の版は ui_logo_white / ui_logo_black
            Set(so, "_logo", "logo_brand");
            Set(so, "_koishi", "koishi");
            Set(so, "_navHome", "nav_home");
            Set(so, "_navTraining", "nav_training");
            Set(so, "_navTournament", "nav_tournament");
            Set(so, "_navLeaf", "nav_leaf");
            Set(so, "_navTree", "nav_tree");
            SetArray(so, "_weather", Weather);
            SetArray(so, "_risk", Risk);
            SetArray(so, "_grade", Grade);
            SetArray(so, "_wound", Wound);
            SetNamed(so, "_training", TrainingFolder, "train_");
            SetNamed(so, "_icons", IconFolder, "icon_");
            Set(so, "_washi", "washi");
            Set(so, "_seigaiha", "seigaiha");
            Set(so, "_brushBand", "brush_band");
            Set(so, "_hanko", "hanko");
            Set(so, "_cardWafu", "card_wafu");
            Set(so, "_asanoha", "asanoha");
            Set(so, "_cardGlass", "card_glass");
            so.FindProperty("_brushFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(BrushFontPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        private static void AssignToScene(string path, UiArtCatalog catalog)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool changed = false;
            // シーンを開くと使っていないアセットが読み込みから外れるので、開き直したあとで読み直す
            catalog = AssetDatabase.LoadAssetAtPath<UiArtCatalog>(CatalogPath);
            foreach (var boot in Object.FindObjectsByType<AppBootstrap>(FindObjectsSortMode.None)) changed |= SetField(boot, catalog);
            foreach (var presenter in Object.FindObjectsByType<RacePresenter>(FindObjectsSortMode.None)) changed |= SetField(presenter, catalog);
            Debug.Log($"[NagaRace] UI 素材を {path} に設定: {(changed ? "更新" : "変更なし")}");
            if (changed) EditorSceneManager.SaveScene(scene);
        }

        /// <summary>シーンを作り直すとき（ProjectBootstrap）用: コンポーネントに一覧を設定する。</summary>
        public static bool SetField(Object target, UiArtCatalog catalog)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty("_uiArt");
            if (property == null)
            {
                Debug.LogWarning($"[NagaRace] {target.GetType().Name} に _uiArt がありません");
                return false;
            }

            if (property.objectReferenceValue == catalog) return false;
            property.objectReferenceValue = catalog;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static Sprite Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{UiArtImporter.Folder}/ui_{name}.png");
        }

        private static void Set(SerializedObject so, string field, string name)
        {
            so.FindProperty(field).objectReferenceValue = Load(name);
        }

        /// <summary>
        /// フォルダの &lt;prefix&gt;&lt;id&gt;.png を id ごとに並べる。
        /// ならしの絵: Training/train_&lt;id&gt;.png（Tools/blender/make_training_cards.py）/ アイコン: Icons/icon_&lt;id&gt;.png（tools/make_ui_wafu.py）
        /// </summary>
        private static void SetNamed(SerializedObject so, string field, string folder, string prefix)
        {
            var sprites = new List<(string id, Sprite sprite)>();
            if (!AssetDatabase.IsValidFolder(folder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (!name.StartsWith(prefix)) continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null) sprites.Add((name.Substring(prefix.Length), sprite));
            }

            sprites.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            var property = so.FindProperty(field);
            property.arraySize = sprites.Count;
            for (int i = 0; i < sprites.Count; i++)
            {
                var element = property.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("_id").stringValue = sprites[i].id;
                element.FindPropertyRelative("_sprite").objectReferenceValue = sprites[i].sprite;
            }
        }

        private static void SetArray(SerializedObject so, string field, string[] names)
        {
            var property = so.FindProperty(field);
            property.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = Load(names[i]);
            }
        }
    }
}

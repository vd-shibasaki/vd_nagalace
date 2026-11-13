using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NagaRace.Presentation.Environment;
using NagaRace.Presentation.Main;
using NagaRace.Presentation.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NagaRace.EditorTools
{
    /// <summary>
    /// 背景モジュールの一覧（Art/Models/Environment/EnvironmentArt.asset）を env_*.fbx から作り直し、Main / Race シーンへ設定する。
    /// env_&lt;key&gt;.fbx と env_&lt;key&gt;_&lt;番号&gt;.fbx は同じ key の見た目違いになる（例: env_rock_0〜2 → "rock"）。
    /// メニュー: NagaRace / Setup / Apply Environment Art
    /// バッチ: -executeMethod NagaRace.EditorTools.EnvironmentArtSetup.BatchApply
    /// </summary>
    public static class EnvironmentArtSetup
    {
        public const string ModelFolder = "Assets/NagaRace/Art/Models/Environment";
        public const string CatalogPath = ModelFolder + "/EnvironmentArt.asset";
        private const string MainScenePath = "Assets/NagaRace/Scenes/Main.unity";
        private const string RaceScenePath = "Assets/NagaRace/Scenes/Race.unity";

        [MenuItem("NagaRace/Setup/Apply Environment Art")]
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

        /// <summary>一覧を作る（あれば中身だけ更新）。モデルが1つもなければ空の一覧（仮の形のまま）。</summary>
        public static EnvironmentArtCatalog EnsureCatalog()
        {
            if (!AssetDatabase.IsValidFolder(ModelFolder))
            {
                Directory.CreateDirectory(ModelFolder);
                AssetDatabase.Refresh();
            }

            var catalog = AssetDatabase.LoadAssetAtPath<EnvironmentArtCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<EnvironmentArtCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            var groups = new SortedDictionary<string, List<(string name, Mesh mesh)>>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model env_", new[] { ModelFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                if (!name.StartsWith("env_")) continue;
                var mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
                if (mesh == null) continue;
                string key = Regex.Replace(name.Substring(4), "_[0-9]+$", "");
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<(string, Mesh)>();
                list.Add((name, mesh));
            }

            var entries = new List<EnvironmentArtCatalog.Entry>();
            foreach (var pair in groups)
            {
                var meshes = pair.Value.OrderBy(v => v.name, System.StringComparer.Ordinal).Select(v => v.mesh).ToList();
                entries.Add(new EnvironmentArtCatalog.Entry(pair.Key, meshes));
            }

            catalog.SetEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[NagaRace] 背景モジュール: {entries.Count} 種（{string.Join(", ", groups.Keys)}）");
            return catalog;
        }

        private static void AssignToScene(string path, EnvironmentArtCatalog catalog)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            // シーンを開くと使われていない読み込み済みのアセットが解放されるので、開いた後に読み直す
            catalog = AssetDatabase.LoadAssetAtPath<EnvironmentArtCatalog>(CatalogPath);
            bool changed = false;
            foreach (var boot in Object.FindObjectsByType<AppBootstrap>(FindObjectsSortMode.None)) changed |= SetField(boot, catalog);
            foreach (var presenter in Object.FindObjectsByType<RacePresenter>(FindObjectsSortMode.None)) changed |= SetField(presenter, catalog);
            if (changed) EditorSceneManager.SaveScene(scene);
        }

        /// <summary>シーンを作り直すとき（ProjectBootstrap）用: コンポーネントに一覧を設定する。</summary>
        public static bool SetField(Object target, EnvironmentArtCatalog catalog)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty("_environmentArt");
            if (property == null || property.objectReferenceValue == catalog) return false;
            property.objectReferenceValue = catalog;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}

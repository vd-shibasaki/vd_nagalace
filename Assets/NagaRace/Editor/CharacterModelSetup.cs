using System.Linq;
using NagaRace.Presentation.Characters;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace NagaRace.EditorTools
{
    /// <summary>
    /// Blender で書き出した正式キャラ（Art/Models/Characters/chr_&lt;key&gt;.fbx）と舟（chr_boat.fbx）を、
    /// 見た目の一覧（CharacterVisuals.asset）に登録する。モデルがない key は仮モデルのまま。
    /// メニュー: NagaRace / Setup / Register Character Models
    /// バッチ: -executeMethod NagaRace.EditorTools.CharacterModelSetup.BatchApply
    /// </summary>
    public static class CharacterModelSetup
    {
        private const string CatalogPath = "Assets/NagaRace/Art/Characters/CharacterVisuals.asset";
        private const string ModelFolder = "Assets/NagaRace/Art/Models/Characters";
        private const string MaterialPath = "Assets/NagaRace/Art/Materials/Character.mat";
        private const string ShaderName = "NagaRace/CharacterSoft";

        /// <summary>正式モデルの大きさの倍率（仮モデルの体の大きさ・参考画像の舟との比に合わせる）。</summary>
        private const float DefaultModelScale = 1.5f;

        [MenuItem("NagaRace/Setup/Register Character Models")]
        public static void Apply()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterVisualCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[NagaRace] 見た目の一覧がありません: {CatalogPath}");
                return;
            }

            var material = EnsureMaterial();
            var so = new SerializedObject(catalog);
            so.FindProperty("_modelMaterial").objectReferenceValue = material;
            so.FindProperty("_boatModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/chr_boat.fbx");
            var looks = so.FindProperty("_looks");
            for (int i = 0; i < looks.arraySize; i++)
            {
                var look = looks.GetArrayElementAtIndex(i);
                string key = look.FindPropertyRelative("_key").stringValue;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/chr_{key}.fbx");
                look.FindPropertyRelative("_model").objectReferenceValue = model;
                look.FindPropertyRelative("_modelTexture").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelFolder}/tex_{key}.png");
                look.FindPropertyRelative("_motion").objectReferenceValue = model != null ? SetupMotion(key) : null;
                var scale = look.FindPropertyRelative("_modelScale");
                if (scale.floatValue <= 0f || Mathf.Approximately(scale.floatValue, 1f)) scale.floatValue = DefaultModelScale;
                Debug.Log($"[NagaRace] {key}: {(model != null ? Describe(model) : "モデルなし（仮モデル）")}");
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        /// <summary>ループする動き（ほかは1回で終わって Idle に戻る）。</summary>
        private static readonly string[] LoopMotions = { "Idle", "Walk", "Bask", "Brace", "Paddle", "Charge", "Sleep" };

        /// <summary>1回で終わったあと、最後の形のまま止まる動き（待機へ戻さない）。</summary>
        private static readonly string[] HoldMotions = { "Tired" };

        /// <summary>
        /// FBX のアニメーション（Blender の動きの名前は "Armature|Walk" のように付く）を CharacterMotion と同じ名前（Idle / Walk / Happy / Hurt / ならしの動き）にそろえ、
        /// ループを設定して、キャラごとの Animator Controller（chr_&lt;key&gt;.controller）を作る。骨のないモデルは null。
        /// </summary>
        private static RuntimeAnimatorController SetupMotion(string key)
        {
            string modelPath = $"{ModelFolder}/chr_{key}.fbx";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null) return null;
            var defaults = importer.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0) return null;
            var clips = defaults.Select(c =>
            {
                string name = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                c.name = name;
                c.loopTime = LoopMotions.Contains(name);
                c.loopPose = false;
                return c;
            }).ToArray();
            bool changed = importer.clipAnimations.Length != clips.Length ||
                           importer.clipAnimations.Select(c => c.name + c.loopTime).SequenceEqual(clips.Select(c => c.name + c.loopTime)) == false;
            if (changed)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }

            var animations = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
            string controllerPath = $"{ModelFolder}/chr_{key}.controller";
            AssetDatabase.DeleteAsset(controllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            AnimatorState idle = null;
            foreach (var name in System.Enum.GetNames(typeof(NagaRace.Presentation.Characters.CharacterMotion)))
            {
                var clip = animations.FirstOrDefault(c => c.name == name);
                if (clip == null) continue;
                var state = machine.AddState(name);
                state.motion = clip;
                if (name == "Idle") idle = state;
            }

            if (idle != null)
            {
                machine.defaultState = idle;
                // 1回で終わる動きは、最後まで行ったら待機へ戻る
                foreach (var child in machine.states)
                {
                    if (LoopMotions.Contains(child.state.name) || HoldMotions.Contains(child.state.name)) continue;
                    var back = child.state.AddTransition(idle);
                    back.hasExitTime = true;
                    back.exitTime = 0.95f;
                    back.duration = 0.15f;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[NagaRace] {key}: 動き {string.Join(", ", animations.Select(c => $"{c.name}({c.length:F1}s{(c.isLooping ? " ループ" : "")})"))}");
            return controller;
        }

        public static void BatchApply()
        {
            AssetDatabase.Refresh();
            Apply();
        }

        private static Material EnsureMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) return material;
            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[NagaRace] シェーダーが見つかりません: {ShaderName}");
                return null;
            }

            material = new Material(shader) { name = "Character", enableInstancing = true };
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        /// <summary>向きの確認用: 子メッシュの大きさと、顔の曲面の中心（+Z 側にあれば正しい）。</summary>
        private static string Describe(GameObject model)
        {
            var text = "";
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = filter.sharedMesh.bounds;
                var center = filter.transform.localRotation * Vector3.Scale(b.center, filter.transform.localScale) + filter.transform.localPosition;
                var size = filter.transform.localRotation * Vector3.Scale(b.size, filter.transform.localScale);
                text += $"{filter.name} tris={filter.sharedMesh.triangles.Length / 3} center={center:F2} size={size:F2}; ";
                if (filter.name.StartsWith("Face"))
                {
                    // 左右の確認: uv の u = 0 の側は、正面（+Z）から見て左（+X）にあるべき
                    var mesh = filter.sharedMesh;
                    var uvs = mesh.uv;
                    var vs = mesh.vertices;
                    float leftX = 0f;
                    for (int i = 0; i < uvs.Length; i++) if (uvs[i].x < 0.01f) leftX += vs[i].x;
                    text += $"u0の側のx={leftX:F2}（正なら正しい）; ";
                }
            }

            return text;
        }
    }
}

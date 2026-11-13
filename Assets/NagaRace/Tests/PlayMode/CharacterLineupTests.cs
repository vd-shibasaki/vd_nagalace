using System.Linq;
using System.Collections;
using System.Reflection;
using NagaRace.Presentation.Characters;
using NagaRace.Presentation.Race;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NagaRace.Tests.PlayMode
{
    /// <summary>
    /// 目視確認用: 見た目の一覧の全キャラを舟に乗せて横一列に並べ、正面・斜め・後ろから撮る（正式モデルの確認）。
    /// NAGARACE_SCREENSHOT_DIR を設定し、描画ありで実行したときだけ撮る。
    /// </summary>
    public sealed class CharacterLineupTests
    {
        [UnityTest]
        public IEnumerator キャラ一覧のスクリーンショットを保存する()
        {
            if (!ScreenshotUtil.Enabled) Assert.Ignore("NAGARACE_SCREENSHOT_DIR 未設定、またはグラフィックスなしのためスキップ");

            System.IO.Directory.CreateDirectory(ScreenshotUtil.Directory);
            yield return SceneManager.LoadSceneAsync("Race");
            yield return null;
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            Assert.IsNotNull(presenter);
            var catalog = Field<CharacterVisualCatalog>(presenter, "_characters");
            var materials = new CharacterMaterials(Field<Material>(presenter, "_racerMaterial"), Field<Material>(presenter, "_leafMaterial"),
                Field<Material>(presenter, "_faceMaterial"), catalog);
            foreach (var controller in Object.FindObjectsByType<RaceCameraController>(FindObjectsSortMode.None)) controller.enabled = false;
            presenter.enabled = false;

            // 川の上空に並べる（背景は空）
            var origin = new Vector3(0f, 300f, 0f);
            var looks = catalog.Looks;
            const float spacing = 2.3f;
            var views = new RacerView[looks.Count];
            for (int i = 0; i < looks.Count; i++)
            {
                views[i] = RacerView.Create(looks[i].Key, looks[i], looks[i].Leaf, false, materials, null, i);
                views[i].SetPose(origin + Vector3.right * ((i - (looks.Count - 1) * 0.5f) * spacing), Vector3.back);
            }

            var camera = Camera.main;
            float width = spacing * looks.Count;
            yield return Shoot(camera, origin, views, new Vector3(0f, 1.4f, -width * 0.62f), "lineup_front", 0f);
            yield return Shoot(camera, origin, views, new Vector3(-width * 0.35f, 2.6f, -width * 0.5f), "lineup_q34", 0f);
            foreach (var v in views) v.Rig.FaceCameraAmount = 0f;
            yield return Shoot(camera, origin, views, new Vector3(0f, 2.4f, width * 0.62f), "lineup_back", 0f);
            foreach (var v in views) v.Rig.FaceCameraAmount = 0.72f;

            // 寄り: 1体ずつ
            for (int i = 0; i < looks.Count; i++)
            {
                var p = views[i].transform.position;
                camera.transform.position = p + new Vector3(0.9f, 1.4f, -3.6f);
                camera.transform.LookAt(p + Vector3.up * 0.75f);
                foreach (var v in views) v.Rig.SetCamera(camera);
                yield return new WaitForSeconds(0.6f);
                ScreenshotUtil.Render(camera, new Canvas[0], 900, 900, System.IO.Path.Combine(ScreenshotUtil.Directory, $"lineup_close_{looks[i].Key}.png"));
            }
        }

        /// <summary>目視確認用: 骨の動きがあるキャラの、歩き・よろこび・いたた（最初のキャラはならしの動きも）を数コマずつ撮る。</summary>
        [UnityTest]
        public IEnumerator キャラの動きのスクリーンショットを保存する()
        {
            if (!ScreenshotUtil.Enabled) Assert.Ignore("NAGARACE_SCREENSHOT_DIR 未設定、またはグラフィックスなしのためスキップ");

            System.IO.Directory.CreateDirectory(ScreenshotUtil.Directory);
            yield return SceneManager.LoadSceneAsync("Race");
            yield return null;
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            var catalog = Field<CharacterVisualCatalog>(presenter, "_characters");
            var materials = new CharacterMaterials(Field<Material>(presenter, "_racerMaterial"), Field<Material>(presenter, "_leafMaterial"),
                Field<Material>(presenter, "_faceMaterial"), catalog);
            foreach (var controller in Object.FindObjectsByType<RaceCameraController>(FindObjectsSortMode.None)) controller.enabled = false;
            presenter.enabled = false;
            var camera = Camera.main;
            var origin = new Vector3(0f, 300f, 0f);
            foreach (var look in catalog.Looks)
            {
                if (look.Motion == null) continue;
                var root = new GameObject(look.Key).transform;
                root.position = origin;
                root.rotation = Quaternion.LookRotation(Vector3.back);
                var rig = CharacterRig.Create(root, look, look.Leaf, materials, 0);
                rig.transform.localScale *= look.ModelScale > 0 ? 1f : 1f;
                rig.FaceCameraAmount = 0f;
                camera.transform.position = origin + new Vector3(1.6f, 1.2f, -3.2f);
                camera.transform.LookAt(origin + Vector3.up * 0.7f);
                rig.SetCamera(camera);
                // ならしの動きは数が多いので、最初のキャラだけ撮る
                bool first = look == catalog.Looks.First(l => l.Motion != null);
                var motions = first
                    ? (CharacterMotion[])System.Enum.GetValues(typeof(CharacterMotion))
                    : new[] { CharacterMotion.Walk, CharacterMotion.Happy, CharacterMotion.Hurt };
                foreach (var motion in motions)
                {
                    if (motion == CharacterMotion.Idle) continue;
                    // ループの動きはつなぎを待ってから撮る。1回の動きは頭から撮る
                    rig.PlayMotion(CharacterMotion.Idle);
                    yield return new WaitForSeconds(0.2f);
                    rig.PlayMotion(motion);
                    yield return new WaitForSeconds(0.3f);
                    for (int i = 0; i < 4; i++)
                    {
                        ScreenshotUtil.Render(camera, new Canvas[0], 480, 480,
                            System.IO.Path.Combine(ScreenshotUtil.Directory, $"motion_{look.Key}_{motion}_{i}.png"));
                        yield return new WaitForSeconds(motion == CharacterMotion.Walk ? 0.2f : 0.17f);
                    }
                }

                Object.Destroy(root.gameObject);
            }
        }

        private static IEnumerator Shoot(Camera camera, Vector3 origin, RacerView[] views, Vector3 offset, string name, float _)
        {
            camera.transform.position = origin + offset;
            camera.transform.LookAt(origin + Vector3.up * 0.8f);
            foreach (var v in views) v.Rig.SetCamera(camera);
            yield return new WaitForSeconds(0.8f);
            ScreenshotUtil.Render(camera, new Canvas[0], 1800, 700, System.IO.Path.Combine(ScreenshotUtil.Directory, name + ".png"));
        }

        private static T Field<T>(object target, string name) where T : class
        {
            var field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            return field?.GetValue(target) as T;
        }
    }
}

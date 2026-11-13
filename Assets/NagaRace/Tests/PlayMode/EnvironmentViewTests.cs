using System;
using System.Collections;
using System.IO;
using NagaRace.Presentation.Race;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NagaRace.Tests.PlayMode
{
    /// <summary>
    /// 目視確認用: 川辺の見せ場（回る水車・滝）を、レースのカメラとは別のカメラで撮る。
    /// NAGARACE_SCREENSHOT_DIR を設定し、描画ありで実行したときだけ撮る。NAGARACE_SCREENSHOT_COURSES で川を絞れる。
    /// </summary>
    public class EnvironmentViewTests
    {
        [UnitySetUp]
        public IEnumerator LoadRaceScene()
        {
            Time.captureDeltaTime = 1f / 30f;
            SceneManager.LoadScene("Race");
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator ResetTime()
        {
            Time.captureDeltaTime = 0f;
            yield return null;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator 見せ場のスクリーンショットを保存する()
        {
            string dir = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.Ignore("NAGARACE_SCREENSHOT_DIR 未設定、またはグラフィックスなしのためスキップ");
            }

            Directory.CreateDirectory(dir);
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            string only = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_COURSES");
            var camera = new GameObject("ShowpieceCamera").AddComponent<Camera>();
            camera.fieldOfView = 50f;
            camera.farClipPlane = 1600f;
            camera.clearFlags = CameraClearFlags.Skybox;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            camera.enabled = false;

            for (int course = 0; course < presenter.CourseIds.Count; course++)
            {
                string id = presenter.CourseIds[course];
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), id) < 0) continue;
                presenter.StartRace(course, 3);
                for (int i = 0; i < 10; i++) yield return null;

                int n = 0;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    if (t.name != "waterwheel" && t.name != "Waterfall") continue;
                    var bounds = t.GetComponent<Renderer>().bounds;
                    var center = bounds.center;
                    // 川の側の少し上から見る（水車は軸の -X 側、滝は +Z 側が川）
                    var front = t.name == "waterwheel" ? -t.right : t.forward;
                    front.y = 0f;
                    if (front.sqrMagnitude < 1e-4f) front = Vector3.forward;
                    camera.transform.position = center + front.normalized * 14f + Vector3.up * 3.5f + Vector3.Cross(Vector3.up, front.normalized) * 5f;
                    camera.transform.LookAt(center);
                    ScreenshotUtil.Render(camera, Array.Empty<Canvas>(), 1280, 720, Path.Combine(dir, $"{id}_show_{t.name}_{n++}.png"));
                }
            }

            Object.Destroy(camera.gameObject);
        }
    }
}

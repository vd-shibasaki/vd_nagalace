using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NagaRace.Tests.PlayMode
{
    /// <summary>目視確認用: メインカメラと全 Canvas を RenderTexture に描いて PNG 保存する。</summary>
    internal static class ScreenshotUtil
    {
        public static string Directory => System.Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_DIR");

        public static bool Enabled =>
            !string.IsNullOrEmpty(Directory) && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        /// <summary>NAGARACE_SCREENSHOT_169=1 なら 16:9 だけ撮る（見た目の調整を早く回すため）。</summary>
        public static bool WideOnly => System.Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_169") == "1";

        /// <summary>16:9 に加えて、狭い画面（4:3）と横長の画面（21:9）でも撮る（重なりの確認用）。</summary>
        public static void Capture(string name)
        {
            if (!Enabled) return;
            Capture(name, 1600, 900);
            if (!WideOnly)
            {
                Capture(name + "_4x3", 1440, 1080);
                Capture(name + "_21x9", 2100, 900);
            }

            Rescale();
        }

        /// <summary>演出の途中で撮らないように終わらせる。</summary>
        private static void SkipTransitions()
        {
            foreach (var ui in Object.FindObjectsByType<NagaRace.Presentation.Main.MainUi>(FindObjectsSortMode.None)) ui.SkipTransitions();
        }

        /// <summary>CanvasScaler を今の描画先の大きさで計算し直す（OnEnable で再計算される）。</summary>
        public static void Rescale()
        {
            foreach (var adaptive in Object.FindObjectsByType<NagaRace.Presentation.App.AdaptiveCanvasScaler>(FindObjectsSortMode.None)) adaptive.Apply(force: true);
            foreach (var scaler in Object.FindObjectsByType<UnityEngine.UI.CanvasScaler>(FindObjectsSortMode.None))
            {
                scaler.enabled = false;
                scaler.enabled = true;
            }

            Canvas.ForceUpdateCanvases();
        }

        public static void Capture(string name, int width, int height)
        {
            if (!Enabled) return;
            SkipTransitions();
            System.IO.Directory.CreateDirectory(Directory);
            var canvases = new List<Canvas>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.isRootCanvas) canvases.Add(canvas);
            }

            // 育成画面のカメラは描画先の縦横比に合わせて向きを決め直す
            Render(Camera.main, canvases, width, height, Path.Combine(Directory, name + ".png"), ApplyStageCamera);
            ApplyStageCamera();
        }

        private static void ApplyStageCamera()
        {
            foreach (var stage in Object.FindObjectsByType<NagaRace.Presentation.Main.HomeStage>(FindObjectsSortMode.None)) stage.ApplyCamera();
        }

        /// <summary>
        /// 3D をカメラで描いたあと、UI を別のカメラで上から描いて PNG にする。
        /// 実際の画面（Overlay の Canvas）と同じく、UI にはポストエフェクト（トーンマップ・ブルーム・アンチエイリアス）をかけない
        /// （かけると白いパネルが灰色に、文字がぼやけて写り、見た目の確認にならない）。
        /// </summary>
        public static void Render(Camera camera, IList<Canvas> canvases, int width, int height, string path, System.Action beforeRender = null)
        {
            const int UiLayer = 5;
            var rt = new RenderTexture(width, height, 24);
            var uiCamera = new GameObject("ScreenshotUiCamera").AddComponent<Camera>();
            uiCamera.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            uiCamera.cullingMask = 1 << UiLayer;
            uiCamera.nearClipPlane = 0.1f;
            uiCamera.fieldOfView = camera.fieldOfView;
            // UI だけを透明の背景に描き、あとで 3D の絵に重ねる（UI にはポストエフェクトをかけない）
            uiCamera.clearFlags = CameraClearFlags.SolidColor;
            uiCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            var uiRt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            uiCamera.targetTexture = uiRt;
            var uiData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(uiCamera);
            uiData.renderPostProcessing = false;
            uiData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;

            var states = new List<(Canvas canvas, RenderMode mode, Camera camera, float plane)>();
            var layers = new List<(GameObject go, int layer)>();
            foreach (var canvas in canvases)
            {
                states.Add((canvas, canvas.renderMode, canvas.worldCamera, canvas.planeDistance));
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCamera;
                canvas.planeDistance = 1f + canvas.sortingOrder * -0.01f + 0.5f;
                foreach (var t in canvas.GetComponentsInChildren<Transform>(true))
                {
                    layers.Add((t.gameObject, t.gameObject.layer));
                    t.gameObject.layer = UiLayer;
                }
            }

            int mask = camera.cullingMask;
            camera.cullingMask &= ~(1 << UiLayer);
            camera.targetTexture = rt;
            Rescale();
            beforeRender?.Invoke();
            // 撮影は実際の画面より大きい解像度で描くので、中身の変わらない文字は小さい解像度の字のまま引き伸ばされてにじむ。
            // 全部の文字を今の拡大率で描き直してから撮る（実機は解像度が変わらないので起きない）
            foreach (var canvas in canvases)
            {
                foreach (var text in canvas.GetComponentsInChildren<UnityEngine.UI.Text>(true)) text.SetAllDirty();
            }

            Canvas.ForceUpdateCanvases();
            Canvas.ForceUpdateCanvases();
            camera.Render();
            uiCamera.Render();

            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = uiRt;
            var ui = new Texture2D(width, height, TextureFormat.RGBA32, false);
            ui.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = previous;

            // UI は乗算済みアルファ（UI/Default は Blend One OneMinusSrcAlpha）: 結果 = UI + 3D × (1 - UI のアルファ)
            var a = texture.GetPixels32();
            var u = ui.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                int inv = 255 - u[i].a;
                a[i] = new Color32(
                    (byte)Mathf.Min(255, u[i].r + a[i].r * inv / 255),
                    (byte)Mathf.Min(255, u[i].g + a[i].g * inv / 255),
                    (byte)Mathf.Min(255, u[i].b + a[i].b * inv / 255),
                    255);
            }

            texture.SetPixels32(a);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.Destroy(ui);
            uiRt.Release();
            Object.Destroy(uiRt);

            camera.targetTexture = null;
            camera.cullingMask = mask;
            foreach (var (go, layer) in layers) if (go != null) go.layer = layer;
            foreach (var (canvas, mode, worldCamera, plane) in states)
            {
                canvas.renderMode = mode;
                canvas.worldCamera = worldCamera;
                canvas.planeDistance = plane;
            }

            Rescale();
            Object.Destroy(uiCamera.gameObject);
            Object.Destroy(texture);
            rt.Release();
            Object.Destroy(rt);
        }
    }
}

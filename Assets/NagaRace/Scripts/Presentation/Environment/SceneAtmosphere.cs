using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 空・霧・環境光・太陽・ポストエフェクトをまとめて整える（06 §12「背景」）。
    /// 晴れた午前の川辺。遠くは霞ませて奥行きを出し、光はやわらかく、色は少しだけ鮮やかに。
    /// </summary>
    public static class SceneAtmosphere
    {
        public static readonly Color Horizon = new Color(0.84f, 0.91f, 0.96f);
        private static Volume _volume;

        public static void Apply(Camera camera, Material skyMaterial, float fogStart = 180f, float fogEnd = 950f)
        {
            if (skyMaterial != null)
            {
                RenderSettings.skybox = skyMaterial;
                if (camera != null) camera.clearFlags = CameraClearFlags.Skybox;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogColor = Horizon;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.75f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.68f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.40f, 0.33f);

            ConfigureSun();

            if (camera != null)
            {
                camera.farClipPlane = Mathf.Max(camera.farClipPlane, 1600f);
                var data = camera.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = true;
                    data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    data.antialiasingQuality = AntialiasingQuality.Medium;
                }
            }

            EnsureVolume();
        }

        private static void ConfigureSun()
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (light.type == LightType.Directional)
                    {
                        sun = light;
                        break;
                    }
                }
            }

            if (sun == null)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // 斜め後ろからの午前の光。影はやわらかく、真っ黒にしない
            sun.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.7f;
            RenderSettings.sun = sun;
        }

        private static void EnsureVolume()
        {
            if (_volume != null) return;

            var go = new GameObject("PostEffects");
            Object.DontDestroyOnLoad(go);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var bloom = profile.Add<Bloom>(true);
            // 明るい所（葉脈炉の光・日の照り返し）だけをにじませる。草地まで光らせると全体が白く霞む
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.65f);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0f);
            color.contrast.Override(14f);
            color.saturation.Override(18f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.5f);

            _volume.sharedProfile = profile;
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 空・霧・環境光・太陽・ポストエフェクトをまとめて整える（06 §12「背景」）。
    /// 晴れた午前の川辺。空は澄んだ青、霧は遠くだけ。光はやわらかく少し暖かく、色は鮮やかに（art_reference の明るい絵本の色）。
    /// </summary>
    public static class SceneAtmosphere
    {
        public static readonly Color Horizon = new Color(0.80f, 0.90f, 0.99f);
        private static Volume _volume;

        public static void Apply(Camera camera, Material skyMaterial, float fogStart = 260f, float fogEnd = 1300f)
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
                EnvironmentArt.ConfigureCamera(camera);
                var data = camera.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = true;
                    data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    data.antialiasingQuality = AntialiasingQuality.Medium;
                }
            }

            EnsureVolume();
            // 色調は毎回昼の基本に戻す（レースの夜・雨の色調がホームへ残らないように）
            SetGrade(0.1f, 26f, Color.white);
        }

        /// <summary>【2026-11-27】色調（露出・彩度・色の重ね）を変える（RaceSkyLook の時間帯・天気）。</summary>
        public static void SetGrade(float exposure, float saturation, Color filter)
        {
            EnsureVolume();
            if (_volume == null || _volume.sharedProfile == null) return;
            if (_volume.sharedProfile.TryGet<ColorAdjustments>(out var color))
            {
                color.postExposure.Override(exposure);
                color.saturation.Override(saturation);
                color.colorFilter.Override(filter);
            }
        }

        /// <summary>
        /// 日の向きを、toLight（照らす物から日へ向かう向き）に変える。リザルトでキャラの顔を正面から照らすため。
        /// 次に Apply を呼ぶと元の午前の光へ戻る。
        /// </summary>
        public static void LightFrom(Vector3 toLight)
        {
            var sun = RenderSettings.sun;
            if (sun == null || toLight.sqrMagnitude < 1e-4f) return;
            sun.transform.rotation = Quaternion.LookRotation(-toLight.normalized, Vector3.up);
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
            sun.intensity = 1.35f;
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
            color.postExposure.Override(0.1f);
            color.contrast.Override(14f);
            color.saturation.Override(26f);

            // 日なたはほんのり暖かく、陰はほんのり青く（絵本のような空気感。全体が灰色っぽく沈まないように）
            var white = profile.Add<WhiteBalance>(true);
            white.temperature.Override(9f);
            var tones = profile.Add<ShadowsMidtonesHighlights>(true);
            tones.shadows.Override(new Vector4(0.95f, 0.99f, 1.08f, 0f));
            tones.highlights.Override(new Vector4(1.04f, 1.01f, 0.95f, 0f));

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.5f);

            _volume.sharedProfile = profile;
        }
    }
}

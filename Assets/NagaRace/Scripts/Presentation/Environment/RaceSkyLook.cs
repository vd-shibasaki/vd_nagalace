using NagaRace.Domain.Race;
using NagaRace.Domain.Tournament;
using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 【2026-11-27】レース場の時間帯（早朝・昼・夕方・夜）と天気（晴れ〜台風）の見た目。勝敗には関わらない。
    /// SceneAtmosphere.Apply（昼の晴れの基本）のあとに呼び、空の色・日の向きと色・環境光・霧・色調を変える。
    /// 雨・強風・台風は、カメラについて回る雨と舞う葉（WeatherParticles）を出す。
    /// </summary>
    public static class RaceSkyLook
    {
        private static readonly int TopId = Shader.PropertyToID("_TopColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int BottomId = Shader.PropertyToID("_BottomColor");
        private static readonly int SunId = Shader.PropertyToID("_SunColor");
        private static readonly int SunSizeId = Shader.PropertyToID("_SunSize");
        private static readonly int CloudId = Shader.PropertyToID("_CloudColor");
        private static readonly int CloudAmountId = Shader.PropertyToID("_CloudAmount");

        private static Material _skyInstance;

        /// <summary>時間帯ごとの光と空。</summary>
        private struct Look
        {
            public Vector3 SunEuler;
            public Color SunColor;
            public float SunIntensity;
            public Color Top, Horizon, Bottom, Glow, Cloud;
            public float GlowSize;
            public Color AmbientSky, AmbientEquator, AmbientGround;
            public Color Fog;
            public float FogStart, FogEnd;
            public float Exposure;
            public Color Filter;
        }

        private static Look LookOf(TimeOfDay time)
        {
            switch (time)
            {
                case TimeOfDay.Morning:
                    // 早朝: 低い日ざし、朝もやで遠くが白くかすむ、空は淡い桃色から水色
                    return new Look
                    {
                        SunEuler = new Vector3(14f, -70f, 0f), SunColor = new Color(1f, 0.84f, 0.68f), SunIntensity = 1.15f,
                        Top = new Color(0.46f, 0.64f, 0.88f), Horizon = new Color(1f, 0.86f, 0.78f), Bottom = new Color(0.8f, 0.82f, 0.8f),
                        Glow = new Color(1f, 0.82f, 0.62f), GlowSize = 14f, Cloud = new Color(1f, 0.93f, 0.9f),
                        AmbientSky = new Color(0.7f, 0.74f, 0.86f), AmbientEquator = new Color(0.72f, 0.68f, 0.64f), AmbientGround = new Color(0.42f, 0.4f, 0.36f),
                        Fog = new Color(0.94f, 0.9f, 0.88f), FogStart = 90f, FogEnd = 650f, Exposure = 0.05f, Filter = new Color(1f, 0.97f, 0.95f),
                    };
                case TimeOfDay.Evening:
                    // 夕方: 正面の低い夕日、空は茜色から紫、全体が橙に染まる
                    return new Look
                    {
                        SunEuler = new Vector3(9f, 205f, 0f), SunColor = new Color(1f, 0.6f, 0.36f), SunIntensity = 1.2f,
                        Top = new Color(0.32f, 0.33f, 0.62f), Horizon = new Color(1f, 0.6f, 0.38f), Bottom = new Color(0.6f, 0.45f, 0.42f),
                        Glow = new Color(1f, 0.62f, 0.3f), GlowSize = 6f, Cloud = new Color(1f, 0.72f, 0.6f),
                        AmbientSky = new Color(0.62f, 0.52f, 0.64f), AmbientEquator = new Color(0.72f, 0.52f, 0.44f), AmbientGround = new Color(0.32f, 0.26f, 0.26f),
                        Fog = new Color(0.96f, 0.66f, 0.52f), FogStart = 160f, FogEnd = 900f, Exposure = 0f, Filter = new Color(1f, 0.92f, 0.86f),
                    };
                case TimeOfDay.Night:
                    // 夜: 月明かり（青白い光）、空は濃い藍、遠くは闇に溶ける。キャラは見えるよう環境光を残す
                    return new Look
                    {
                        SunEuler = new Vector3(38f, -40f, 0f), SunColor = new Color(0.62f, 0.72f, 1f), SunIntensity = 0.55f,
                        Top = new Color(0.03f, 0.05f, 0.16f), Horizon = new Color(0.14f, 0.18f, 0.36f), Bottom = new Color(0.06f, 0.08f, 0.12f),
                        Glow = new Color(0.75f, 0.82f, 1f), GlowSize = 48f, Cloud = new Color(0.3f, 0.34f, 0.5f),
                        AmbientSky = new Color(0.36f, 0.42f, 0.66f), AmbientEquator = new Color(0.26f, 0.3f, 0.44f), AmbientGround = new Color(0.12f, 0.12f, 0.16f),
                        Fog = new Color(0.08f, 0.1f, 0.2f), FogStart = 90f, FogEnd = 520f, Exposure = -0.75f, Filter = new Color(0.72f, 0.8f, 1f),
                    };
                default:
                    // 昼: SceneAtmosphere の基本（晴れた午前〜昼）
                    return new Look
                    {
                        SunEuler = new Vector3(46f, -32f, 0f), SunColor = new Color(1f, 0.95f, 0.86f), SunIntensity = 1.35f,
                        Top = new Color(0.36f, 0.62f, 0.92f), Horizon = new Color(0.86f, 0.93f, 0.98f), Bottom = new Color(0.74f, 0.83f, 0.8f),
                        Glow = new Color(1f, 0.95f, 0.82f), GlowSize = 10f, Cloud = Color.white,
                        AmbientSky = new Color(0.66f, 0.75f, 0.88f), AmbientEquator = new Color(0.62f, 0.68f, 0.62f), AmbientGround = new Color(0.42f, 0.4f, 0.33f),
                        Fog = SceneAtmosphere.Horizon, FogStart = 260f, FogEnd = 1300f, Exposure = 0.1f, Filter = Color.white,
                    };
            }
        }

        /// <summary>
        /// 時間帯と天気を当てる。sky は元の空のマテリアル（書き換えないよう複製して使う）。
        /// 戻り値は雨・葉の演出（カメラの子）。天気が穏やかなら null。
        /// </summary>
        public static WeatherParticles Apply(Camera camera, Material sky, TimeOfDay time, Weather weather, Material particleMaterial)
        {
            var look = LookOf(time);

            // 天気: 雲が厚いほど空を灰色に寄せ、日を弱め、霧を近づける
            float gray, sunScale, fogScale, cloud, saturation;
            switch (weather)
            {
                case Weather.Cloudy: gray = 0.6f; sunScale = 0.6f; fogScale = 0.75f; cloud = 0.95f; saturation = 12f; break;
                case Weather.Rain: gray = 0.75f; sunScale = 0.45f; fogScale = 0.5f; cloud = 1f; saturation = 2f; break;
                case Weather.HeavyRain: gray = 0.85f; sunScale = 0.38f; fogScale = 0.38f; cloud = 1f; saturation = -6f; break;
                case Weather.Wind: gray = 0.15f; sunScale = 0.95f; fogScale = 0.95f; cloud = 0.75f; saturation = 24f; break;
                case Weather.Typhoon: gray = 0.95f; sunScale = 0.3f; fogScale = 0.3f; cloud = 1f; saturation = -14f; break;
                default: gray = 0f; sunScale = 1f; fogScale = 1f; cloud = 0.45f; saturation = 26f; break;
            }

            var storm = weather == Weather.Typhoon ? new Color(0.38f, 0.42f, 0.44f) : new Color(0.62f, 0.66f, 0.7f);
            if (time == TimeOfDay.Night) storm = new Color(0.12f, 0.14f, 0.2f);
            Color Gray(Color c) => Color.Lerp(c, storm * (0.6f + 0.4f * c.grayscale), gray);

            if (sky != null)
            {
                if (_skyInstance == null || _skyInstance.shader != sky.shader) _skyInstance = new Material(sky) { name = sky.name + " (Race)" };
                _skyInstance.SetColor(TopId, Gray(look.Top));
                _skyInstance.SetColor(HorizonId, Gray(look.Horizon));
                _skyInstance.SetColor(BottomId, Gray(look.Bottom));
                _skyInstance.SetColor(SunId, Color.Lerp(look.Glow, Gray(look.Glow), gray) * (1f - gray * 0.7f));
                _skyInstance.SetFloat(SunSizeId, look.GlowSize);
                _skyInstance.SetColor(CloudId, Gray(look.Cloud));
                _skyInstance.SetFloat(CloudAmountId, cloud);
                RenderSettings.skybox = _skyInstance;
            }

            var sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(look.SunEuler);
                sun.color = Color.Lerp(look.SunColor, Color.white * 0.9f, gray * 0.6f);
                sun.intensity = look.SunIntensity * sunScale;
                sun.shadowStrength = Mathf.Lerp(0.7f, 0.25f, gray);
            }

            RenderSettings.ambientSkyColor = Gray(look.AmbientSky);
            RenderSettings.ambientEquatorColor = Gray(look.AmbientEquator);
            RenderSettings.ambientGroundColor = look.AmbientGround;
            RenderSettings.fogColor = Gray(look.Fog);
            RenderSettings.fogStartDistance = look.FogStart * fogScale;
            RenderSettings.fogEndDistance = look.FogEnd * Mathf.Lerp(1f, fogScale, 0.8f);
            // 夜は彩度も落とす（青く沈んだ景色に）
            if (time == TimeOfDay.Night) saturation = Mathf.Min(saturation, 0f) - 10f;
            SceneAtmosphere.SetGrade(look.Exposure - gray * 0.25f, saturation, look.Filter);

            // 雨・舞う葉
            if (camera == null) return null;
            var old = camera.GetComponentInChildren<WeatherParticles>();
            if (old != null) Object.Destroy(old.gameObject);
            if (weather == Weather.Sunny || weather == Weather.Cloudy) return null;
            return WeatherParticles.Create(camera.transform, weather, particleMaterial, time == TimeOfDay.Night);
        }
    }

    /// <summary>
    /// 【2026-11-27】カメラについて回る雨と舞う葉（見た目だけ）。雨・大雨・台風は雨の筋、強風・台風は木の葉が横に飛ぶ。
    /// </summary>
    public sealed class WeatherParticles : MonoBehaviour
    {
        public Weather Weather { get; private set; }

        public static WeatherParticles Create(Transform camera, Weather weather, Material material, bool night)
        {
            var go = new GameObject("WeatherParticles");
            go.transform.SetParent(camera, false);
            go.transform.localPosition = new Vector3(0f, 6f, 10f);
            var particles = go.AddComponent<WeatherParticles>();
            particles.Weather = weather;
            float rain = weather == Weather.Rain ? 900f : weather == Weather.HeavyRain ? 2200f : weather == Weather.Typhoon ? 3200f : 0f;
            if (rain > 0f) Rain(go.transform, material, rain, weather == Weather.Typhoon ? 14f : weather == Weather.HeavyRain ? 4f : 1.5f, night);
            if (weather == Weather.Wind || weather == Weather.Typhoon) Leaves(go.transform, material, weather == Weather.Typhoon ? 70f : 35f);
            return particles;
        }

        /// <summary>雨の筋（速さに合わせて伸びる細い白い線）。slant は横なぐりの風（m/秒）。</summary>
        private static void Rain(Transform parent, Material material, float rate, float slant, bool night)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(parent, false);
            // カメラのすぐ前で生まれた粒は画面いっぱいの太い線になるので、少し奥から降らせる
            go.transform.localPosition = new Vector3(0f, 0f, 9f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.9f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
            main.startColor = night ? new Color(0.75f, 0.82f, 1f, 0.6f) : new Color(0.92f, 0.96f, 1f, 0.75f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 6000;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 1f, 34f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(slant * 0.8f, slant * 1.2f);
            velocity.y = new ParticleSystem.MinMaxCurve(-24f, -18f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.12f;
            renderer.lengthScale = 2f;
            renderer.maxParticleSize = 0.03f;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
        }

        /// <summary>風に飛ばされる木の葉（緑・黄・橙の小さな粒が横へ流れて回る）。</summary>
        private static void Leaves(Transform parent, Material material, float rate)
        {
            var go = new GameObject("Leaves");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(-18f, -3f, 4f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.78f, 0.3f), new Color(0.95f, 0.62f, 0.2f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4f, 10f, 30f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(9f, 16f);
            velocity.y = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            velocity.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 1.5f;
            noise.frequency = 0.4f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }
    }
}

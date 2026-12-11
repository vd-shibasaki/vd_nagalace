using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// イベント（接触・岩・滝・炉の始動など）の水しぶき。イベント位置に泡の粒（WaterSpray）をバースト放出する。
    /// 走っている間に出続けるへさきのしぶきと泡の航跡は RacerView が持つ。
    /// </summary>
    public sealed class RaceVfxController : MonoBehaviour
    {
        private ParticleSystem _splash;

        public void Build(Material particleMaterial)
        {
            var go = new GameObject("Splash");
            go.transform.SetParent(transform, false);
            _splash = go.AddComponent<ParticleSystem>();
            _splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _splash.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            main.gravityModifier = 1.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;

            // 跳ねた泡はふくらみながら薄れて消える（WaterSpray シェーダーは頂点カラーのアルファで薄まる）
            var size = _splash.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 1.25f)));
            var color = _splash.colorOverLifetime;
            color.enabled = true;
            color.color = FadeOut();

            var emission = _splash.emission;
            emission.enabled = false;

            var shape = _splash.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.6f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = particleMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>はじめはくっきり、後半で薄れて消えるアルファ。</summary>
        internal static ParticleSystem.MinMaxGradient FadeOut(float startAlpha = 1f)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(startAlpha * 0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(gradient);
        }

        public void Splash(Vector3 position, int count)
        {
            if (_splash == null) return;
            var emit = new ParticleSystem.EmitParams
            {
                position = position,
                applyShapeToPosition = true,
            };
            _splash.Emit(emit, count);
        }
    }
}

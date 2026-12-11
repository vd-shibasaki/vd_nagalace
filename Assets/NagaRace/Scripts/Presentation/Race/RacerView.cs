using NagaRace.Presentation.Characters;
using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// 出走者1体の見た目（葉っぱの舟に乗ったキャラクター）。
    /// キャラクター本体は CharacterRig（仮モデル）。正式モデル（06）に差し替えるときは CharacterRig の中身だけを置き換える。
    /// </summary>
    public sealed class RacerView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color BoatColor = new Color(0.36f, 0.68f, 0.3f);

        private Transform _float;
        private NagaRace.Domain.Race.FurnacePhase _furnacePhase;
        private bool _out;
        private Transform _ring;
        private float _bobPhase;
        private TrailRenderer _wake;
        private Renderer _glow;
        private MaterialPropertyBlock _glowBlock;
        private float _glowLevel;
        /// <summary>【Q-31】引き上げの演出の経過秒（負なら演出なし）。</summary>
        private float _lift = -1f;
        /// <summary>くるっと回る演出（体勢を崩した・ぶつかった）。</summary>
        private float _spinTime = -1f;
        private float _spinDuration;
        private float _spinTurns;
        private float _spinDirection = 1f;
        /// <summary>ぐらつき（左右に揺れて立て直す）。1 で最大、時間で減る。</summary>
        private float _wobble;
        /// <summary>へさきの左右に跳ねるしぶき（V字）。速さに比例して出る。</summary>
        private ParticleSystem[] _bowSpray;
        /// <summary>舟の後ろの水面に残る泡（水面に寝かせた粒）。</summary>
        private ParticleSystem _foamTrail;
        /// <summary>見た目の速さ（m/秒。なめらかにしたもの）。しぶきの量に使う。</summary>
        private float _visualSpeed;
        private Vector3 _lastPosition;
        private bool _posed;
        /// <summary>【2026-11-27】横へ寄る速さ（m/秒。右が +。なめらかにしたもの）。傾きと横のしぶきに使う。</summary>
        private float _lateralSpeed;
        /// <summary>横へ寄ったとき、反対側へ跳ねるしぶき（[0] = 左側から左へ / [1] = 右側から右へ）。</summary>
        private ParticleSystem[] _sideSpray;
        /// <summary>加速の帯に乗ったときの光の尾（加算合成）と火の粉。</summary>
        private TrailRenderer _boostTrail;
        private ParticleSystem _boostSparks;
        /// <summary>【2026-11-27】引き波（スリップストリーム）の間、舟の両わきに流れる水色の風の筋。</summary>
        private TrailRenderer[] _slipTrails;

        /// <summary>横へ寄るときの傾き（度 / (m/秒)）と最大。</summary>
        private const float LeanPerSpeed = 7f;
        private const float MaxLean = 20f;

        /// <summary>しぶきが最大になる速さ（m/秒）。これより速くても（倍速再生など）量は増やさない。</summary>
        private const float FullSpraySpeed = 16f;

        public bool IsPlayer { get; private set; }
        /// <summary>UI（順位表・ミニマップ）で使うキャラの色。</summary>
        public Color Color { get; private set; }
        public CharacterRig Rig { get; private set; }

        /// <param name="look">見た目。null なら color の葉っぱで顔なし。</param>
        /// <param name="glowMaterial">航跡と葉脈炉の光の輪（加算合成）。null なら付けない（ホームなど）。</param>
        /// <param name="appearance">個体の見た目の遺伝（Q-41）。</param>
        /// <param name="sprayMaterial">走っている間のしぶきと泡（NagaRace/WaterSpray）。null なら付けない（ホームなど）。</param>
        public static RacerView Create(string name, CharacterLook look, Color color, bool isPlayer, CharacterMaterials materials, Material markerMaterial, int index, Material glowMaterial = null,
            NagaRace.Domain.Characters.LeafAppearance appearance = null, string mutationId = null, Material sprayMaterial = null)
        {
            var root = new GameObject(name);
            var view = root.AddComponent<RacerView>();
            view.IsPlayer = isPlayer;
            view.Color = look != null ? look.Leaf : color;
            view._bobPhase = index * 0.7f;

            // 水に浮いて上下する部分（舟＋キャラ）。自キャラは一回り大きい
            view._float = new GameObject("Float").transform;
            view._float.SetParent(root.transform, false);
            // 舟の大きさはレースの当たり判定（lane.racerWidthMeters × racerLengthMeters ≒ 1.2m × 2.4m）に合わせる。大きすぎると並んだだけで重なって見える
            view._float.localScale = Vector3.one * FloatScale(isPlayer);

            if (materials.BoatModel != null && materials.Model != null)
            {
                // 正式モデルの葉の舟（長さ 2.2・幅 1.3。+Z が進行方向）
                var boat = Instantiate(materials.BoatModel, view._float, false);
                boat.name = "Boat";
                boat.transform.localPosition = new Vector3(0f, -0.04f, 0f);
                foreach (var renderer in boat.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = materials.Model;
            }
            else
            {
                var boat = new GameObject("Boat");
                boat.transform.SetParent(view._float, false);
                boat.AddComponent<MeshFilter>().sharedMesh = CharacterMeshes.Boat(BoatColor);
                var boatRenderer = boat.AddComponent<MeshRenderer>();
                boatRenderer.sharedMaterial = materials.Leaf != null ? materials.Leaf : materials.Body;
                boat.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            }

            view.Rig = CharacterRig.Create(view._float, look, color, materials, index, appearance, mutationId);
            view.Color = view.Rig.LeafColor;
            // 正式モデルは足元が原点で、舟の底にすわる（へさきが顔にかからない高さ）
            bool isModel = look != null && look.Model != null && materials.Model != null;
            view.Rig.transform.localPosition = isModel ? new Vector3(0f, 0.16f, -0.1f) : new Vector3(0f, 0.12f, -0.05f);
            view.Rig.transform.localScale *= 0.82f;

            if (isPlayer && markerMaterial != null)
            {
                // H-01: 自キャラは常に識別できる（足元のリング。頭上の名前は HUD が出す）
                // 塗りつぶしの円盤は舟を隠して安っぽく見えるので、細い輪にする
                view._ring = CreateFlatRing("PlayerRing", root.transform, markerMaterial, new Color(1f, 0.82f, 0.12f), 1.18f, 1.42f);
                view._ring.localPosition = new Vector3(0f, 0.04f, 0f);
            }

            if (glowMaterial != null)
            {
                view._wake = CreateWake(root.transform, glowMaterial, isPlayer);
                view._glow = CreateGlowRing(root.transform, glowMaterial);
                view._glowBlock = new MaterialPropertyBlock();
            }

            if (sprayMaterial != null)
            {
                float s = FloatScale(isPlayer);
                view._bowSpray = new[]
                {
                    CreateBowSpray(root.transform, sprayMaterial, s, -1f),
                    CreateBowSpray(root.transform, sprayMaterial, s, 1f),
                };
                view._foamTrail = CreateFoamTrail(root.transform, sprayMaterial, s);
                view._sideSpray = new[]
                {
                    CreateSideSpray(root.transform, sprayMaterial, s, -1f),
                    CreateSideSpray(root.transform, sprayMaterial, s, 1f),
                };
                view._boostSparks = CreateBoostSparks(root.transform, sprayMaterial, s);
            }

            if (glowMaterial != null)
            {
                view._boostTrail = CreateBoostTrail(root.transform, glowMaterial, isPlayer);
                view._slipTrails = new[] { CreateSlipTrail(root.transform, glowMaterial, -1f), CreateSlipTrail(root.transform, glowMaterial, 1f) };
            }

            return view;
        }

        /// <summary>
        /// へさきの片側から、外・上・後ろへ跳ねるしぶき。side = -1 で左、+1 で右。
        /// 舟の速さの大半を受け継ぐので、しぶきは舟のそばで弧を描いて落ちる（置いていかれない）。
        /// </summary>
        private static ParticleSystem CreateBowSpray(Transform parent, Material material, float scale, float side)
        {
            var go = new GameObject(side < 0f ? "BowSprayL" : "BowSprayR");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0.5f * side, 0.06f, 0.35f) * scale;
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(0.8f * side, 0.85f, -0.25f).normalized, Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f * scale, 4.2f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f * scale, 0.95f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            main.gravityModifier = 1.5f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 24f;
            shape.radius = 0.25f * scale;

            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.85f);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.35f, 1f), new Keyframe(1f, 1.3f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = RaceVfxController.FadeOut(0.95f);

            ConfigureRenderer(go, material, ParticleSystemRenderMode.Billboard);
            ps.Play();
            return ps;
        }

        /// <summary>舟の後ろの水面に残る白い泡。水面に寝かせて、その場に置いていく（ふくらみながら薄れる）。</summary>
        private static ParticleSystem CreateFoamTrail(Transform parent, Material material, float scale)
        {
            var go = new GameObject("FoamTrail");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.12f, -0.55f * scale);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f * scale, 0.7f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.9f * scale, 0f, 0.4f * scale);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.4f, 1.3f), new Keyframe(1f, 0.4f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = RaceVfxController.FadeOut(0.8f);

            ConfigureRenderer(go, material, ParticleSystemRenderMode.HorizontalBillboard);
            ps.Play();
            return ps;
        }

        /// <summary>
        /// 【2026-11-27】横へ寄ったとき、反対側の舟べりから外・上・少し後ろへ大きく跳ねるしぶき（side = -1 で左側から左へ）。
        /// </summary>
        private static ParticleSystem CreateSideSpray(Transform parent, Material material, float scale, float side)
        {
            var go = new GameObject(side < 0f ? "SideSprayL" : "SideSprayR");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0.62f * side, 0.08f, -0.1f) * scale;
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(1f * side, 0.7f, -0.35f).normalized, Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f * scale, 5.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f * scale, 1.1f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 20f;
            shape.radius = 0.35f * scale;
            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.8f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.35f, 1f), new Keyframe(1f, 1.3f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = RaceVfxController.FadeOut(0.95f);
            ConfigureRenderer(go, material, ParticleSystemRenderMode.Billboard);
            ps.Play();
            return ps;
        }

        /// <summary>【2026-11-27】加速の帯に乗った瞬間に舟のまわりから飛び散る、オレンジの火の粉。</summary>
        private static ParticleSystem CreateBoostSparks(Transform parent, Material material, float scale)
        {
            var go = new GameObject("BoostSparks");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.3f, -0.3f) * scale;
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.6f, -1f).normalized, Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f * scale, 7f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f * scale, 0.45f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.45f, 0.1f));
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = 0.5f * scale;
            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.6f);
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = RaceVfxController.FadeOut(1f);
            ConfigureRenderer(go, material, ParticleSystemRenderMode.Billboard);
            return ps;
        }

        /// <summary>【2026-11-27】加速の帯に乗っている間、舟の後ろに伸びるオレンジの光の尾（加算合成）。</summary>
        private static TrailRenderer CreateBoostTrail(Transform parent, Material material, bool isPlayer)
        {
            var go = new GameObject("BoostTrail");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.12f, -0.5f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.alignment = LineAlignment.TransformZ;
            trail.time = 0.6f;
            trail.minVertexDistance = 0.3f;
            trail.widthMultiplier = isPlayer ? 1.6f : 1.2f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f));
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.75f, 0.25f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.5f, 0.4f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.emitting = false;
            return trail;
        }

        /// <summary>【2026-11-27】引き波の筋（舟の横、少し上を後ろへ流れる細い水色の線）。side = -1 で左。</summary>
        private static TrailRenderer CreateSlipTrail(Transform parent, Material material, float side)
        {
            var go = new GameObject(side < 0f ? "SlipTrailL" : "SlipTrailR");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0.95f * side, 0.7f, 0.4f);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.alignment = LineAlignment.View;
            trail.time = 0.45f;
            trail.minVertexDistance = 0.25f;
            trail.widthMultiplier = 0.12f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.75f, 0.95f, 1f), 0f), new GradientColorKey(new Color(0.5f, 0.8f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.emitting = false;
            return trail;
        }

        /// <summary>【2026-11-27】引き波（スリップストリーム）に入っている間、両わきに風の筋を流す。</summary>
        public void SetSlipstream(bool active)
        {
            if (_slipTrails == null) return;
            bool on = active && !_out && _lift < 0f;
            foreach (var trail in _slipTrails)
            {
                if (trail.emitting != on) trail.emitting = on;
            }
        }

        private static void ConfigureRenderer(GameObject go, Material material, ParticleSystemRenderMode mode)
        {
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>速さと葉脈炉の状態から、しぶきと泡の量を決める。</summary>
        private void UpdateSpray()
        {
            if (_bowSpray == null) return;
            bool active = !_out && _lift < 0f;
            bool furnace = _furnacePhase == NagaRace.Domain.Race.FurnacePhase.ActiveSafe || _furnacePhase == NagaRace.Domain.Race.FurnacePhase.ActiveRisk || _furnacePhase == NagaRace.Domain.Race.FurnacePhase.Ignition;
            float speed01 = active ? Mathf.Clamp01(_visualSpeed / FullSpraySpeed) : 0f;
            // 葉脈炉の稼働中はしぶきが一回り増える（加速している手応え）
            float boost = furnace ? 1.8f : 1f;
            float bowRate = speed01 * (IsPlayer ? 60f : 40f) * boost;
            foreach (var ps in _bowSpray)
            {
                var emission = ps.emission;
                emission.rateOverTime = bowRate;
            }

            var foam = _foamTrail.emission;
            foam.rateOverTime = speed01 * (IsPlayer ? 80f : 50f) * (furnace ? 1.4f : 1f);

            // 横へ寄っている間は、寄る向きと反対側の舟べりから大きなしぶき（右へ寄る → 左へ跳ねる）
            if (_sideSpray != null)
            {
                float side01 = active ? Mathf.Clamp01((Mathf.Abs(_lateralSpeed) - 0.3f) / 2.2f) : 0f;
                float rate = side01 * (IsPlayer ? 90f : 55f);
                var left = _sideSpray[0].emission;
                left.rateOverTime = _lateralSpeed > 0f ? rate : 0f;
                var right = _sideSpray[1].emission;
                right.rateOverTime = _lateralSpeed < 0f ? rate : 0f;
            }

            if (_boostTrail != null) _boostTrail.emitting = active && _boostFlash > 0.15f;
        }

        /// <summary>自キャラの足元の輪を出すか（リザルトでは消して、キャラだけを見せる）。</summary>
        public void SetMarkerVisible(bool visible)
        {
            if (_ring != null) _ring.gameObject.SetActive(visible);
        }

        /// <summary>【Q-31】引き上げられた: 川からふわっとすくい上げられて、見えなくなる。</summary>
        public void LiftOut()
        {
            if (_lift >= 0f) return;
            _lift = 0f;
            if (_wake != null) _wake.emitting = false;
        }

        public void SetExpression(FaceExpression expression)
        {
            if (Rig != null) Rig.SetExpression(expression);
        }

        /// <summary>
        /// 舟ごとくるっと回る（体勢を崩した・ぶつかった・渦に巻かれた）。回っている間に顔が見える。
        /// 見た目だけの演出で、順位や進路（シミュレーション）には影響しない。
        /// </summary>
        /// <param name="turns">回る回数（1 = 1周）。</param>
        /// <param name="direction">回る向き（+1 / -1）。</param>
        public void Spin(float turns, float duration, float direction = 1f)
        {
            if (_lift >= 0f) return;
            // 回っている途中なら、残りに足して続けて回す
            if (_spinTime >= 0f && _spinTime < _spinDuration) turns += _spinTurns * (1f - Ease(_spinTime / _spinDuration));
            _spinTurns = turns;
            _spinDuration = Mathf.Max(0.1f, duration);
            _spinDirection = direction >= 0f ? 1f : -1f;
            _spinTime = 0f;
        }

        /// <summary>左右にぐらつく（strength 0〜1）。</summary>
        public void Wobble(float strength)
        {
            _wobble = Mathf.Max(_wobble, Mathf.Clamp01(strength));
        }

        /// <summary>速く回り始めて、ゆっくり止まる。</summary>
        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        /// <summary>水面に残る白い引き波（06 §13）。</summary>
        private static TrailRenderer CreateWake(Transform parent, Material material, bool isPlayer)
        {
            var go = new GameObject("Wake");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.06f, -0.4f);
            // TransformZ で水平に寝かせる（帯の面を上に向ける）
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.alignment = LineAlignment.TransformZ;
            trail.time = 1.1f;
            trail.minVertexDistance = 0.35f;
            // 太い帯は画面手前で白い塗りむらに見えるので控えめに
            trail.widthMultiplier = isPlayer ? 1.2f : 0.9f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.75f), new Keyframe(1f, 0.15f));
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.85f, 0.95f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.38f, 0f), new GradientAlphaKey(0.16f, 0.4f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            return trail;
        }

        /// <summary>葉脈炉の稼働中に足元の水面に出る光の輪（uv.y が 0→1 で内側→外側）。</summary>
        private static Renderer CreateGlowRing(Transform parent, Material material)
        {
            const int sides = 32;
            var vertices = new Vector3[sides * 2];
            var uvs = new Vector2[sides * 2];
            var colors = new Color[sides * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i * 2] = d * 0.6f;
                vertices[i * 2 + 1] = d * 2.2f;
                uvs[i * 2] = new Vector2(i / (float)sides, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)sides, 1f);
                colors[i * 2] = Color.white;
                colors[i * 2 + 1] = Color.white;
                int n = (i + 1) % sides;
                int k = i * 6;
                triangles[k] = i * 2;
                triangles[k + 1] = n * 2;
                triangles[k + 2] = i * 2 + 1;
                triangles[k + 3] = n * 2;
                triangles[k + 4] = n * 2 + 1;
                triangles[k + 5] = i * 2 + 1;
            }

            var mesh = new Mesh { name = "GlowRing", vertices = vertices, uv = uvs, colors = colors, triangles = triangles };
            mesh.RecalculateBounds();
            var go = new GameObject("FurnaceGlow");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        private static float FloatScale(bool isPlayer) => isPlayer ? 1.3f : 1.1f;

        public void SetPose(Vector3 position, Vector3 forward)
        {
            // 見た目の速さ（しぶきの量に使う）。最初の配置や大きく飛んだ時（やり直し）は速さに数えない
            float dt = Time.deltaTime;
            float moved = (position - transform.position).magnitude;
            if (_posed && dt > 1e-4f && moved < 8f)
            {
                _visualSpeed = Mathf.Lerp(_visualSpeed, moved / dt, 1f - Mathf.Exp(-dt * 6f));
                // 横へ寄る速さ: 動いた量のうち、流れに直角（右向き）の成分
                var right = forward.sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, forward.normalized) : transform.right;
                float lateral = Vector3.Dot(position - transform.position, right) / dt;
                _lateralSpeed = Mathf.Lerp(_lateralSpeed, lateral, 1f - Mathf.Exp(-dt * 5f));
            }
            else
            {
                _visualSpeed = 0f;
                _lateralSpeed = 0f;
                if (_bowSpray != null)
                {
                    foreach (var ps in _bowSpray) ps.Clear();
                    _foamTrail.Clear();
                }
            }

            _posed = true;
            transform.position = position;
            if (forward.sqrMagnitude > 1e-6f)
            {
                transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
        }

        /// <summary>葉脈炉の状態を見た目に反映する（葉脈の発光の代わりに体色を光らせる）。</summary>
        public void SetFurnacePhase(NagaRace.Domain.Race.FurnacePhase phase)
        {
            _furnacePhase = phase;
        }

        /// <summary>リタイア / ロストした出走者は色を落とす。</summary>
        public void SetOut(bool isOut)
        {
            _out = isOut;
        }

        private float _boostFlash;

        /// <summary>加速の帯に乗った: 少しの間、足元にオレンジの光の輪を出す。</summary>
        public void BoostFlash()
        {
            _boostFlash = 1.4f;
            if (_boostSparks != null) _boostSparks.Emit(IsPlayer ? 40 : 24);
        }

        private void LateUpdate()
        {
            if (Rig == null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);
            // 葉脈炉の稼働中は葉っぱが光る（ブルームが掛かる明るさ）
            var tint = Color.white;
            switch (_furnacePhase)
            {
                case NagaRace.Domain.Race.FurnacePhase.Ignition:
                case NagaRace.Domain.Race.FurnacePhase.ActiveSafe:
                    tint = Color.Lerp(Color.white, new Color(2.1f, 1.9f, 0.9f), 0.5f + 0.3f * pulse);
                    break;
                case NagaRace.Domain.Race.FurnacePhase.ActiveRisk:
                    tint = Color.Lerp(Color.white, new Color(2.6f, 0.7f, 0.4f), 0.45f + 0.5f * pulse);
                    break;
                case NagaRace.Domain.Race.FurnacePhase.Broken:
                    tint = new Color(0.5f, 0.5f, 0.5f);
                    break;
            }

            Rig.SetLeafTint(tint);
            Rig.SetDimmed(_out);
            UpdateGlow(pulse);
            UpdateSpray();
        }

        /// <summary>葉脈炉の光の輪。稼働中は金色に、OVER FLOW は赤く脈打つ。ブルームで光る強さ（HDR）にする。</summary>
        private void UpdateGlow(float pulse)
        {
            if (_glow == null) return;
            bool active = _furnacePhase == NagaRace.Domain.Race.FurnacePhase.ActiveSafe || _furnacePhase == NagaRace.Domain.Race.FurnacePhase.ActiveRisk || _furnacePhase == NagaRace.Domain.Race.FurnacePhase.Ignition;
            _boostFlash = Mathf.Max(0f, _boostFlash - Time.deltaTime);
            bool boost = _boostFlash > 0f && !active;
            _glowLevel = Mathf.MoveTowards(_glowLevel, (active || boost) && !_out ? 1f : 0f, Time.deltaTime * (boost ? 10f : 4f));
            _glow.enabled = _glowLevel > 0.01f;
            if (!_glow.enabled) return;

            bool risk = _furnacePhase == NagaRace.Domain.Race.FurnacePhase.ActiveRisk;
            var tint = risk ? new Color(3.2f, 0.45f, 0.25f, 0.85f) : new Color(2.4f, 1.9f, 0.7f, 0.7f);
            // 加速の帯に乗った直後は、オレンジの炎の輪（マリオカートのダッシュのように一目で分かる色）
            if (boost) tint = new Color(3.4f, 1.3f, 0.25f, 0.9f * Mathf.Clamp01(_boostFlash / 0.4f));
            float breathe = risk ? 0.75f + 0.5f * pulse : 0.9f + 0.15f * Mathf.Sin(Time.time * 6f);
            _glowBlock.SetColor(BaseColorId, new Color(tint.r * breathe, tint.g * breathe, tint.b * breathe, tint.a * _glowLevel));
            _glow.SetPropertyBlock(_glowBlock);
            float scale = (risk ? 1.05f + 0.12f * pulse : 1f) * (0.7f + 0.3f * _glowLevel) * (IsPlayer ? 1.3f : 1f);
            _glow.transform.localScale = new Vector3(scale, 1f, scale);
            _glow.transform.localRotation = Quaternion.Euler(0f, Time.time * 40f, 0f);
        }

        private void Update()
        {
            // 水に浮いているゆるい上下動（06 §9 FloatIdle の代わり）
            float s = Time.time * 2.2f + _bobPhase;
            if (_lift >= 0f && _float != null)
            {
                // すくい上げ: ゆっくり持ち上がりながら小さくなる（1.6秒）
                _lift += Time.deltaTime;
                float t = Mathf.Clamp01(_lift / 1.6f);
                float ease = t * t * (3f - 2f * t);
                _float.localPosition = new Vector3(0f, 0.06f + ease * 3.2f, 0f);
                _float.localScale = Vector3.one * Mathf.Lerp(FloatScale(IsPlayer), 0.01f, Mathf.Clamp01((t - 0.55f) / 0.45f));
                _float.localRotation = Quaternion.Euler(0f, ease * 140f, Mathf.Sin(_lift * 8f) * 6f * (1f - t));
                if (_ring != null) _ring.gameObject.SetActive(false);
                if (t >= 1f) _float.gameObject.SetActive(false);
                return;
            }

            if (_float != null)
            {
                float yaw = 0f;
                if (_spinTime >= 0f)
                {
                    _spinTime += Time.deltaTime;
                    yaw = _spinDirection * 360f * _spinTurns * Ease(_spinTime / _spinDuration);
                    if (_spinTime >= _spinDuration) _spinTime = -1f;
                }

                // ぐらつき: 大きく傾いてから、だんだん立て直す
                float roll = Mathf.Sin(Time.time * 17f) * 22f * _wobble;
                float pitch = Mathf.Cos(Time.time * 13f) * 9f * _wobble;
                _wobble = Mathf.MoveTowards(_wobble, 0f, Time.deltaTime * 1.1f);
                float hop = _wobble * 0.18f * Mathf.Abs(Mathf.Sin(Time.time * 9f));
                _float.localPosition = new Vector3(0f, 0.06f + Mathf.Sin(s) * 0.07f + hop, 0f);
                // 【2026-11-27】横へ寄るときは、寄る向きへ体ごと傾ける（右へ寄る → 右へ傾く。Z の正は左へ傾く向き）
                float lean = Mathf.Clamp(-_lateralSpeed * LeanPerSpeed, -MaxLean, MaxLean);
                _float.localRotation = Quaternion.Euler(Mathf.Sin(s * 0.8f) * 4f + pitch, yaw, Mathf.Cos(s) * 5f + roll + lean);
            }
        }

        /// <summary>水面に寝かせた細い輪（inner〜outer m）。</summary>
        private static Transform CreateFlatRing(string name, Transform parent, Material material, Color color, float inner, float outer)
        {
            const int sides = 40;
            var vertices = new Vector3[sides * 2];
            var normals = new Vector3[sides * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i * 2] = d * inner;
                vertices[i * 2 + 1] = d * outer;
                normals[i * 2] = normals[i * 2 + 1] = Vector3.up;
                int n = (i + 1) % sides;
                int k = i * 6;
                triangles[k] = i * 2;
                triangles[k + 1] = n * 2;
                triangles[k + 2] = i * 2 + 1;
                triangles[k + 3] = n * 2;
                triangles[k + 4] = n * 2 + 1;
                triangles[k + 5] = i * 2 + 1;
            }

            var mesh = new Mesh { name = name, vertices = vertices, normals = normals, triangles = triangles };
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(block);
            return go.transform;
        }
    }
}

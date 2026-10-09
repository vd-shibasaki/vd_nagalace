using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// 出走者1体の見た目（仮モデル: 平たい楕円体の葉 + 自キャラの目印）。
    /// 正式モデル（06）に差し替えるときは、このコンポーネントの子だけを置き換える。
    /// </summary>
    public sealed class RacerView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Transform _body;
        private Renderer _bodyRenderer;
        private MaterialPropertyBlock _block;
        private NagaRace.Domain.Race.FurnacePhase _furnacePhase;
        private bool _out;
        private Transform _marker;
        private Transform _ring;
        private float _bobPhase;
        private TrailRenderer _wake;
        private Renderer _glow;
        private MaterialPropertyBlock _glowBlock;
        private float _glowLevel;

        public bool IsPlayer { get; private set; }
        public Color Color { get; private set; }

        /// <param name="glowMaterial">航跡と葉脈炉の光の輪（加算合成）。null なら付けない（ホームなど）。</param>
        public static RacerView Create(string name, Color color, bool isPlayer, Material bodyMaterial, Material markerMaterial, int index, Material glowMaterial = null)
        {
            var root = new GameObject(name);
            var view = root.AddComponent<RacerView>();
            view.IsPlayer = isPlayer;
            view.Color = color;
            view._bobPhase = index * 0.7f;

            // 葉っぱ本体（平たい楕円）。自キャラは一回り大きい
            float scale = isPlayer ? 1.35f : 1f;
            view._body = CreatePart(PrimitiveType.Sphere, "Body", root.transform, bodyMaterial, color);
            view._body.localScale = new Vector3(1.2f, 0.35f, 1.6f) * scale;
            view._body.localPosition = new Vector3(0f, 0.2f, 0f);
            view._bodyRenderer = view._body.GetComponent<Renderer>();
            view._block = new MaterialPropertyBlock();

            // 葉先（進行方向が分かるように）
            var tip = CreatePart(PrimitiveType.Cube, "Tip", view._body, bodyMaterial, color * 0.85f);
            tip.localScale = new Vector3(0.35f, 0.6f, 0.35f);
            tip.localPosition = new Vector3(0f, 0f, 0.55f);
            tip.localRotation = Quaternion.Euler(0f, 45f, 0f);

            if (isPlayer)
            {
                // H-01: 自キャラは常に識別できる（頭上の目印 + 足元のリング）
                view._marker = CreatePart(PrimitiveType.Cube, "PlayerMarker", root.transform, markerMaterial, new Color(1f, 0.85f, 0.1f));
                view._marker.localScale = new Vector3(0.7f, 0.7f, 0.7f);
                view._ring = CreatePart(PrimitiveType.Cylinder, "PlayerRing", root.transform, markerMaterial, new Color(1f, 0.85f, 0.1f, 0.8f));
                view._ring.localScale = new Vector3(2.3f, 0.01f, 2.3f);
                view._ring.localPosition = new Vector3(0f, 0.02f, 0f);
            }

            if (glowMaterial != null)
            {
                view._wake = CreateWake(root.transform, glowMaterial, isPlayer);
                view._glow = CreateGlowRing(root.transform, glowMaterial);
                view._glowBlock = new MaterialPropertyBlock();
            }

            return view;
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
            trail.widthMultiplier = isPlayer ? 1.5f : 1.15f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.75f), new Keyframe(1f, 0.15f));
            trail.textureMode = LineTextureMode.Stretch;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.85f, 0.95f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.25f, 0.4f), new GradientAlphaKey(0f, 1f) });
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

        public void SetPose(Vector3 position, Vector3 forward)
        {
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

        private void LateUpdate()
        {
            if (_bodyRenderer == null) return;
            var color = Color;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);
            switch (_furnacePhase)
            {
                case NagaRace.Domain.Race.FurnacePhase.Ignition:
                case NagaRace.Domain.Race.FurnacePhase.ActiveSafe:
                    color = Color.Lerp(Color, new Color(1f, 0.95f, 0.55f), 0.45f + 0.25f * pulse);
                    break;
                case NagaRace.Domain.Race.FurnacePhase.ActiveRisk:
                    color = Color.Lerp(Color, new Color(1f, 0.1f, 0.05f), 0.4f + 0.5f * pulse);
                    break;
                case NagaRace.Domain.Race.FurnacePhase.Broken:
                    color = Color * 0.45f;
                    break;
            }

            if (_out) color = Color.Lerp(color, new Color(0.55f, 0.55f, 0.55f), 0.7f);
            _block.SetColor(BaseColorId, color);
            _bodyRenderer.SetPropertyBlock(_block);
            UpdateGlow(pulse);
        }

        /// <summary>葉脈炉の光の輪。稼働中は金色に、OVER FLOW は赤く脈打つ。ブルームで光る強さ（HDR）にする。</summary>
        private void UpdateGlow(float pulse)
        {
            if (_glow == null) return;
            bool active = _furnacePhase == NagaRace.Domain.Race.FurnacePhase.ActiveSafe || _furnacePhase == NagaRace.Domain.Race.FurnacePhase.ActiveRisk || _furnacePhase == NagaRace.Domain.Race.FurnacePhase.Ignition;
            _glowLevel = Mathf.MoveTowards(_glowLevel, active && !_out ? 1f : 0f, Time.deltaTime * 4f);
            _glow.enabled = _glowLevel > 0.01f;
            if (!_glow.enabled) return;

            bool risk = _furnacePhase == NagaRace.Domain.Race.FurnacePhase.ActiveRisk;
            var tint = risk ? new Color(3.2f, 0.45f, 0.25f, 0.85f) : new Color(2.4f, 1.9f, 0.7f, 0.7f);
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
            float t = Time.time * 2.2f + _bobPhase;
            if (_body != null)
            {
                _body.localPosition = new Vector3(0f, 0.2f + Mathf.Sin(t) * 0.08f, 0f);
                _body.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.8f) * 4f, 0f, Mathf.Cos(t) * 5f);
            }

            if (_marker != null)
            {
                _marker.localPosition = new Vector3(0f, 3.2f + Mathf.Sin(Time.time * 4f) * 0.25f, 0f);
                _marker.localRotation = Quaternion.Euler(45f, Time.time * 120f, 45f);
            }
        }

        private static Transform CreatePart(PrimitiveType type, string name, Transform parent, Material material, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(block);
            return go.transform;
        }
    }
}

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

        public bool IsPlayer { get; private set; }
        /// <summary>UI（順位表・ミニマップ）で使うキャラの色。</summary>
        public Color Color { get; private set; }
        public CharacterRig Rig { get; private set; }

        /// <param name="look">見た目。null なら color の葉っぱで顔なし。</param>
        /// <param name="glowMaterial">航跡と葉脈炉の光の輪（加算合成）。null なら付けない（ホームなど）。</param>
        /// <param name="appearance">個体の見た目の遺伝（Q-41）。</param>
        public static RacerView Create(string name, CharacterLook look, Color color, bool isPlayer, CharacterMaterials materials, Material markerMaterial, int index, Material glowMaterial = null,
            NagaRace.Domain.Characters.LeafAppearance appearance = null, string mutationId = null)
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

            return view;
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
                _float.localRotation = Quaternion.Euler(Mathf.Sin(s * 0.8f) * 4f + pitch, yaw, Mathf.Cos(s) * 5f + roll);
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

using NagaRace.Domain.Characters;
using UnityEngine;

namespace NagaRace.Presentation.Characters
{
    /// <summary>キャラクターの描画に使うマテリアル一式。</summary>
    public sealed class CharacterMaterials
    {
        public CharacterMaterials(Material body, Material leaf, Material face, Material model = null, GameObject boatModel = null)
        {
            Body = body;
            Leaf = leaf;
            Face = face;
            Model = model;
            BoatModel = boatModel;
        }

        /// <summary>見た目の一覧から、正式モデル用のマテリアルと舟のモデルを受け取る。</summary>
        public CharacterMaterials(Material body, Material leaf, Material face, CharacterVisualCatalog catalog)
            : this(body, leaf, face, catalog != null ? catalog.ModelMaterial : null, catalog != null ? catalog.BoatModel : null)
        {
        }

        /// <summary>体（URP Lit。_BaseColor で色を付ける）。</summary>
        public Material Body { get; }
        /// <summary>葉っぱ（頂点カラー。_BaseColor は明るさの掛け算）。null なら Body を使う。</summary>
        public Material Leaf { get; }
        /// <summary>顔（FaceDecal）。null なら顔を付けない。</summary>
        public Material Face { get; }
        /// <summary>正式モデル（NagaRace/CharacterSoft）。null なら Leaf を使う。</summary>
        public Material Model { get; }
        /// <summary>葉の舟の正式モデル。null ならコードで作った舟。</summary>
        public GameObject BoatModel { get; }
    }

    /// <summary>
    /// 仮キャラクター（丸い体＋頭の後ろの葉っぱ＋表情の顔＋小さな手）。
    /// 正式モデル（06）が来たら、このコンポーネントの中身だけを差し替える。
    /// 表情の切り替え・まばたき・カメラへの振り向きはここで行う（どの表情にするかは呼び出し側が決める）。
    /// </summary>
    public sealed class CharacterRig : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FaceTexId = Shader.PropertyToID("_FaceTex");
        private static readonly int CellId = Shader.PropertyToID("_Cell");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int LeafTintId = Shader.PropertyToID("_LeafTint");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int UseMapId = Shader.PropertyToID("_UseMap");

        private Transform _pivot;
        private Renderer _body;
        private Renderer _leaf;
        private Renderer _face;
        private Renderer[] _limbs;
        private MaterialPropertyBlock _block;
        private Color _skin;
        private Color _limbColor;
        private Color _leafTint = Color.white;
        private bool _dimmed;
        /// <summary>葉っぱが頂点カラーのメッシュか（ドングリの帽子は単色の球）。</summary>
        private bool _leafIsVertexColored;
        /// <summary>正式モデル（葉・体・足が1つのメッシュ。CharacterSoft で描く）か。</summary>
        private bool _isModel;
        /// <summary>正式モデルの葉に掛ける色（種族の色からの個体のずれ）。</summary>
        private Color _modelLeafTint = Color.white;
        private Animator _animator;
        private float _blinkTimer;
        private float _blinkRemaining;
        private float _yaw;
        private float _yawVelocity;
        private float _seed;
        private int _shownCell = -1;
        private Camera _camera;

        public FaceExpression Expression { get; private set; } = FaceExpression.Normal;
        public CharacterLook Look { get; private set; }
        /// <summary>個体の葉の色（種族の色＋見た目の遺伝）。UI のキャラ色に使う。</summary>
        public Color LeafColor { get; private set; }

        /// <summary>カメラの方へどれだけ振り向くか（0 = 進行方向のまま、1 = 正面を向ける）。</summary>
        public float FaceCameraAmount { get; set; } = 0.72f;

        /// <param name="look">見た目。null なら fallbackColor の葉っぱで、顔なし。</param>
        /// <param name="appearance">個体の見た目の遺伝（Q-41）。null なら種族の基本のまま。</param>
        /// <param name="mutationId">突然変異（黄金・黒葉は葉の色が変わる）。</param>
        public static CharacterRig Create(Transform parent, CharacterLook look, Color fallbackColor, CharacterMaterials materials, int seed,
            LeafAppearance appearance = null, string mutationId = null)
        {
            var go = new GameObject("Character");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<CharacterRig>();
            rig.Build(look, fallbackColor, materials, seed, appearance ?? LeafAppearance.Default, mutationId);
            return rig;
        }

        /// <summary>種族の葉の色に、個体の色のずれ・突然変異を反映する。</summary>
        public static Color LeafColorOf(Color speciesLeaf, LeafAppearance appearance, string mutationId)
        {
            if (mutationId == "golden") return new Color(0.98f, 0.78f, 0.22f);
            if (mutationId == "black_leaf") return new Color(0.2f, 0.14f, 0.22f);
            if (appearance == null) return speciesLeaf;
            Color.RGBToHSV(speciesLeaf, out float h, out float s, out float v);
            h = Mathf.Repeat(h + (float)appearance.HueShift, 1f);
            s = Mathf.Clamp01(s + (float)appearance.SaturationShift);
            v = Mathf.Clamp01(v + (float)appearance.BrightnessShift);
            return Color.HSVToRGB(h, s, v);
        }

        private void Build(CharacterLook look, Color fallbackColor, CharacterMaterials materials, int seed, LeafAppearance appearance, string mutationId)
        {
            Look = look;
            _seed = seed * 1.37f;
            _block = new MaterialPropertyBlock();
            _blinkTimer = 1.5f + (seed % 5) * 0.6f;
            var leafColor = LeafColorOf(look != null ? look.Leaf : fallbackColor, appearance, mutationId);
            LeafColor = leafColor;
            transform.localScale = Vector3.one * (float)appearance.Size;
            _skin = look != null ? look.Skin : Color.Lerp(fallbackColor, Color.white, 0.6f);
            _limbColor = Color.Lerp(_skin, leafColor, 0.55f);
            var shape = look != null ? look.Shape : LeafShape.Maple;

            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(transform, false);

            if (look != null && look.Model != null && BuildModel(look, materials, leafColor, appearance))
            {
                ApplyColors();
                ApplyFace(true);
                return;
            }

            // 体: 少しつぶれた丸
            _body = Part(PrimitiveType.Sphere, "Body", _pivot, materials.Body, _skin);
            _body.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            _body.transform.localScale = new Vector3(1f, 0.82f, 0.9f);

            // 葉っぱ: 頭の後ろに立てる（ドングリは帽子）
            var leafMaterial = materials.Leaf != null ? materials.Leaf : materials.Body;
            if (shape == LeafShape.Acorn)
            {
                _leaf = Part(PrimitiveType.Sphere, "Cap", _pivot, materials.Body, leafColor);
                _leaf.transform.localPosition = new Vector3(0f, 0.78f, -0.02f);
                _leaf.transform.localScale = new Vector3(1.1f, 0.62f, 1.0f);
                var stem = Part(PrimitiveType.Capsule, "Stem", _leaf.transform, materials.Body, leafColor * 0.8f);
                stem.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                stem.transform.localScale = new Vector3(0.12f, 0.18f, 0.12f);
                stem.transform.localRotation = Quaternion.Euler(0f, 0f, 14f);
            }
            else
            {
                var go = new GameObject("Leaf");
                go.transform.SetParent(_pivot, false);
                go.AddComponent<MeshFilter>().sharedMesh = CharacterMeshes.Crown(shape, leafColor, appearance.Pattern, (float)appearance.PatternStrength);
                _leaf = go.AddComponent<MeshRenderer>();
                _leaf.sharedMaterial = leafMaterial;
                _leafIsVertexColored = materials.Leaf != null;
                // 葉っぱ本来のシルエットが主役（CLAUDE.md §10）。体より大きく見せる
                float size = shape == LeafShape.Lotus ? 0.9f : shape == LeafShape.Ginkgo ? 0.98f : 1.02f;
                go.transform.localPosition = new Vector3(0f, shape == LeafShape.Ginkgo ? 0.92f : 0.88f, -0.32f);
                go.transform.localScale = Vector3.one * size;
                go.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                if (shape == LeafShape.Sakura) AddFlower(materials, leafMaterial);
            }

            // 小さな手と足
            _limbs = new Renderer[4];
            var limbPositions = new[]
            {
                new Vector3(-0.36f, 0.16f, 0.3f), new Vector3(0.36f, 0.16f, 0.3f),
                new Vector3(-0.22f, 0.06f, 0.18f), new Vector3(0.22f, 0.06f, 0.18f),
            };
            for (int i = 0; i < limbPositions.Length; i++)
            {
                _limbs[i] = Part(PrimitiveType.Sphere, i < 2 ? "Hand" : "Foot", _pivot, materials.Body, _limbColor);
                _limbs[i].transform.localPosition = limbPositions[i];
                _limbs[i].transform.localScale = i < 2 ? new Vector3(0.24f, 0.22f, 0.24f) : new Vector3(0.22f, 0.16f, 0.26f);
            }

            // 顔: 体の表面に沿った曲面に表情テクスチャを貼る
            if (materials.Face != null && look != null && look.Face != null)
            {
                var face = new GameObject("Face");
                face.transform.SetParent(_body.transform, false);
                face.AddComponent<MeshFilter>().sharedMesh = CharacterMeshes.FacePatch();
                _face = face.AddComponent<MeshRenderer>();
                _face.sharedMaterial = materials.Face;
                _face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _face.receiveShadows = false;
            }

            ApplyColors();
            ApplyFace(true);
        }

        /// <summary>
        /// 正式モデルを組み立てる。モデルの子の "Body"（葉・体・足）と "Face"（顔の曲面）を使う。
        /// 色は頂点カラーで、個体の色のずれは葉の部分にだけ掛ける（uv0.x が葉らしさ）。
        /// </summary>
        private bool BuildModel(CharacterLook look, CharacterMaterials materials, Color leafColor, LeafAppearance appearance)
        {
            var model = Instantiate(look.Model, _pivot, false);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * look.ModelScale;
            Renderer body = null, face = null;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.StartsWith("Face")) face = renderer;
                else if (body == null || renderer.name.StartsWith("Body")) body = renderer;
            }

            if (body == null)
            {
                Destroy(model);
                return false;
            }

            var material = materials.Model != null ? materials.Model : materials.Leaf != null ? materials.Leaf : materials.Body;
            body.sharedMaterial = material;
            // 模様（Q-41）は頂点カラーに重ねる（骨つきのモデルは SkinnedMeshRenderer）
            if (appearance.Pattern != LeafPattern.None)
            {
                var filter = body.GetComponent<MeshFilter>();
                if (filter != null) filter.sharedMesh = CharacterMeshes.PatternedModel(filter.sharedMesh, appearance.Pattern, (float)appearance.PatternStrength);
                if (body is SkinnedMeshRenderer skinned)
                {
                    skinned.sharedMesh = CharacterMeshes.PatternedModel(skinned.sharedMesh, appearance.Pattern, (float)appearance.PatternStrength);
                }
            }

            // 体の動き（骨のアニメーション）。動きの指定がなければ骨は止まったまま
            _animator = model.GetComponentInChildren<Animator>();
            if (look.Motion != null)
            {
                if (_animator == null) _animator = model.AddComponent<Animator>();
                _animator.runtimeAnimatorController = look.Motion;
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                // 同じ種族が並んでも動きがそろわないよう、始まりをずらす
                _animator.Play(CharacterMotion.Idle.ToString(), 0, Mathf.Repeat(_seed * 0.173f, 1f));
            }
            else if (_animator != null)
            {
                _animator.enabled = false;
            }
            _leaf = body;
            _isModel = materials.Model != null;
            _leafIsVertexColored = !_isModel && materials.Leaf != null;
            _limbs = new Renderer[0];
            // 種族の色に対する個体の色の比（色のずれ・突然変異）
            var baseLeaf = look.Leaf;
            _modelLeafTint = new Color(Ratio(leafColor.r, baseLeaf.r), Ratio(leafColor.g, baseLeaf.g), Ratio(leafColor.b, baseLeaf.b), 1f);

            if (face != null)
            {
                if (materials.Face != null && look.Face != null)
                {
                    face.sharedMaterial = materials.Face;
                    face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    face.receiveShadows = false;
                    _face = face;
                }
                else
                {
                    face.gameObject.SetActive(false);
                }
            }

            return true;
        }

        private static float Ratio(float value, float baseValue) => Mathf.Clamp(value / Mathf.Max(0.05f, baseValue), 0.2f, 2.5f);

        /// <summary>サクラの頭の花（小さな5枚の花びら）。</summary>
        private void AddFlower(CharacterMaterials materials, Material leafMaterial)
        {
            var go = new GameObject("Flower");
            go.transform.SetParent(_pivot, false);
            go.AddComponent<MeshFilter>().sharedMesh = CharacterMeshes.Crown(LeafShape.Sakura, new Color(1f, 0.93f, 0.95f));
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = leafMaterial;
            go.transform.localPosition = new Vector3(0.3f, 0.86f, 0.18f);
            go.transform.localScale = Vector3.one * 0.17f;
            go.transform.localRotation = Quaternion.Euler(-20f, 20f, 0f);
            var center = Part(PrimitiveType.Sphere, "FlowerCenter", go.transform, materials.Body, new Color(1f, 0.82f, 0.3f));
            center.transform.localScale = Vector3.one * 0.35f;
            center.transform.localPosition = new Vector3(0f, 0f, 0.08f);
        }

        public void SetCamera(Camera camera)
        {
            _camera = camera;
        }

        public void SetExpression(FaceExpression expression)
        {
            if (Expression == expression) return;
            Expression = expression;
            ApplyFace(false);
            // 顔に合わせて体も動かす（いたた・ボロボロはつぶれて震える、にっこりは跳ねる）
            if (!MotionFollowsExpression) return;
            if (expression == FaceExpression.Hurt || expression == FaceExpression.Battered) PlayMotion(CharacterMotion.Hurt);
            else if (expression == FaceExpression.Joy) PlayMotion(CharacterMotion.Happy);
        }

        /// <summary>正式モデルの体の動きを切り替える（Happy / Hurt は終わると Idle に戻る）。仮モデルでは何もしない。</summary>
        public void PlayMotion(CharacterMotion motion)
        {
            if (_animator == null || !_animator.enabled || _animator.runtimeAnimatorController == null) return;
            Motion = motion;
            _animator.CrossFadeInFixedTime(motion.ToString(), 0.15f);
        }

        /// <summary>
        /// ふだんの動き。1回で終わる動き（Happy・Hurt・Tackle）が終わって Idle に戻ったら、この動きへ戻す。
        /// 育成のように、ずっと同じ動きを続ける場面で使う。
        /// </summary>
        public CharacterMotion BaseMotion
        {
            get => _baseMotion;
            set
            {
                if (_baseMotion == value) return;
                _baseMotion = value;
                PlayMotion(value);
            }
        }

        /// <summary>表情を変えたときに体の動き（Happy・Hurt）も付けるか。動きを自分で決める場面では false にする。</summary>
        public bool MotionFollowsExpression { get; set; } = true;

        private CharacterMotion _baseMotion = CharacterMotion.Idle;

        /// <summary>今の体の動き（最後に指定したもの）。</summary>
        public CharacterMotion Motion { get; private set; } = CharacterMotion.Idle;

        /// <summary>骨のアニメーションで動くモデルか。</summary>
        public bool HasMotion => _animator != null && _animator.enabled && _animator.runtimeAnimatorController != null;

        /// <summary>葉っぱの明るさ（葉脈炉の光など）。白で元の色。HDR の明るさを渡すとブルームで光る。</summary>
        public void SetLeafTint(Color tint)
        {
            _leafTint = tint;
            ApplyLeafTint();
        }

        /// <summary>リタイア・ロストで色を落とす。</summary>
        public void SetDimmed(bool dimmed)
        {
            if (_dimmed == dimmed) return;
            _dimmed = dimmed;
            ApplyColors();
            ApplyFace(true);
        }

        private void Update()
        {
            UpdateBlink(Time.deltaTime);
            UpdateFacing(Time.deltaTime);
            ReturnToBaseMotion();
        }

        /// <summary>1回で終わる動きが Idle に戻ったら、ふだんの動き（BaseMotion）へつなぐ。</summary>
        private void ReturnToBaseMotion()
        {
            if (_baseMotion == CharacterMotion.Idle || !HasMotion || _animator.IsInTransition(0)) return;
            if (!_animator.GetCurrentAnimatorStateInfo(0).IsName(nameof(CharacterMotion.Idle))) return;
            PlayMotion(_baseMotion);
        }

        private void UpdateBlink(float dt)
        {
            if (_blinkRemaining > 0f)
            {
                _blinkRemaining -= dt;
                if (_blinkRemaining <= 0f) ApplyFace(false);
                return;
            }

            _blinkTimer -= dt;
            if (_blinkTimer > 0f) return;
            // 2〜5秒おきに、0.12秒だけ目を閉じる（個体ごとにずらす）
            _blinkTimer = 2f + Mathf.Repeat(Time.time * 0.37f + _seed, 3f);
            if (!Expression.CanBlink()) return;
            _blinkRemaining = 0.12f;
            ApplyFace(false);
        }

        /// <summary>体と顔をカメラの方へ振り向かせる（舟は進行方向のまま）。</summary>
        private void UpdateFacing(float dt)
        {
            float target = 0f;
            var camera = _camera != null ? _camera : Camera.main;
            if (camera != null && FaceCameraAmount > 0f)
            {
                var toCamera = camera.transform.position - transform.position;
                var forward = transform.parent != null ? transform.parent.forward : transform.forward;
                toCamera.y = 0f;
                forward.y = 0f;
                if (toCamera.sqrMagnitude > 1e-4f && forward.sqrMagnitude > 1e-4f)
                {
                    target = Vector3.SignedAngle(forward, toCamera, Vector3.up) * FaceCameraAmount;
                }
            }

            // 少しだけ左右にゆれる（生きている感じ）
            target += Mathf.Sin(Time.time * 0.9f + _seed) * 6f;
            _yaw = Mathf.SmoothDampAngle(_yaw, target, ref _yawVelocity, 0.35f, 400f, dt);
            _pivot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        private void ApplyColors()
        {
            var gray = new Color(0.55f, 0.55f, 0.55f);
            SetColor(_body, _dimmed ? Color.Lerp(_skin, gray, 0.7f) : _skin);
            foreach (var limb in _limbs)
            {
                SetColor(limb, _dimmed ? Color.Lerp(_limbColor, gray, 0.7f) : _limbColor);
            }

            ApplyLeafTint();
        }

        private void ApplyLeafTint()
        {
            if (_leaf == null) return;
            if (_isModel)
            {
                // 1 より明るい分は葉脈の光に、暗い分（故障）は全体の色に
                var t = _leafTint;
                var glow = new Color(Mathf.Max(0f, t.r - 1f), Mathf.Max(0f, t.g - 1f), Mathf.Max(0f, t.b - 1f), 1f) * 1.6f;
                var baseColor = new Color(Mathf.Min(1f, t.r), Mathf.Min(1f, t.g), Mathf.Min(1f, t.b), 1f);
                if (_dimmed) baseColor = new Color(0.55f, 0.55f, 0.55f, 1f);
                _block.Clear();
                _block.SetColor(BaseColorId, baseColor);
                _block.SetColor(LeafTintId, _dimmed ? Color.Lerp(_modelLeafTint, Color.gray, 0.6f) : _modelLeafTint);
                _block.SetColor(GlowId, _dimmed ? Color.black : glow);
                if (Look != null && Look.ModelTexture != null)
                {
                    _block.SetTexture(BaseMapId, Look.ModelTexture);
                    _block.SetFloat(UseMapId, 1f);
                }

                _leaf.SetPropertyBlock(_block);
                return;
            }

            if (_leafIsVertexColored)
            {
                // 頂点カラーの葉っぱ: _BaseColor は明るさの掛け算
                var tint = _dimmed ? new Color(0.5f, 0.5f, 0.5f) : _leafTint;
                SetColor(_leaf, tint);
            }
            else
            {
                var baseColor = LeafColor;
                var tint = _dimmed ? new Color(0.5f, 0.5f, 0.5f) : _leafTint;
                SetColor(_leaf, baseColor * tint);
            }
        }

        private void ApplyFace(bool force)
        {
            if (_face == null) return;
            int cell = (int)(_blinkRemaining > 0f ? FaceExpression.Blink : Expression);
            if (!force && cell == _shownCell) return;
            _shownCell = cell;
            _face.GetPropertyBlock(_block);
            _block.Clear();
            _block.SetTexture(FaceTexId, Look.Face);
            _block.SetFloat(CellId, cell);
            _block.SetColor(TintId, _dimmed ? new Color(0.7f, 0.7f, 0.7f, 1f) : Color.white);
            _face.SetPropertyBlock(_block);
        }

        private void SetColor(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            _block.Clear();
            _block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(_block);
        }

        private static Renderer Part(PrimitiveType type, string name, Transform parent, Material material, Color color)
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
            return renderer;
        }
    }
}

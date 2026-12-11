using System.Collections.Generic;
using NagaRace.Domain.Race;
using NagaRace.Presentation.Characters;
using NagaRace.Presentation.Race;
using UnityEngine;

namespace NagaRace.Presentation.Main
{
    /// <summary>ならしをした後の反応（結果に合わせた表情と動き）。</summary>
    public enum TrainingReaction
    {
        None,
        /// <summary>能力が伸びた（喜んで跳ねる）。</summary>
        Grew,
        /// <summary>あまり伸びなかった。</summary>
        NoGain,
        /// <summary>へとへと。</summary>
        Tired,
        /// <summary>ケガをした。</summary>
        Hurt,
        /// <summary>休養で元気になった。</summary>
        Rested,
    }

    /// <summary>
    /// 育成画面の主役（03 §4）。池のほとりで、選んだならしに合わせてキャラが動く。
    /// 小道具（しずく・お日さま・風・岩・稽古の杭 など）は仮の形で、正式アセットに差し替えられるよう、ここで組み立てる。
    /// 見た目だけの演出で、育成の結果（TrainingResolver）には関わらない。
    /// </summary>
    public sealed class TrainingPerformer : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        /// <summary>ならしを「する」ときの、張り切って動く秒数。</summary>
        private const float ActionSeconds = 1.5f;
        private const float ReactionSeconds = 2.8f;

        private RacerView _view;
        private Material _body;
        private Material _marker;
        private Transform _props;
        private readonly List<Transform> _parts = new List<Transform>();
        private Vector3 _center;
        private float _phase;
        private float _expressionTimer;
        private int _expressionIndex;
        private float _actionTime = -1f;
        private float _actionSeconds = ActionSeconds;
        private float _reactionTime = -1f;
        /// <summary>反応の顔と動きを止めずに続ける（リザルトの顔見せ）。</summary>
        private bool _hold;
        private FaceExpression? _holdFace;
        private TrainingReaction _reaction;
        private float _nextSplash;
        private int _lastSparringBeat = -1;
        private int _lastTackleBeat = -1;

        public string CharacterId { get; private set; }
        public string TrainingId { get; private set; }
        /// <summary>疲れがたまっている（ときどき疲れた顔になる）。</summary>
        public bool Weary { get; set; }
        public RacerView View => _view;
        /// <summary>今の反応（テスト用）。</summary>
        public TrainingReaction Reaction => _reactionTime >= 0f ? _reaction : TrainingReaction.None;
        /// <summary>ならしを張り切ってしている最中か（演出の進み具合を見る）。</summary>
        public bool IsActing => _actionTime >= 0f;

        public static TrainingPerformer Create(Transform parent, string characterId, RacerView view, Vector3 center, Material body, Material marker)
        {
            var go = new GameObject("TrainingPerformer");
            go.transform.SetParent(parent, false);
            var performer = go.AddComponent<TrainingPerformer>();
            performer.CharacterId = characterId;
            performer._view = view;
            performer._center = center;
            performer._body = body;
            performer._marker = marker != null ? marker : body;
            view.transform.SetParent(go.transform, false);
            view.transform.localScale = Vector3.one * 1.6f;
            if (view.Rig != null)
            {
                view.Rig.FaceCameraAmount = 0.85f;
                // 体の動きはならしに合わせてここで決める（表情を変えるたびに跳ねたりしないように）
                view.Rig.MotionFollowsExpression = false;
            }
            performer._props = new GameObject("Props").transform;
            performer._props.SetParent(go.transform, false);
            return performer;
        }

        /// <summary>見せるならしを切り替える（同じなら何もしない。結果の反応は続ける）。</summary>
        public void SetTraining(string trainingId)
        {
            if (TrainingId == trainingId && !_hold) return;
            TrainingId = trainingId;
            _hold = false;
            _holdFace = null;
            _phase = 0f;
            _expressionIndex = 0;
            _expressionTimer = 0f;
            _actionTime = -1f;
            _reactionTime = -1f;
            _view.SetFurnacePhase(FurnacePhase.Ready);
            if (_view.Rig != null) _view.Rig.BaseMotion = MotionFor(trainingId);
            BuildProps();
        }

        /// <summary>ならしごとの体の動き（骨のアニメーション。正式モデルのときだけ効く）。</summary>
        public static CharacterMotion MotionFor(string trainingId)
        {
            switch (trainingId)
            {
                case "dew_bath":
                case "sun":
                    return CharacterMotion.Bask;
                case "wind":
                case "rapid":
                    return CharacterMotion.Brace;
                case "stream":
                case "whirlpool":
                case "rocks":
                    return CharacterMotion.Paddle;
                case "furnace_sync":
                    return CharacterMotion.Charge;
                case "rest":
                    return CharacterMotion.Sleep;
                default:
                    // ぶつかり稽古は、体当たりのたびに Tackle を1回ずつ流す
                    return CharacterMotion.Idle;
            }
        }

        /// <summary>ならしをした: 張り切って動いてから、結果に合わせて反応する。</summary>
        /// <param name="actionSeconds">張り切って動く秒数（育成の演出では長めに見せる）。</param>
        public void PlayAction(TrainingReaction reaction, float actionSeconds = ActionSeconds)
        {
            _reaction = reaction;
            _actionSeconds = Mathf.Max(0.1f, actionSeconds);
            _actionTime = 0f;
            _reactionTime = -1f;
            _expressionTimer = 0f;
        }

        /// <summary>張り切って動いている途中なら、すぐに結果の反応へ進める（演出を飛ばしたとき）。</summary>
        public void SkipToReaction()
        {
            if (_actionTime < 0f) return;
            _actionTime = -1f;
            _reactionTime = 0f;
            StartReaction();
        }

        /// <summary>
        /// ならしをせずに、気持ちの顔と動きをずっと見せる（リザルトでレースを終えた子の顔見せ。2026-11-27）。
        /// 次に SetTraining するまで続く。
        /// </summary>
        public void ShowFeeling(FaceExpression face, TrainingReaction reaction)
        {
            SetTraining(null);
            _reaction = reaction;
            _hold = true;
            _holdFace = face;
            _actionTime = -1f;
            _reactionTime = 0f;
            StartReaction();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float speed = 1f;
            if (_actionTime >= 0f)
            {
                _actionTime += dt;
                speed = 2.2f;
                if (_actionTime >= _actionSeconds)
                {
                    _actionTime = -1f;
                    _reactionTime = 0f;
                    StartReaction();
                }
            }
            else if (_reactionTime >= 0f)
            {
                _reactionTime += dt;
                speed = 0.5f;
                if (_reactionTime >= ReactionSeconds && !_hold)
                {
                    _reactionTime = -1f;
                    // 反応（へとへとはしなだれたまま止まる）から、ならしの動きへ戻す
                    if (_view.Rig != null) _view.Rig.PlayMotion(_view.Rig.BaseMotion);
                }
            }

            _phase += dt * speed;
            Animate(_phase, dt * speed);
            UpdateExpression(dt);
        }

        private void StartReaction()
        {
            if (_view.Rig != null)
            {
                switch (_reaction)
                {
                    case TrainingReaction.Grew:
                    case TrainingReaction.Rested:
                        _view.Rig.PlayMotion(CharacterMotion.Happy);
                        break;
                    case TrainingReaction.Hurt:
                        _view.Rig.PlayMotion(CharacterMotion.Hurt);
                        break;
                    case TrainingReaction.Tired:
                    case TrainingReaction.NoGain:
                        _view.Rig.PlayMotion(CharacterMotion.Tired);
                        break;
                }
            }

            switch (_reaction)
            {
                case TrainingReaction.Grew:
                    _view.Spin(1f, 0.9f);
                    break;
                case TrainingReaction.Hurt:
                    _view.Wobble(1f);
                    break;
            }

            _view.SetExpression(_holdFace ?? ReactionFace(_reaction));
        }

        private static FaceExpression ReactionFace(TrainingReaction reaction)
        {
            switch (reaction)
            {
                case TrainingReaction.Grew: return FaceExpression.Joy;
                case TrainingReaction.NoGain: return FaceExpression.Sad;
                case TrainingReaction.Tired: return FaceExpression.Tired;
                case TrainingReaction.Hurt: return FaceExpression.Hurt;
                case TrainingReaction.Rested: return FaceExpression.Joy;
                default: return FaceExpression.Normal;
            }
        }

        /// <summary>ならしごとの動き。position は池の中心からのずれ、forward は向き。</summary>
        private void Animate(float p, float step)
        {
            var position = Vector3.zero;
            var forward = Vector3.back;
            float roll = 0f;
            bool reacting = _reactionTime >= 0f;

            switch (TrainingId)
            {
                case "dew_bath":
                    // 朝露浴: 上から落ちるしずくを浴びて、うっとり揺れる
                    roll = Mathf.Sin(p * 1.5f) * 6f;
                    for (int i = 0; i < _parts.Count; i++)
                    {
                        float t = Mathf.Repeat(p * 0.8f + i * 0.137f, 1f);
                        var basePos = _parts[i].localPosition;
                        _parts[i].localPosition = new Vector3(basePos.x, Mathf.Lerp(4.2f, 1.1f, t), basePos.z);
                        _parts[i].localScale = Vector3.one * (t > 0.92f ? 0.05f : 0.13f);
                    }

                    break;
                case "sun":
                    // 日向ならし: お日さまの方へ向いて、ぽかぽか
                    forward = Quaternion.Euler(0f, Mathf.Sin(p * 0.5f) * 25f - 10f, 0f) * Vector3.back;
                    position.y = Mathf.Abs(Mathf.Sin(p * 1.6f)) * 0.06f;
                    if (_parts.Count > 0) _parts[0].localScale = Vector3.one * (1.1f + Mathf.Sin(p * 2f) * 0.05f);
                    if (_parts.Count > 1) _parts[1].localScale = Vector3.one * (2.3f + Mathf.Sin(p * 1.3f) * 0.2f);
                    break;
                case "wind":
                    // 風ならし: 風を受けて傾きながら踏んばる
                    roll = -10f + Mathf.Sin(p * 3.2f) * 14f;
                    position.x = Mathf.Sin(p * 1.1f) * 0.25f;
                    for (int i = 0; i < _parts.Count; i++)
                    {
                        float t = Mathf.Repeat(p * 0.9f + i * 0.23f, 1f);
                        var basePos = _parts[i].localPosition;
                        _parts[i].localPosition = new Vector3(Mathf.Lerp(-4.5f, 4.5f, t), basePos.y, basePos.z);
                    }

                    break;
                case "stream":
                    // 小川流し: 流れに乗って左右へすいすい
                {
                    float x = Mathf.Sin(p * 0.9f) * 1.7f;
                    float vx = Mathf.Cos(p * 0.9f);
                    position.x = x;
                    forward = Vector3.Slerp(Vector3.back, new Vector3(Mathf.Sign(vx), 0f, 0f), Mathf.Abs(vx) * 0.8f);
                    break;
                }

                case "rapid":
                    // 激流ならし: 荒い水に揺さぶられ、しぶきを上げて耐える
                    position = new Vector3(Mathf.Sin(p * 23f) * 0.09f, Mathf.Abs(Mathf.Sin(p * 11f)) * 0.14f, Mathf.Sin(p * 17f) * 0.09f);
                    roll = Mathf.Sin(p * 13f) * 9f;
                    for (int i = 0; i < _parts.Count; i++)
                    {
                        float t = Mathf.Repeat(p * 1.4f + i * 0.21f, 1f);
                        _parts[i].localScale = Vector3.one * Mathf.Sin(t * Mathf.PI) * 0.45f;
                    }

                    if (p >= _nextSplash)
                    {
                        _nextSplash = p + 1.3f;
                        _view.Wobble(0.45f);
                    }

                    break;
                case "whirlpool":
                    // 渦ならし: 渦に沿ってぐるぐる回る
                {
                    float a = p * 2f;
                    position = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.0f;
                    forward = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                    if (_parts.Count > 0) _parts[0].localRotation = Quaternion.Euler(0f, -p * 120f, 0f);
                    break;
                }

                case "rocks":
                    // 石間抜け: 岩のあいだを縫うように進む
                {
                    float q = p * 0.7f;
                    position = new Vector3(Mathf.Sin(q) * 2f, 0f, Mathf.Cos(q * 3f) * 0.85f);
                    var velocity = new Vector3(Mathf.Cos(q) * 2f, 0f, -Mathf.Sin(q * 3f) * 3f * 0.85f);
                    forward = velocity.sqrMagnitude > 1e-4f ? velocity.normalized : Vector3.back;
                    break;
                }

                case "sparring":
                    // ぶつかり稽古: 杭へ体当たりして、はね返る
                {
                    float cycle = Mathf.Repeat(p / 1.7f, 1f);
                    int beat = Mathf.FloorToInt(p / 1.7f);
                    float x;
                    if (cycle < 0.45f) x = Mathf.Lerp(-0.6f, -1.1f, cycle / 0.45f);
                    else if (cycle < 0.55f) x = Mathf.Lerp(-1.1f, 0.55f, (cycle - 0.45f) / 0.1f);
                    else x = Mathf.Lerp(0.55f, -0.6f, (cycle - 0.55f) / 0.45f);
                    position.x = x;
                    forward = Vector3.Slerp(Vector3.back, Vector3.right, 0.65f);
                    // 体当たりの少し前から、ためて体当たりする動きを1回流す
                    if (cycle >= 0.25f && beat != _lastTackleBeat && !reacting)
                    {
                        _lastTackleBeat = beat;
                        if (_view.Rig != null) _view.Rig.PlayMotion(CharacterMotion.Tackle);
                    }

                    if (cycle >= 0.55f && beat != _lastSparringBeat && !reacting)
                    {
                        _lastSparringBeat = beat;
                        _view.Wobble(0.6f);
                        if (_parts.Count > 0) _parts[0].localRotation = Quaternion.Euler(0f, 0f, -14f);
                    }

                    if (_parts.Count > 0) _parts[0].localRotation = Quaternion.Slerp(_parts[0].localRotation, Quaternion.identity, step * 6f);
                    break;
                }

                case "furnace_sync":
                    // 葉脈炉同調: 葉脈を光らせる・休めるをくり返して、炉と呼吸を合わせる
                {
                    float cycle = Mathf.Repeat(p / 3f, 1f);
                    _view.SetFurnacePhase(cycle < 0.65f ? FurnacePhase.ActiveSafe : FurnacePhase.Ready);
                    position.y = Mathf.Abs(Mathf.Sin(p * 2.4f)) * 0.08f;
                    for (int i = 0; i < _parts.Count; i++)
                    {
                        float a = p * 2.6f + i * Mathf.PI * 2f / _parts.Count;
                        _parts[i].localPosition = new Vector3(Mathf.Cos(a) * 1.1f, 1.2f + Mathf.Sin(p * 3f + i) * 0.25f, Mathf.Sin(a) * 1.1f);
                        _parts[i].localScale = Vector3.one * (cycle < 0.65f ? 0.16f : 0.06f);
                    }

                    break;
                }

                case "rest":
                    // 休養: こてんと傾いて、すやすや
                    roll = 12f;
                    position.y = Mathf.Sin(p * 0.9f) * 0.04f;
                    for (int i = 0; i < _parts.Count; i++)
                    {
                        float t = Mathf.Repeat(p * 0.35f + i / (float)_parts.Count, 1f);
                        _parts[i].localPosition = new Vector3(0.5f + t * 0.6f + Mathf.Sin(t * 9f) * 0.08f, 2.1f + t * 1.4f, -0.2f);
                        _parts[i].localScale = Vector3.one * (0.06f + t * 0.14f) * (1f - Mathf.Clamp01((t - 0.8f) / 0.2f));
                    }

                    break;
            }

            // 結果の反応: 伸びたらぴょんぴょん、ケガはうずくまる
            if (reacting)
            {
                float r = _reactionTime;
                if (_reaction == TrainingReaction.Grew || _reaction == TrainingReaction.Rested) position.y += Mathf.Abs(Mathf.Sin(r * 7f)) * 0.35f * Mathf.Clamp01(2f - r);
                if (_reaction == TrainingReaction.Tired || _reaction == TrainingReaction.NoGain) roll += 10f;
                // 反応はカメラの方を向いて見せる
                forward = Vector3.Slerp(forward, Vector3.back, Mathf.Clamp01(r * 3f));
            }

            _view.SetPose(_center + position, forward);
            if (Mathf.Abs(roll) > 0.01f) _view.transform.rotation *= Quaternion.Euler(0f, 0f, roll);
        }

        private void UpdateExpression(float dt)
        {
            if (_reactionTime >= 0f) return;
            _expressionTimer -= dt;
            if (_expressionTimer > 0f) return;
            _expressionTimer = 2.2f;
            if (_actionTime >= 0f)
            {
                _view.SetExpression(TrainingId == "rest" ? FaceExpression.Sleepy : FaceExpression.Determined);
                return;
            }

            var faces = FacesFor(TrainingId);
            _expressionIndex = (_expressionIndex + 1) % faces.Length;
            var face = faces[_expressionIndex];
            // 疲れていると、ときどき疲れた顔になる
            if (Weary && _expressionIndex % 2 == 1 && TrainingId != "rest") face = FaceExpression.Tired;
            _view.SetExpression(face);
        }

        private static FaceExpression[] FacesFor(string trainingId)
        {
            switch (trainingId)
            {
                case "dew_bath": return new[] { FaceExpression.Love, FaceExpression.Joy, FaceExpression.Love, FaceExpression.Normal };
                case "sun": return new[] { FaceExpression.Joy, FaceExpression.Sleepy, FaceExpression.Joy, FaceExpression.Smug };
                case "wind": return new[] { FaceExpression.Determined, FaceExpression.Surprised, FaceExpression.Determined };
                case "stream": return new[] { FaceExpression.Excited, FaceExpression.Joy, FaceExpression.Normal };
                case "rapid": return new[] { FaceExpression.Desperate, FaceExpression.Determined, FaceExpression.Surprised };
                case "whirlpool": return new[] { FaceExpression.Surprised, FaceExpression.Determined, FaceExpression.Excited };
                case "rocks": return new[] { FaceExpression.Determined, FaceExpression.Normal, FaceExpression.Smug };
                case "sparring": return new[] { FaceExpression.Angry, FaceExpression.Determined, FaceExpression.Angry };
                case "furnace_sync": return new[] { FaceExpression.Determined, FaceExpression.Excited, FaceExpression.Determined };
                case "rest": return new[] { FaceExpression.Sleepy };
                default: return new[] { FaceExpression.Normal };
            }
        }

        /// <summary>ならしごとの小道具を作り直す。</summary>
        private void BuildProps()
        {
            foreach (Transform child in _props) Destroy(child.gameObject);
            _parts.Clear();
            _props.localPosition = _center;
            var random = new System.Random(TrainingId?.GetHashCode() ?? 0);
            switch (TrainingId)
            {
                case "dew_bath":
                    for (int i = 0; i < 12; i++)
                    {
                        var drop = Part(PrimitiveType.Sphere, "Dew", _marker, new Color(0.7f, 0.9f, 1f, 0.85f));
                        drop.localPosition = new Vector3((float)(random.NextDouble() - 0.5) * 1.6f, 3f, (float)(random.NextDouble() - 0.5) * 1.2f);
                        drop.localScale = new Vector3(0.11f, 0.15f, 0.11f);
                    }

                    break;
                case "sun":
                {
                    var sun = Part(PrimitiveType.Sphere, "Sun", _body, new Color(3f, 2.3f, 0.7f));
                    sun.localPosition = new Vector3(-2.6f, 3.6f, 2.2f);
                    var halo = Part(PrimitiveType.Sphere, "Halo", _marker, new Color(1f, 0.85f, 0.3f, 0.25f));
                    halo.localPosition = sun.localPosition;
                    break;
                }

                case "wind":
                    for (int i = 0; i < 7; i++)
                    {
                        var streak = Part(PrimitiveType.Cube, "Wind", _marker, new Color(1f, 1f, 1f, 0.55f));
                        streak.localPosition = new Vector3(0f, 0.5f + (float)random.NextDouble() * 2f, (float)(random.NextDouble() - 0.5) * 2.4f);
                        streak.localScale = new Vector3(1.2f + (float)random.NextDouble(), 0.035f, 0.035f);
                    }

                    break;
                case "rapid":
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI * 2f / 6f;
                        var foam = Part(PrimitiveType.Sphere, "Foam", _marker, new Color(1f, 1f, 1f, 0.8f));
                        foam.localPosition = new Vector3(Mathf.Cos(a) * 0.95f, 0.15f, Mathf.Sin(a) * 0.75f);
                    }

                    break;
                case "whirlpool":
                {
                    var swirl = Part(PrimitiveType.Cylinder, "Swirl", _marker, new Color(0.1f, 0.32f, 0.6f, 0.45f));
                    swirl.localPosition = new Vector3(0f, 0.03f, 0f);
                    swirl.localScale = new Vector3(3f, 0.01f, 3f);
                    var core = Part(PrimitiveType.Cylinder, "Core", _marker, new Color(0.05f, 0.18f, 0.4f, 0.6f));
                    core.SetParent(swirl, false);
                    core.localScale = new Vector3(0.35f, 1.2f, 0.35f);
                    break;
                }

                case "rocks":
                    for (int i = -1; i <= 1; i++)
                    {
                        var rock = Part(PrimitiveType.Sphere, "Rock", _body, new Color(0.56f, 0.55f, 0.52f));
                        rock.localPosition = new Vector3(i * 1.35f, 0.05f, 0f);
                        rock.localScale = new Vector3(0.75f, 0.5f, 0.6f);
                        rock.localRotation = Quaternion.Euler(0f, i * 40f, 8f);
                    }

                    break;
                case "sparring":
                {
                    // 稽古の杭（木の杭にわらの的）
                    var post = Part(PrimitiveType.Cylinder, "Post", _body, new Color(0.55f, 0.36f, 0.2f));
                    post.localPosition = new Vector3(1.55f, 0.55f, 0f);
                    post.localScale = new Vector3(0.38f, 0.65f, 0.38f);
                    var target = Part(PrimitiveType.Sphere, "Target", _body, new Color(0.92f, 0.8f, 0.45f));
                    target.SetParent(post, false);
                    target.localPosition = new Vector3(0f, 0.55f, 0f);
                    target.localScale = new Vector3(1.6f, 0.75f, 1.6f);
                    // 杭は根元を中心に揺らす
                    var pivot = new GameObject("PostPivot").transform;
                    pivot.SetParent(_props, false);
                    pivot.localPosition = new Vector3(1.55f, 0f, 0f);
                    post.SetParent(pivot, true);
                    _parts.Clear();
                    _parts.Add(pivot);
                    break;
                }

                case "furnace_sync":
                    for (int i = 0; i < 4; i++)
                    {
                        Part(PrimitiveType.Sphere, "Spark", _body, new Color(3f, 1.6f, 0.4f));
                    }

                    break;
                case "rest":
                    for (int i = 0; i < 3; i++)
                    {
                        Part(PrimitiveType.Sphere, "Bubble", _marker, new Color(0.95f, 0.97f, 1f, 0.7f));
                    }

                    break;
            }
        }

        private Transform Part(PrimitiveType type, string name, Material material, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(_props, false);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(block);
            _parts.Add(go.transform);
            return go.transform;
        }
    }
}

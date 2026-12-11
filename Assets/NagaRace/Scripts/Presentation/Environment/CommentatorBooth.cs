using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 川辺の実況席の2人（実況カワウソ・解説カメ）の動き（見た目だけ。レースには影響しない）。
    /// ふだんはゆっくり息をするように揺れ、話した人は表情に合わせて動く。話していない人は話し手のほうを少し向く。
    /// 表情の番号は CommentatorPortraits と同じ（実況 0 通常 / 1 興奮 / 2 笑い、解説 0 通常 / 1 考え中 / 2 びっくり）。
    /// </summary>
    public sealed class CommentatorBooth : MonoBehaviour
    {
        private const float ReactSeconds = 1.4f;
        private static readonly int SkyAmbient = Shader.PropertyToID("_SkyAmbient");
        private static readonly int GroundAmbient = Shader.PropertyToID("_GroundAmbient");

        private Transform _announcer;
        private Transform _analyst;
        private Pose _announcerBase;
        private Pose _analystBase;
        private Vector3 _announcerScale;
        private Vector3 _analystScale;

        private bool _analystSpeaking;
        private int _mood;
        private float _age = -1f;

        /// <summary>今しゃべっているのが解説か（テスト用）。</summary>
        public bool AnalystSpeaking => _analystSpeaking;

        /// <summary>最後に話してからの秒数（話していなければ負）。テスト用。</summary>
        public float ReactionAge => _age;

        public void Configure(Transform announcer, Transform analyst)
        {
            _announcer = announcer;
            _analyst = analyst;
            _announcerBase = new Pose(announcer.localPosition, announcer.localRotation);
            _analystBase = new Pose(analyst.localPosition, analyst.localRotation);
            _announcerScale = announcer.localScale;
            _analystScale = analyst.localScale;

            // 席は川のほうを向くので、太陽が後ろになると顔が影になる。2人だけ環境光を明るくして、顔が暗くならないようにする
            // （NagaRace/VertexColorLit は太陽と環境光だけで照らすため、点光源では明るくならない）
            var block = new MaterialPropertyBlock();
            block.SetColor(SkyAmbient, new Color(1.25f, 1.22f, 1.16f));
            block.SetColor(GroundAmbient, new Color(0.95f, 0.9f, 0.8f));
            foreach (var target in new[] { announcer, analyst })
            {
                var renderer = target.GetComponent<Renderer>();
                if (renderer != null) renderer.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// 実況席を映すショット（前口上の始めに使う）。川の側の斜め前から、2人の顔の高さを見る。
        /// t（0〜1）でゆっくり寄る。
        /// </summary>
        public void GetShot(float t, out Vector3 position, out Vector3 lookAt)
        {
            var root = transform;
            float scale = root.lossyScale.y;
            float distance = Mathf.Lerp(4.6f, 3.9f, Mathf.SmoothStep(0f, 1f, t)) * scale;
            position = root.position + root.forward * distance + root.right * (-0.7f * scale) + Vector3.up * (1.25f * scale);
            lookAt = root.position + Vector3.up * (0.88f * scale);
        }

        /// <summary>話し手と表情を受け取って動く。</summary>
        public void React(bool analyst, int mood)
        {
            _analystSpeaking = analyst;
            _mood = mood;
            _age = 0f;
        }

        private void Update()
        {
            if (_announcer == null || _analyst == null) return;
            float t = Time.time;
            if (_age >= 0f)
            {
                _age += Time.deltaTime;
                if (_age > ReactSeconds) _age = -1f;
            }

            Animate(_announcer, _announcerBase, _announcerScale, t, 1.1f, !_analystSpeaking, false, -1f);
            Animate(_analyst, _analystBase, _analystScale, t + 0.7f, 0.75f, _analystSpeaking, true, 1f);
        }

        /// <param name="towardOther">相手のいる向き（+1 = 右（ローカルの +X）へ向く。実況はローカル +X・解説は -X に立つ）。</param>
        private void Animate(Transform target, Pose basePose, Vector3 baseScale, float t, float breathe, bool isSpeaker, bool analyst, float towardOther)
        {
            // ふだん: 息をするような伸び縮みと、ゆっくりした左右の揺れ
            float breath = Mathf.Sin(t * breathe * Mathf.PI * 2f);
            var position = basePose.position;
            var euler = new Vector3(0f, 0f, Mathf.Sin(t * breathe * 0.5f * Mathf.PI * 2f) * 2f);
            float squash = 1f + breath * 0.015f;
            float pop = 1f;

            if (_age >= 0f)
            {
                float k = _age / ReactSeconds;
                // 出だしで強く、終わりにかけて弱める
                float fade = 1f - k * k;
                if (isSpeaker)
                {
                    // 口を動かすように、小さく上下（全員共通）
                    position.y += Mathf.Abs(Mathf.Sin(_age * 14f)) * 0.025f * fade;
                    if (!analyst && _mood == 1)
                    {
                        // 興奮: 2回ぴょんと跳ねて、前のめり
                        position.y += Mathf.Abs(Mathf.Sin(_age * Mathf.PI * 2f / 0.6f)) * 0.14f * fade;
                        euler.x += 10f * fade;
                    }
                    else if (!analyst && _mood == 2)
                    {
                        // 笑い: 体を左右に揺らす
                        euler.z += Mathf.Sin(_age * 12f) * 9f * fade;
                    }
                    else if (analyst && _mood == 1)
                    {
                        // 考え中: 首をかしげて、少し止まる
                        euler.z += 11f * Mathf.Sin(Mathf.Min(1f, _age * 3f) * Mathf.PI * 0.5f) * fade;
                    }
                    else if (analyst && _mood == 2)
                    {
                        // びっくり: 小さく跳ねて、ふくらむ
                        float jump = Mathf.Max(0f, Mathf.Sin(Mathf.Min(1f, _age / 0.35f) * Mathf.PI));
                        position.y += jump * 0.1f;
                        pop += jump * 0.08f;
                        euler.x -= 8f * fade;
                    }
                    else
                    {
                        // 通常: うなずく
                        euler.x += Mathf.Max(0f, Mathf.Sin(_age * Mathf.PI * 2f / 0.7f)) * 9f * fade;
                    }
                }
                else
                {
                    // 聞き手: 話し手のほうを少し向く
                    euler.y += 14f * towardOther * Mathf.Sin(Mathf.Min(1f, _age * 4f) * Mathf.PI * 0.5f) * fade;
                }
            }

            target.localPosition = position;
            target.localRotation = basePose.rotation * Quaternion.Euler(euler);
            target.localScale = new Vector3(baseScale.x * pop / Mathf.Sqrt(squash), baseScale.y * pop * squash, baseScale.z * pop / Mathf.Sqrt(squash));
        }
    }
}

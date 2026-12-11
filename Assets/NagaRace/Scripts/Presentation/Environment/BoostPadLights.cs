using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 加速の帯の光（見た目だけ）。板の上の矢印 ＞＞＞ に、手前から奥へ順に光が走る。浮かぶ看板の矢印は上下にゆれて明滅する。
    /// 色は HDR のオレンジ〜黄色（ブルームで光って、遠くからでも目に入る）。
    /// </summary>
    public sealed class BoostPadLights : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private Renderer[] _arrows;
        private Renderer _sign;
        private MaterialPropertyBlock _block;
        private Vector3 _signBase;

        public void Configure(Renderer[] arrows, Renderer sign)
        {
            _arrows = arrows;
            _sign = sign;
            _block = new MaterialPropertyBlock();
            if (_sign != null) _signBase = _sign.transform.localPosition;
        }

        private void Update()
        {
            if (_arrows == null) return;
            float t = Time.time;
            for (int k = 0; k < _arrows.Length; k++)
            {
                if (_arrows[k] == null) continue;
                // 0.5 秒で手前から奥へ光が走る
                float phase = Mathf.Repeat(t * 2f - k / (float)_arrows.Length, 1f);
                float on = Mathf.Pow(1f - phase, 3f);
                float level = 0.35f + on * 1.4f;
                _block.SetColor(BaseColorId, new Color(2.6f * level, 1.4f * level, 0.3f * level, 0.9f));
                _arrows[k].SetPropertyBlock(_block);
            }

            if (_sign == null) return;
            float pulse = 0.75f + 0.25f * Mathf.Sin(t * 6f);
            _block.SetColor(BaseColorId, new Color(3f * pulse, 1.6f * pulse, 0.3f * pulse, 0.95f));
            _sign.SetPropertyBlock(_block);
            _sign.transform.localPosition = _signBase + Vector3.up * Mathf.Sin(t * 2.4f) * 0.25f;
        }
    }
}

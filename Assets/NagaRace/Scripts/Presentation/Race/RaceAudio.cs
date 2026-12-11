using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// レースの効果音（仮）。正式な音素材が入るまで、コードで波形を作って鳴らす。
    /// - ファンファーレ（発走前）・カウントダウンの「ピッ」「ピーン」・歓声（スタートとゴール）・加速の帯の「シュッ」
    /// 見た目・音だけで、レースの結果には関わらない。
    /// </summary>
    public sealed class RaceAudio : MonoBehaviour
    {
        private const int Rate = 44100;
        private AudioSource _source;
        private AudioSource _crowd;
        private AudioClip _fanfare;
        private AudioClip _beep;
        private AudioClip _go;
        private AudioClip _cheer;
        private AudioClip _whoosh;
        private AudioClip _bonk;

        /// <summary>全体の音量（0〜1）。</summary>
        public float Volume { get; set; } = 0.7f;

        public void Build()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _crowd = gameObject.AddComponent<AudioSource>();
            _crowd.playOnAwake = false;
            _crowd.spatialBlend = 0f;
            _fanfare = Fanfare();
            _beep = Tone("CountBeep", 880f, 0.16f, 0.5f);
            _go = Tone("CountGo", 1320f, 0.55f, 0.55f, harmonics: 3);
            _cheer = Cheer();
            _whoosh = Whoosh();
            _bonk = Bonk();
        }

        public void PlayFanfare() => Play(_fanfare, 0.8f);
        public void PlayCountBeep() => Play(_beep, 0.6f);
        public void PlayGo() => Play(_go, 0.7f);
        public void PlayBoost() => Play(_whoosh, 0.55f);
        public void PlayBonk() => Play(_bonk, 0.6f);

        /// <summary>観客の歓声（強さ 0〜1）。</summary>
        public void PlayCheer(float strength = 1f)
        {
            if (_crowd == null || _cheer == null) return;
            _crowd.Stop();
            _crowd.clip = _cheer;
            _crowd.volume = Volume * 0.55f * Mathf.Clamp01(strength);
            _crowd.Play();
        }

        public void StopAll()
        {
            if (_source != null) _source.Stop();
            if (_crowd != null) _crowd.Stop();
        }

        private void Play(AudioClip clip, float volume)
        {
            if (_source == null || clip == null) return;
            _source.PlayOneShot(clip, volume * Volume);
        }

        // ---------------- 波形 ----------------

        /// <summary>
        /// 発走のファンファーレ（約3秒）。ラッパのような明るい音（矩形波と三角波を混ぜ、少しビブラート）。
        /// ド・ミ・ソ・ド↑ と駆け上がり、最後は和音で伸ばす。
        /// </summary>
        private static AudioClip Fanfare()
        {
            // (開始秒, 長さ秒, 音の高さ: C4 からの半音)
            var notes = new (float t, float d, int n)[]
            {
                (0.00f, 0.16f, 7), (0.18f, 0.16f, 7), (0.36f, 0.16f, 7), (0.54f, 0.42f, 12),
                (1.00f, 0.16f, 9), (1.18f, 0.16f, 11), (1.36f, 0.30f, 12), (1.70f, 0.16f, 11), (1.88f, 1.10f, 16),
                // 最後の和音（ド・ミ・ソ）
                (1.88f, 1.10f, 12), (1.88f, 1.10f, 7),
            };
            float length = 3.1f;
            var data = new float[(int)(Rate * length)];
            foreach (var (t, d, n) in notes)
            {
                float freq = 261.63f * Mathf.Pow(2f, n / 12f);
                int start = (int)(t * Rate);
                int count = (int)(d * Rate);
                for (int i = 0; i < count && start + i < data.Length; i++)
                {
                    float time = i / (float)Rate;
                    float env = Envelope(time, d, 0.012f, 0.08f);
                    float vib = 1f + Mathf.Sin(time * 2f * Mathf.PI * 5.5f) * 0.004f * Mathf.Clamp01(time * 3f);
                    float phase = time * freq * vib;
                    float square = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * phase)) * 0.35f;
                    float tri = Mathf.Abs(Mathf.Repeat(phase, 1f) * 4f - 2f) - 1f;
                    float saw = Mathf.Repeat(phase * 2f, 1f) * 2f - 1f;
                    data[start + i] += (square * 0.5f + tri * 0.6f + saw * 0.15f) * env * 0.22f;
                }
            }

            // 小太鼓の連打（最後の和音のところ）
            var random = new System.Random(7);
            for (int k = 0; k < 6; k++)
            {
                int start = (int)((1.88f + k * 0.09f) * Rate);
                for (int i = 0; i < Rate * 0.08f && start + i < data.Length; i++)
                {
                    float time = i / (float)Rate;
                    data[start + i] += ((float)random.NextDouble() * 2f - 1f) * Mathf.Exp(-time * 40f) * 0.18f;
                }
            }

            return Make("Fanfare", data);
        }

        private static AudioClip Tone(string name, float freq, float seconds, float gain, int harmonics = 1)
        {
            var data = new float[(int)(Rate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float time = i / (float)Rate;
                float env = Envelope(time, seconds, 0.004f, seconds * 0.6f);
                float v = 0f;
                for (int h = 1; h <= harmonics; h++) v += Mathf.Sin(2f * Mathf.PI * freq * h * time) / h;
                data[i] = v * env * gain * 0.5f;
            }

            return Make(name, data);
        }

        /// <summary>歓声: ゆらぐ雑音をふくらませてしぼませる（約2.5秒）。</summary>
        private static AudioClip Cheer()
        {
            float seconds = 2.6f;
            var data = new float[(int)(Rate * seconds)];
            var random = new System.Random(11);
            float low = 0f, band = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float time = i / (float)Rate;
                float noise = (float)random.NextDouble() * 2f - 1f;
                // 簡単なフィルタで「わーっ」という帯域に寄せる
                low += (noise - low) * 0.18f;
                band += (low - band) * 0.05f;
                float voice = low - band;
                float flutter = 0.75f + 0.25f * Mathf.Sin(time * 2f * Mathf.PI * 3.1f) * Mathf.Sin(time * 2f * Mathf.PI * 1.7f);
                float env = Mathf.Clamp01(time / 0.35f) * Mathf.Clamp01((seconds - time) / 1.2f);
                data[i] = voice * flutter * env * 1.6f;
            }

            return Make("Cheer", data);
        }

        /// <summary>加速の帯: 高くなっていく「シュッ」。</summary>
        private static AudioClip Whoosh()
        {
            float seconds = 0.45f;
            var data = new float[(int)(Rate * seconds)];
            var random = new System.Random(3);
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float time = i / (float)Rate;
                float noise = (float)random.NextDouble() * 2f - 1f;
                float cut = Mathf.Lerp(0.05f, 0.5f, time / seconds);
                low += (noise - low) * cut;
                float sweep = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(400f, 1400f, time / seconds) * time) * 0.25f;
                data[i] = (low * 0.8f + sweep) * Envelope(time, seconds, 0.02f, 0.25f) * 0.6f;
            }

            return Make("Whoosh", data);
        }

        /// <summary>ぶつかったとき: 低い「ボコッ」。</summary>
        private static AudioClip Bonk()
        {
            float seconds = 0.25f;
            var data = new float[(int)(Rate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float time = i / (float)Rate;
                float freq = Mathf.Lerp(220f, 90f, time / seconds);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * time) * Mathf.Exp(-time * 18f) * 0.6f;
            }

            return Make("Bonk", data);
        }

        private static float Envelope(float time, float length, float attack, float release)
        {
            float a = Mathf.Clamp01(time / Mathf.Max(1e-4f, attack));
            float r = Mathf.Clamp01((length - time) / Mathf.Max(1e-4f, release));
            return a * r;
        }

        private static AudioClip Make(string name, float[] data)
        {
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

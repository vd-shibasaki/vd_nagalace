using System;

namespace NagaRace.Domain.Race
{
    public enum RaceInputType
    {
        /// <summary>葉脈炉を始動する。</summary>
        FurnaceActivate,
        /// <summary>葉脈炉を解除する。</summary>
        FurnaceRelease,
        /// <summary>【Q-15】スタート前の予熱ゲージを止めた。Value = 止めた位置（0〜<see cref="RaceInput.PreheatScale"/>）。</summary>
        PreheatStop,
        /// <summary>【Q-31】葉っぱを引き上げて棄権する（長押し1秒の完了で送る。04 §9.4）。</summary>
        PullOut,
        /// <summary>
        /// 【Q-16 改】進路を「自分で」操作するときの左右の寄せ。Value = -1（左）/ 0（離した）/ +1（右）。
        /// 押した・離したときだけ送る（押している間は寄せ続ける。04 §5.3）。進路が「おまかせ」なら無視する。
        /// </summary>
        Steer,
    }

    /// <summary>
    /// プレイヤー入力。Tick 番号で記録し、リプレイ・非同期PvP の検証に使う（08 §6）。
    /// </summary>
    public readonly struct RaceInput : IEquatable<RaceInput>
    {
        /// <summary>予熱ゲージの位置を整数で持つときの最大値（08 §6 `preheatStop`）。</summary>
        public const int PreheatScale = 1000;

        public RaceInput(int tick, int entrantIndex, RaceInputType type, int value = 0)
        {
            Tick = tick;
            EntrantIndex = entrantIndex;
            Type = type;
            Value = value;
        }

        /// <summary>この入力が反映された Tick。</summary>
        public int Tick { get; }
        public int EntrantIndex { get; }
        public RaceInputType Type { get; }
        /// <summary>入力に付く値（予熱の止めた位置など）。</summary>
        public int Value { get; }

        public bool Equals(RaceInput other)
        {
            return Tick == other.Tick && EntrantIndex == other.EntrantIndex && Type == other.Type && Value == other.Value;
        }

        public override bool Equals(object obj)
        {
            return obj is RaceInput other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (Tick * 397) ^ (EntrantIndex * 31) ^ ((int)Type * 7) ^ Value;
        }

        public override string ToString()
        {
            return Type == RaceInputType.PreheatStop || Type == RaceInputType.Steer ? $"[{Tick}] #{EntrantIndex} {Type}={Value}" : $"[{Tick}] #{EntrantIndex} {Type}";
        }
    }
}

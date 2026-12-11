using System;

namespace NagaRace.Domain.Race
{
    public enum RaceEventType
    {
        /// <summary>Segment に入った。SegmentId = 入ったSegment。</summary>
        EnterSegment,
        /// <summary>分岐でルートを選んだ。SegmentId = 選んだSegment、Value = 候補数。</summary>
        BranchChoice,
        /// <summary>前の出走者に接触した。OtherIndex = 相手、Value = 減速前後の速度差。</summary>
        Contact,
        /// <summary>荒れた水面で姿勢を崩した。Value = 減速前の速度。</summary>
        Stumble,
        /// <summary>良い流れに乗った（Segment のゆらぎが大きくプラス）。Value = 速度倍率。</summary>
        GoodFlow,
        /// <summary>詰まりを避けて横位置を変えた。Value = 新しい目標横位置。</summary>
        LaneChange,
        /// <summary>葉脈炉の始動入力を受け付けた（起動ラグ開始）。</summary>
        FurnaceIgnite,
        /// <summary>冷却中・故障中・稼働中で始動できなかった。Value = (int)FurnacePhase。</summary>
        FurnaceRejected,
        /// <summary>葉脈炉が稼働した。</summary>
        FurnaceStart,
        /// <summary>炉の予算を使い切って RiskZone に入った（OVER FLOW）。</summary>
        FurnaceOverflow,
        /// <summary>解除した。Value = 稼働秒数。</summary>
        FurnaceRelease,
        /// <summary>故障した。Value = (int)FurnaceFailure。</summary>
        FurnaceFailureOccurred,
        /// <summary>【Q-15】予熱が決まった（最初の Tick）。Value = 炉の予算（秒）。</summary>
        PreheatDecided,
        /// <summary>【Q-15】安全ラインを超えて予熱し、熱いままスタートした。Value = 熱さ（OVER FLOW の秒数相当）。</summary>
        HotStart,
        /// <summary>【Q-15】ぴったり始動（起動ラグなし）。</summary>
        PerfectIgnition,
        /// <summary>【Q-17】流心に乗った。</summary>
        FlowCoreEntered,
        /// <summary>【Q-17】岩に当たった。Value = 減速の割合。</summary>
        RockHit,
        /// <summary>【Q-17】岩に引っかかった。Value = 止まる秒数。</summary>
        RockSnag,
        /// <summary>【Q-17】岩の裏のよどみにつかまった。</summary>
        EddyTrapped,
        /// <summary>【Q-17】渦に巻かれた。</summary>
        WhirlpoolCaught,
        /// <summary>耐久ダメージ。OtherIndex = (int)DamageCause、Value = ダメージ量。</summary>
        DurabilityDamaged,
        /// <summary>危険区間での重大事故。Value = 区間の危険度。</summary>
        CourseAccident,
        /// <summary>リタイア。Value = 進捗。</summary>
        Retire,
        /// <summary>ロスト（02 §11）。OtherIndex = (int)DamageCause。</summary>
        Lost,
        /// <summary>妨害スキルを使った。OtherIndex = 対象（渦は -1）、Value = (int)ObstructionSkill。</summary>
        SkillUsed,
        /// <summary>ゴールした。Value = ゴールタイム（秒）。</summary>
        Finish,
        /// <summary>【Q-31】引き上げて棄権した（競走中止）。Value = 進捗。</summary>
        PulledOut,
        /// <summary>【Q-10】傷みの段階が下がった。Value = 新しい段階（DamageStage）、OtherIndex = 前の段階。</summary>
        DamageStageDown,
        /// <summary>制限時間でレースを打ち切った。</summary>
        Timeout,
        /// <summary>加速の帯に乗った（04 §5.2）。</summary>
        BoostPad,
        /// <summary>コースの邪魔物（流木・水草）に当たった・入った。Value = HazardKind。</summary>
        HazardHit,
        /// <summary>悪葉っぱの落としたいがに当たった。OtherIndex = 落とした出走者、Value = いがの Id。</summary>
        ItemHit,
        /// <summary>【2026-11-27】引き波（スリップストリーム）に入った: すぐ前の相手の後ろについた。OtherIndex = 前の相手。</summary>
        Slipstream,
    }

    /// <summary>
    /// レース中の出来事。時刻は Tick 番号で持つ（04 §1.1）。
    /// View はこれを演出（通知・SE・カメラ）へ変換する。
    /// </summary>
    public readonly struct RaceEvent : IEquatable<RaceEvent>
    {
        public RaceEvent(int tick, RaceEventType type, int entrantIndex, string segmentId = null, int otherIndex = -1, double value = 0)
        {
            Tick = tick;
            Type = type;
            EntrantIndex = entrantIndex;
            SegmentId = segmentId;
            OtherIndex = otherIndex;
            Value = value;
        }

        public int Tick { get; }
        public RaceEventType Type { get; }
        public int EntrantIndex { get; }
        public string SegmentId { get; }
        public int OtherIndex { get; }
        public double Value { get; }

        public bool Equals(RaceEvent other)
        {
            return Tick == other.Tick
                && Type == other.Type
                && EntrantIndex == other.EntrantIndex
                && SegmentId == other.SegmentId
                && OtherIndex == other.OtherIndex
                && Value.Equals(other.Value);
        }

        public override bool Equals(object obj)
        {
            return obj is RaceEvent other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Tick;
                hash = hash * 31 + (int)Type;
                hash = hash * 31 + EntrantIndex;
                hash = hash * 31 + (SegmentId?.GetHashCode() ?? 0);
                hash = hash * 31 + OtherIndex;
                return hash;
            }
        }

        public override string ToString()
        {
            return $"[{Tick}] {Type} #{EntrantIndex} {SegmentId} {OtherIndex} {Value:0.###}";
        }
    }
}

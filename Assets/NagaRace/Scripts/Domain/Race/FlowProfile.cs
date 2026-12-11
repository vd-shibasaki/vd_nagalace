using System;
using System.Collections.Generic;

namespace NagaRace.Domain.Race
{
    /// <summary>川の中の岩（04 §5.2【Q-17】）。岩の裏のよどみと、両脇の速い筋は自動でできる。</summary>
    public sealed class Rock
    {
        public Rock(double lateral, double widthMeters, double offset, double lengthMeters)
        {
            if (widthMeters <= 0) throw new ArgumentException("岩の幅は正の値にしてください。");
            if (lengthMeters <= 0) throw new ArgumentException("岩の長さは正の値にしてください。");
            Lateral = lateral;
            WidthMeters = widthMeters;
            Offset = offset;
            LengthMeters = lengthMeters;
        }

        /// <summary>横位置 -1〜+1。</summary>
        public double Lateral { get; }
        public double WidthMeters { get; }
        /// <summary>Segment の始点からの距離（m）。</summary>
        public double Offset { get; }
        public double LengthMeters { get; }
        public double End => Offset + LengthMeters;
    }

    /// <summary>
    /// 加速の帯（04 §5.2）。川底が細く絞られて水が勢いよく走る所。上を通ると少しの間だけ速くなる。
    /// 横に寄せて取りに行くかどうかが、位置取り（AI・自分で操作）の見どころになる。
    /// </summary>
    public sealed class BoostPad
    {
        public BoostPad(double lateral, double widthMeters, double offset, double lengthMeters)
        {
            if (widthMeters <= 0) throw new ArgumentException("加速の帯の幅は正の値にしてください。");
            if (lengthMeters <= 0) throw new ArgumentException("加速の帯の長さは正の値にしてください。");
            Lateral = lateral;
            WidthMeters = widthMeters;
            Offset = offset;
            LengthMeters = lengthMeters;
        }

        /// <summary>横位置 -1〜+1。</summary>
        public double Lateral { get; }
        public double WidthMeters { get; }
        /// <summary>Segment の始点からの距離（m）。</summary>
        public double Offset { get; }
        public double LengthMeters { get; }
        public double End => Offset + LengthMeters;
    }

    /// <summary>コースに置いた邪魔物の種類（04 §5.2）。</summary>
    public enum HazardKind
    {
        /// <summary>流木: ぶつかると減速して姿勢を崩す（傷はつかない）。</summary>
        Log,
        /// <summary>水草の茂み: 中にいる間は絡まって遅い。</summary>
        Weed,
        /// <summary>【2026-11-27】花いかだ（川に浮かぶ花びらのかたまり）: 触れると少しの間速い（加速の帯の小さい版）。</summary>
        Blossom,
        /// <summary>【2026-11-27】泥のにごり: 中にいる間は少し遅い（水草より軽く、姿勢は崩れない）。</summary>
        Mud,
    }

    /// <summary>
    /// コースに置いた邪魔物（流木・水草。04 §5.2）。岩と違い、よどみ・速い筋は作らない。
    /// 避けるかどうかが位置取り（AI・自分で操作）の見どころになる。
    /// </summary>
    public sealed class Hazard
    {
        public Hazard(HazardKind kind, double lateral, double widthMeters, double offset, double lengthMeters)
        {
            if (widthMeters <= 0) throw new ArgumentException("邪魔物の幅は正の値にしてください。");
            if (lengthMeters <= 0) throw new ArgumentException("邪魔物の長さは正の値にしてください。");
            Kind = kind;
            Lateral = lateral;
            WidthMeters = widthMeters;
            Offset = offset;
            LengthMeters = lengthMeters;
        }

        public HazardKind Kind { get; }
        /// <summary>横位置 -1〜+1。</summary>
        public double Lateral { get; }
        public double WidthMeters { get; }
        /// <summary>Segment の始点からの距離（m）。</summary>
        public double Offset { get; }
        public double LengthMeters { get; }
        public double End => Offset + LengthMeters;
    }

    /// <summary>川の渦（04 §5.2）。捕まると回されて遅れる。浮力が高いほど抜けやすい。</summary>
    public sealed class Whirlpool
    {
        public Whirlpool(double lateral, double radius, double from, double to, double strength)
        {
            Lateral = lateral;
            Radius = radius;
            From = from;
            To = to;
            Strength = strength;
        }

        /// <summary>中心の横位置 -1〜+1。</summary>
        public double Lateral { get; }
        /// <summary>横方向の半径（横位置の単位）。</summary>
        public double Radius { get; }
        /// <summary>Segment 内の範囲（0〜1）。</summary>
        public double From { get; }
        public double To { get; }
        /// <summary>強さ 0〜1。</summary>
        public double Strength { get; }
    }

    /// <summary>
    /// 川の横断面の流れの地図（04 §5.2【Q-17】）。流心・岸・渦・岩を持つ。
    /// 物理演算は使わず、横位置と Segment 内の距離から流速の倍率を決める。
    /// </summary>
    public sealed class FlowProfile
    {
        public static readonly FlowProfile Flat = new FlowProfile(0, 0, 0.5, 0, 0, 0, null, null);

        public FlowProfile(
            double coreLateralStart,
            double coreLateralEnd,
            double coreWidth,
            double coreBoost,
            double bankWidth,
            double bankSlow,
            IReadOnlyList<Whirlpool> whirlpools,
            IReadOnlyList<Rock> rocks,
            IReadOnlyList<BoostPad> boosts = null,
            IReadOnlyList<Hazard> hazards = null)
        {
            CoreLateralStart = coreLateralStart;
            CoreLateralEnd = coreLateralEnd;
            CoreWidth = Math.Max(0.05, coreWidth);
            CoreBoost = coreBoost;
            BankWidth = bankWidth;
            BankSlow = bankSlow;
            Whirlpools = whirlpools ?? Array.Empty<Whirlpool>();
            Rocks = rocks ?? Array.Empty<Rock>();
            Boosts = boosts ?? Array.Empty<BoostPad>();
            Hazards = hazards ?? Array.Empty<Hazard>();
        }

        /// <summary>流心の横位置（Segment の始点・終点。間は線形補間）。カーブでは外側に寄る。</summary>
        public double CoreLateralStart { get; }
        public double CoreLateralEnd { get; }
        /// <summary>流心の半幅（横位置の単位）。</summary>
        public double CoreWidth { get; }
        /// <summary>流心の中心での流速の上乗せ（例 0.08 = +8%）。</summary>
        public double CoreBoost { get; }
        /// <summary>岸の遅い帯の幅（横位置の単位。両端から）。</summary>
        public double BankWidth { get; }
        /// <summary>岸際での流速の減り（例 0.15 = −15%）。</summary>
        public double BankSlow { get; }
        public IReadOnlyList<Whirlpool> Whirlpools { get; }
        public IReadOnlyList<Rock> Rocks { get; }
        /// <summary>加速の帯。</summary>
        public IReadOnlyList<BoostPad> Boosts { get; }
        /// <summary>流木・水草などの邪魔物。</summary>
        public IReadOnlyList<Hazard> Hazards { get; }

        public bool IsFlat => CoreBoost == 0 && BankSlow == 0 && Whirlpools.Count == 0 && Rocks.Count == 0 && Boosts.Count == 0 && Hazards.Count == 0;

        public double CoreLateralAt(double t) => CoreLateralStart + (CoreLateralEnd - CoreLateralStart) * Math.Max(0, Math.Min(1, t));

        /// <summary>流心にどれだけ近いか 0〜1（中心で 1）。</summary>
        public double CoreProximity(double lateral, double t)
        {
            double d = Math.Abs(lateral - CoreLateralAt(t)) / CoreWidth;
            if (d >= 1) return 0;
            // なだらかな山形（smoothstep の反転）
            return 1.0 - d * d * (3.0 - 2.0 * d);
        }

        /// <summary>岸にどれだけ近いか 0〜1（岸際で 1）。</summary>
        public double BankProximity(double lateral)
        {
            if (BankWidth <= 0) return 0;
            double toEdge = 1.0 - Math.Abs(lateral);
            return toEdge >= BankWidth ? 0 : 1.0 - toEdge / BankWidth;
        }

        /// <summary>この位置の渦。無ければ null。</summary>
        public Whirlpool WhirlpoolAt(double lateral, double t)
        {
            foreach (var w in Whirlpools)
            {
                if (t >= w.From && t <= w.To && Math.Abs(lateral - w.Lateral) <= w.Radius) return w;
            }

            return null;
        }
    }
}

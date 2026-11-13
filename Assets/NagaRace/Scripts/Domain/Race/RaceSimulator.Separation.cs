using System;

namespace NagaRace.Domain.Race
{
    /// <summary>
    /// 葉っぱ同士の重なりを解く（04 §6 接触の続き）。物理演算は使わない（Q-17）。
    /// 葉っぱの体を「横幅 racerWidthMeters × 長さ racerLengthMeters」の箱とみなし、移動のあとに重なった組を押し離す。
    /// - 横の重なりが浅い（並んでいる）: 左右に押し離す。押している側の横移動はあきらめさせる（相手を押しのけて進ませない）
    /// - 横の重なりが深い（ほぼ真後ろ）: 後ろの葉っぱを前の葉っぱのすぐ後ろまで下げ、速さを前にそろえる
    /// 組は出走者番号の順に処理する（同 Seed・同入力なら同じ結果）。
    /// </summary>
    public sealed partial class RaceSimulator
    {
        /// <summary>重なりの解消を繰り返す最大回数（押し離した先で別の相手と重なる場合のため）。</summary>
        private const int SeparationPasses = 3;

        /// <summary>押し離すときの余白（m）。ちょうど接した状態で毎Tick重なり判定が出ないようにする。</summary>
        private const double SeparationMarginMeters = 0.02;

        private void ResolveOverlaps()
        {
            var lane = _balance.Lane;
            if (lane.RacerLengthMeters <= 0 || lane.RacerWidthMeters <= 0) return;

            for (int pass = 0; pass < SeparationPasses; pass++)
            {
                bool moved = false;
                for (int i = 0; i < _racers.Count; i++)
                {
                    for (int j = i + 1; j < _racers.Count; j++)
                    {
                        moved |= Separate(_racers[i], _racers[j], lane.RacerWidthMeters, lane.RacerLengthMeters);
                    }
                }

                if (!moved) break;
            }
        }

        private bool Separate(RacerState a, RacerState b, double width, double length)
        {
            if (a.IsOut || b.IsOut) return false;
            if (!TryGap(a, b, out double gap)) return false;

            var back = gap >= 0 ? a : b;
            var front = gap >= 0 ? b : a;
            double overlapZ = length - Math.Abs(gap);
            if (overlapZ <= 0) return false;

            double dx = LateralMeters(front.Segment, front.Lateral) - LateralMeters(back.Segment, back.Lateral);
            double overlapX = width - Math.Abs(dx);
            if (overlapX <= 0) return false;

            if (overlapX < overlapZ && PushSideways(back, front, dx, overlapX + SeparationMarginMeters)) return true;

            // ほぼ真後ろ（または横に逃げ場がない）: 後ろの葉っぱを下げる
            back.Offset = Math.Max(0, back.Offset - overlapZ - SeparationMarginMeters);
            back.Progress = back.Segment.ProgressAt(back.Offset);
            back.CurrentSpeed = Math.Min(back.CurrentSpeed, front.CurrentSpeed);
            return true;
        }

        /// <summary>a から見た b の前後の距離（m。b が前なら正）。同じ Segment か、予定している次の Segment にいる相手だけ。</summary>
        private static bool TryGap(RacerState a, RacerState b, out double gap)
        {
            if (a.Segment == b.Segment)
            {
                gap = b.Offset - a.Offset;
                return true;
            }

            if (a.PlannedNext == b.Segment)
            {
                gap = a.Segment.Length - a.Offset + b.Offset;
                return true;
            }

            if (b.PlannedNext == a.Segment)
            {
                gap = -(b.Segment.Length - b.Offset + a.Offset);
                return true;
            }

            gap = 0;
            return false;
        }

        /// <summary>左右に need m 押し離す。壁までの余裕が足りなければ false。</summary>
        private bool PushSideways(RacerState back, RacerState front, double dx, double need)
        {
            double halfBack = HalfFree(back.Segment);
            double halfFront = HalfFree(front.Segment);
            if (halfBack <= 0.01 || halfFront <= 0.01) return false;

            // front を dir の向きへ、back を反対へ。真横に重なっていたら番号で決める（処理順に依存させない）
            double dir = dx > 0 ? 1.0 : (dx < 0 ? -1.0 : (front.Index < back.Index ? 1.0 : -1.0));
            double roomFront = (dir > 0 ? 1.0 - front.Lateral : front.Lateral + 1.0) * halfFront;
            double roomBack = (dir > 0 ? back.Lateral + 1.0 : 1.0 - back.Lateral) * halfBack;
            if (roomFront + roomBack < need) return false;

            double moveFront = Math.Min(roomFront, Math.Max(need / 2.0, need - roomBack));
            double moveBack = need - moveFront;
            front.Lateral += dir * moveFront / halfFront;
            back.Lateral -= dir * moveBack / halfBack;

            // 相手へ向かって横移動していた側はあきらめる（押しのけて進むと重なり続けるため）。次の判断で別の筋を探す
            if ((back.TargetLateral - back.Lateral) * dir > 0) back.TargetLateral = back.Lateral;
            if ((front.TargetLateral - front.Lateral) * dir < 0) front.TargetLateral = front.Lateral;
            return true;
        }

        private double HalfFree(FlowSegment segment)
        {
            return Math.Max(0, (segment.Width - _balance.Lane.RacerWidthMeters) / 2.0);
        }
    }
}

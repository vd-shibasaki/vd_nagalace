using System;
using System.Collections.Generic;
using System.Linq;
using NagaRace.Application.Race;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;

namespace NagaRace.Application.Game
{
    /// <summary>出走表の印（予想。16 U-06）。</summary>
    public enum ForecastMark
    {
        None,
        /// <summary>◎ 本命。</summary>
        Favorite,
        /// <summary>○ 対抗。</summary>
        Rival,
        /// <summary>▲ 単穴。</summary>
        Outsider,
        /// <summary>△ 連下。</summary>
        Contender,
    }

    /// <summary>1体ぶんの予想。</summary>
    public sealed class EntrantForecast
    {
        public int EntrantIndex { get; set; }
        /// <summary>見えている能力と川の相性だけで見積もった所要時間（秒）。順位付けにだけ使う。</summary>
        public double EstimatedSeconds { get; set; }
        /// <summary>予想の順位（1始まり）。</summary>
        public int ForecastRank { get; set; }
        public ForecastMark Mark { get; set; }
        /// <summary>この川で効く適性のうち、一番得意なもの（なければ null）。</summary>
        public AffinityType? Strength { get; set; }
        /// <summary>この川で効く適性のうち、一番苦手なもの（なければ null）。</summary>
        public AffinityType? Weakness { get; set; }
    }

    /// <summary>
    /// 出走表の予想（16 U-06。ダビスタの出馬表の印に当たる）。
    /// 見えている値（主能力・適性・成長期）だけで見積もり、調子・疲労は使わない（12 数値で出さないもの）。
    /// そのため予想は外れることがある（調子・ゆらぎ・炉・事故はレースで決まる）。乱数は使わない。
    /// </summary>
    public static class EntryForecast
    {
        public static List<EntrantForecast> Evaluate(RaceRequest request, BalanceConfig balance)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            var speed = new SpeedCalculator(balance, request.Conditions, request.Course);
            var relevant = RelevantAffinities(request.Course, balance, speed.DistanceAffinity);
            var t = balance.Stats.RankThresholds;
            int strongMin = t["B"];
            int weakMax = t["D"];

            var list = new List<EntrantForecast>();
            for (int i = 0; i < request.Entrants.Count; i++)
            {
                var e = request.Entrants[i];
                var f = new EntrantForecast { EntrantIndex = i, EstimatedSeconds = EstimateSeconds(e, request.Course, speed, balance) };
                AffinityType best = relevant[0], worst = relevant[0];
                foreach (var a in relevant)
                {
                    if (e.Affinities[a] > e.Affinities[best]) best = a;
                    if (e.Affinities[a] < e.Affinities[worst]) worst = a;
                }

                if (e.Affinities[best] >= strongMin) f.Strength = best;
                if (e.Affinities[worst] < weakMax) f.Weakness = worst;
                list.Add(f);
            }

            // 速い順に印を付ける。同じ見積もりなら枠順（再現性のため）
            var order = list.OrderBy(f => f.EstimatedSeconds).ThenBy(f => f.EntrantIndex).ToList();
            for (int r = 0; r < order.Count; r++)
            {
                order[r].ForecastRank = r + 1;
                order[r].Mark = r == 0 ? ForecastMark.Favorite : r == 1 ? ForecastMark.Rival : r == 2 ? ForecastMark.Outsider : r <= 4 ? ForecastMark.Contender : ForecastMark.None;
            }

            return list;
        }

        /// <summary>
        /// スタートからゴールまでの所要時間の見積もり（進路選択と同じ期待速度 + 姿勢崩れの期待損失。04 §5）。
        /// 分かれ道では、その葉っぱにとって速い方を選ぶ。
        /// </summary>
        private static double EstimateSeconds(RaceEntrant entrant, RaceCourse course, SpeedCalculator speed, BalanceConfig balance)
        {
            double factor = speed.PublicStaticFactor(entrant);
            double total = 0;
            var segment = course.StartSegment;
            int guard = course.Segments.Count + 1;
            while (segment != null && guard-- > 0)
            {
                total += SegmentSeconds(entrant, segment, factor, speed, balance);
                if (segment.Next.Count == 0) break;
                var next = segment.Next[0];
                double best = SegmentSeconds(entrant, next, factor, speed, balance);
                for (int i = 1; i < segment.Next.Count; i++)
                {
                    double s = SegmentSeconds(entrant, segment.Next[i], factor, speed, balance);
                    if (s < best)
                    {
                        best = s;
                        next = segment.Next[i];
                    }
                }

                segment = next;
            }

            return total;
        }

        private static double SegmentSeconds(RaceEntrant entrant, FlowSegment segment, double factor, SpeedCalculator speed, BalanceConfig balance)
        {
            double seconds = segment.Length / Math.Max(0.01, speed.ExpectedSpeed(entrant, factor, segment));
            double stumbles = seconds * speed.StumbleHazardPerSecond(entrant, segment);
            return seconds + stumbles * balance.Route.StumbleTimeLossSeconds;
        }

        /// <summary>この川で効く適性（距離は必ず効く。地形はその区間があるときだけ）。先頭は距離。</summary>
        public static List<AffinityType> RelevantAffinities(RaceCourse course, BalanceConfig balance, AffinityType distance)
        {
            var list = new List<AffinityType> { distance };
            if (course.Segments.Any(s => s.HasTag(SegmentTags.Rapid))) list.Add(AffinityType.Rapid);
            if (course.Segments.Any(s => s.HasTag(SegmentTags.Whirlpool))) list.Add(AffinityType.Whirlpool);
            if (course.Segments.Any(s => s.HasTag(SegmentTags.Narrow))) list.Add(AffinityType.Narrow);
            if (course.Segments.Any(s => s.WaterDepth >= balance.Affinity.DeepWaterDepthMin)) list.Add(AffinityType.Deep);
            return list;
        }

        public static string MarkSymbol(ForecastMark mark)
        {
            switch (mark)
            {
                case ForecastMark.Favorite: return "◎";
                case ForecastMark.Rival: return "○";
                case ForecastMark.Outsider: return "▲";
                case ForecastMark.Contender: return "△";
                default: return string.Empty;
            }
        }

        public static string AffinityLabel(AffinityType type)
        {
            switch (type)
            {
                case AffinityType.Rapid: return "激流";
                case AffinityType.Whirlpool: return "渦";
                case AffinityType.Narrow: return "狭所";
                case AffinityType.Deep: return "深み";
                case AffinityType.Sprint: return "短い川";
                case AffinityType.Middle: return "中くらいの川";
                default: return "長い川";
            }
        }

        /// <summary>AI作戦の説明（03 §6、04 §5.2・§8.5）。作戦は位置取りと、おまかせ炉の回し方に効く。</summary>
        public static string StyleSummary(AiStyle style)
        {
            switch (style)
            {
                case AiStyle.Safe: return "岸寄りを進み、岩から離れる。炉は控えめ";
                case AiStyle.Aggressive: return "流心や岩の脇の速い筋を狙う。炉は長く回す";
                default: return "流れを見て、速さと安全のつり合いをとる";
            }
        }

        /// <summary>
        /// 出走前の語り手のひとこと（予想の読み方を伝える。調子は数値でも段階名でも出さない）。
        /// </summary>
        public static string NarratorComment(IReadOnlyList<EntrantForecast> forecasts, RaceRequest request, int playerIndex)
        {
            var player = forecasts.First(f => f.EntrantIndex == playerIndex);
            var favorite = forecasts.First(f => f.ForecastRank == 1);
            string favoriteName = request.Entrants[favorite.EntrantIndex].Name;
            string strength = player.Strength.HasValue ? $"{AffinityLabel(player.Strength.Value)}が得意なのは心強い。" : string.Empty;
            string weakness = player.Weakness.HasValue ? $"{AffinityLabel(player.Weakness.Value)}は苦手だから、無理はしないで。" : string.Empty;
            if (player.ForecastRank == 1) return $"いちばん手強いと見られているのは、この子だ。{strength}{weakness}";
            if (player.ForecastRank <= 3) return $"{favoriteName}がいちばんの相手。勝負所しだいで届く。{strength}{weakness}";
            return $"相手は強い。{favoriteName}たちに挑む一戦になる。{strength}{weakness}";
        }

        /// <summary>
        /// 【16 U-10】リザルトの語り手のひとこと。着順と出走前の予想順位、着差で決まる（乱数は使わない）。
        /// 引き上げ・ロスト・リタイアは別の言葉を使うので null。
        /// </summary>
        public static string ResultComment(int rank, bool finished, int forecastRank, double marginSeconds)
        {
            if (!finished || rank <= 0) return null;
            if (rank == 1)
            {
                if (forecastRank == 1) return "本命の重圧に、きっちり応えた！";
                if (forecastRank >= 4) return "まさかの大金星！ 予想をひっくり返した！";
                if (marginSeconds < 0.3) return "最後まで競り合って、わずかに前へ出た！";
                return "勝った！ 狙いどおりの走りだった。";
            }

            if (marginSeconds < 0.3) return "ほんの紙一重だった…！ 次は届く。";
            if (forecastRank > 0 && rank + 2 <= forecastRank) return "予想を上回る走りだ。この子、力をつけてきている。";
            if (rank <= 3) return "あと一歩。勝負所での炉の使い方しだいで届く。";
            if (forecastRank > 0 && rank >= forecastRank + 3) return "力を出しきれなかった。流れが悪かったか、調子のせいか…";
            return "相手は強かった。鍛えて、また挑もう。";
        }
    }
}

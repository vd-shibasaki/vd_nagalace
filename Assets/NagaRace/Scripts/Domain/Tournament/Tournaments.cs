using System;
using System.Collections.Generic;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NagaRace.Domain.Training;

namespace NagaRace.Domain.Tournament
{
    /// <summary>【2026-11-27】大会の時間帯（見た目だけ。勝敗には効かない）。大会ごとに決まっている。</summary>
    public enum TimeOfDay
    {
        /// <summary>昼（既定）。</summary>
        Day,
        /// <summary>早朝（朝もや・低い日ざし）。</summary>
        Morning,
        /// <summary>夕方（夕焼け）。</summary>
        Evening,
        /// <summary>夜（月明かり・ちょうちん）。</summary>
        Night,
    }

    /// <summary>大会の定義（12 Tournament）。</summary>
    public sealed class TournamentDefinition
    {
        public TournamentDefinition(string id, string name, int grade, string courseId, int npcStatOffset, int prize = 0,
            IReadOnlyList<GrowthPhase> phases = null, bool oncePerLife = false, TimeOfDay timeOfDay = TimeOfDay.Day)
        {
            TimeOfDay = timeOfDay;
            Prize = Math.Max(0, prize);
            Phases = phases ?? Array.Empty<GrowthPhase>();
            OncePerLife = oncePerLife;
            Id = id;
            Name = name;
            Grade = grade;
            CourseId = courseId;
            NpcStatOffset = npcStatOffset;
        }

        public string Id { get; }
        public string Name { get; }
        /// <summary>格【Q-33】。<see cref="Grades"/> の定数（1 新葉戦 / 2 地方 / 3 重賞 / 4 G1 / 5 MOST HIGHER RIVER）。</summary>
        public int Grade { get; }
        /// <summary>1着の賞金（コイシ）。</summary>
        public int Prize { get; }
        /// <summary>【Q-35】出られる成長フェーズ（若葉三冠）。空ならどのフェーズでも出られる。</summary>
        public IReadOnlyList<GrowthPhase> Phases { get; }
        /// <summary>【Q-35】一生に一度しか挑めない（若葉三冠）。</summary>
        public bool OncePerLife { get; }
        public string CourseId { get; }
        /// <summary>NPC の強さ帯（系統の能力レンジに加算）。</summary>
        public int NpcStatOffset { get; }

        public string GradeLabel => Grades.Label(Grade);

        /// <summary>【2026-11-27】時間帯（見た目だけ）。</summary>
        public TimeOfDay TimeOfDay { get; }

        public static string TimeOfDayLabel(TimeOfDay time)
        {
            switch (time)
            {
                case TimeOfDay.Morning: return "早朝";
                case TimeOfDay.Evening: return "夕方";
                case TimeOfDay.Night: return "夜";
                default: return "昼";
            }
        }
    }

    /// <summary>大会の格（Q-33。08 の格のキー Debut / Local / Graded / G1 / MostHigherRiver）。</summary>
    public static class Grades
    {
        public const int Debut = 1;
        public const int Local = 2;
        public const int Graded = 3;
        public const int G1 = 4;
        public const int MostHigherRiver = 5;

        public static string Label(int grade)
        {
            switch (grade)
            {
                case Debut: return "新葉戦";
                case Local: return "地方";
                case Graded: return "重賞";
                case G1: return "G1";
                default: return "最高峰";
            }
        }

        /// <summary>設定ファイルで使う格のキー（08: Debut / Local / Graded / G1 / MostHigherRiver）。</summary>
        public static string Key(int grade)
        {
            switch (grade)
            {
                case Debut: return "Debut";
                case Local: return "Local";
                case Graded: return "Graded";
                case G1: return "G1";
                default: return "MostHigherRiver";
            }
        }

        /// <summary>格による流れの速さの倍率（04 §2.2。格が上ほど速い）。設定に無ければ 1.0。</summary>
        public static double FlowSpeedMultiplier(int grade, GradeBalance balance)
        {
            var table = balance?.FlowSpeedMultiplier;
            return table != null && table.TryGetValue(Key(grade), out double v) && v > 0 ? v : 1.0;
        }
    }

    /// <summary>賞金（Q-33・Q-34）。着順と格で決まる。引き上げ・ロスト・リタイアは賞金なし（02 §2.2）。</summary>
    public static class PrizeRules
    {
        public static int PrizeFor(TournamentDefinition t, RacePlacing placing, GradeBalance balance)
        {
            if (placing == null || !placing.Finished || placing.PulledOut || placing.Lost || placing.Retired) return 0;
            var rates = balance.PlaceRates ?? Array.Empty<double>();
            int index = placing.Rank - 1;
            if (index < 0 || index >= rates.Length) return 0;
            return (int)Math.Round(t.Prize * rates[index]);
        }
    }

    /// <summary>大会一覧と開催スケジュール。</summary>
    public sealed class TournamentCatalog
    {
        private readonly Dictionary<string, TournamentDefinition> _byId = new Dictionary<string, TournamentDefinition>();

        public TournamentCatalog(IReadOnlyList<TournamentDefinition> tournaments, int raceDayOfWeek, IReadOnlyList<IReadOnlyList<string>> weekly)
        {
            Tournaments = tournaments;
            RaceDayOfWeek = raceDayOfWeek;
            Weekly = weekly;
            foreach (var t in tournaments) _byId[t.Id] = t;
        }

        public IReadOnlyList<TournamentDefinition> Tournaments { get; }
        public int RaceDayOfWeek { get; }
        public IReadOnlyList<IReadOnlyList<string>> Weekly { get; }

        public TournamentDefinition Get(string id)
        {
            if (!_byId.TryGetValue(id, out var t)) throw new KeyNotFoundException($"大会 '{id}' がありません。");
            return t;
        }
    }

    /// <summary>開催日・出走資格（03 §5 Race Calendar）。</summary>
    public static class TournamentSchedule
    {
        public static bool IsRaceDay(GameDate date, TournamentCatalog catalog)
        {
            return date.DayOfWeek == catalog.RaceDayOfWeek;
        }

        /// <summary>その日に開かれる大会（レースの日でなければ空）。</summary>
        public static IReadOnlyList<TournamentDefinition> Offerings(GameDate date, int daysPerWeek, TournamentCatalog catalog)
        {
            var list = new List<TournamentDefinition>();
            if (!IsRaceDay(date, catalog) || catalog.Weekly.Count == 0) return list;
            int weekIndex = (date.Day - 1) / Math.Max(1, daysPerWeek);
            foreach (var id in catalog.Weekly[weekIndex % catalog.Weekly.Count])
            {
                list.Add(catalog.Get(id));
            }

            return list;
        }

        /// <summary>today 以降で最初のレースの日。</summary>
        public static int NextRaceDay(int today, int daysPerWeek, TournamentCatalog catalog)
        {
            int dayOfWeek = (today - 1) % daysPerWeek + 1;
            int offset = (catalog.RaceDayOfWeek - dayOfWeek + daysPerWeek) % daysPerWeek;
            return today + offset;
        }

        /// <summary>
        /// 出走資格（Q-33: 葉っぱごとの獲得賞金で格が決まる。02 §2.2）。
        /// 新葉戦はまだ勝っていない葉っぱ、地方はだれでも、重賞・G1・最高峰は獲得賞金か上の格での勝利。
        /// </summary>
        /// <param name="day">【Q-35】成長フェーズの条件を見る日。0 以下なら見ない。</param>
        public static bool IsEligible(TournamentDefinition t, CharacterState character, GradeBalance balance, out string reason, int day = 0)
        {
            reason = null;
            if (character == null) return t.Grade <= Grades.Local;
            if (t.OncePerLife && character.HasEntered(t.Id))
            {
                reason = "一生に一度しか挑めない（もう挑んだ）";
                return false;
            }

            if (day > 0 && t.Phases.Count > 0 && !Contains(t.Phases, character.PhaseOn(day)))
            {
                reason = $"{PhaseNames(t.Phases)}の葉っぱだけ";
                return false;
            }

            int prize = character.EarnedPrize;
            switch (t.Grade)
            {
                case Grades.Debut:
                    if (character.Record.Wins == 0) return true;
                    reason = "新葉戦はまだ勝っていない葉っぱだけ";
                    return false;
                case Grades.Local:
                    return true;
                case Grades.Graded:
                    if (prize >= balance.GradedMinPrize) return true;
                    reason = $"獲得賞金 {balance.GradedMinPrize:N0}コイシ以上で出られる";
                    return false;
                case Grades.G1:
                    if (prize >= balance.G1MinPrize || character.WinsInGrade(Grades.Graded) > 0) return true;
                    reason = $"獲得賞金 {balance.G1MinPrize:N0}コイシ以上か、重賞で1勝すると出られる";
                    return false;
                default:
                    if (prize >= balance.MostHigherRiverMinPrize || character.WinsInGrade(Grades.G1) > 0) return true;
                    reason = $"G1 で1勝するか、獲得賞金 {balance.MostHigherRiverMinPrize:N0}コイシ以上で挑戦できる";
                    return false;
            }
        }

        private static bool Contains(IReadOnlyList<GrowthPhase> phases, GrowthPhase phase)
        {
            foreach (var p in phases)
            {
                if (p == phase) return true;
            }

            return false;
        }

        private static string PhaseNames(IReadOnlyList<GrowthPhase> phases)
        {
            var names = new List<string>();
            foreach (var p in phases) names.Add(GrowthProfile.Label(p) + "期");
            return string.Join("・", names);
        }
    }
}

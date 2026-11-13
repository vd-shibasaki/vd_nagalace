using System;
using System.Collections.Generic;
using NagaRace.Domain.Common;
using NagaRace.Domain.Lineage;

namespace NagaRace.Domain.Characters
{
    /// <summary>個体の状態（08 §1 status）。</summary>
    public enum CharacterStatus
    {
        Active,
        Retired,
        Lost,
        /// <summary>【v1.2】寿命で散った（枯葉期の最終日を過ぎた）。後天因子の扱いは引退と同じ（08 §1）。</summary>
        Fallen,
    }

    /// <summary>1レース分の戦績。</summary>
    public sealed class RaceHistoryEntry
    {
        public RaceHistoryEntry(int day, string courseId, int rank, long timeMilliseconds, bool retired, bool lost, bool pulledOut = false)
        {
            PulledOut = pulledOut;
            Day = day;
            CourseId = courseId;
            Rank = rank;
            TimeMilliseconds = timeMilliseconds;
            Retired = retired;
            Lost = lost;
        }

        public int Day { get; }
        public string CourseId { get; }
        public int Rank { get; }
        /// <summary>未ゴールは -1。</summary>
        public long TimeMilliseconds { get; }
        public bool Retired { get; }
        public bool Lost { get; }
        /// <summary>【Q-31】引き上げた（競走中止）。</summary>
        public bool PulledOut { get; }
    }

    /// <summary>生涯戦績（02 §12 思い出アルバムの元データ）。</summary>
    public sealed class CharacterRecord
    {
        private readonly List<RaceHistoryEntry> _history = new List<RaceHistoryEntry>();
        private readonly Dictionary<string, long> _bestTimes = new Dictionary<string, long>();

        public int Starts { get; private set; }
        public int Wins { get; private set; }
        public int Top3 { get; private set; }
        public int Retirements { get; private set; }
        /// <summary>【Q-31】競走中止（引き上げ）の回数。</summary>
        public int PulledOuts { get; private set; }
        /// <summary>葉脈炉の最長稼働（秒）。</summary>
        public double MaxFurnaceSeconds { get; private set; }
        public IReadOnlyList<RaceHistoryEntry> History => _history;
        public IReadOnlyDictionary<string, long> BestTimes => _bestTimes;

        public void Add(RaceHistoryEntry entry, double furnaceSeconds)
        {
            _history.Add(entry);
            Starts++;
            if (entry.PulledOut) PulledOuts++;
            else if (entry.Retired) Retirements++;
            else
            {
                if (entry.Rank == 1) Wins++;
                if (entry.Rank <= 3) Top3++;
            }

            if (entry.TimeMilliseconds > 0 && (!_bestTimes.TryGetValue(entry.CourseId, out long best) || entry.TimeMilliseconds < best))
            {
                _bestTimes[entry.CourseId] = entry.TimeMilliseconds;
            }

            MaxFurnaceSeconds = Math.Max(MaxFurnaceSeconds, furnaceSeconds);
        }

        /// <summary>最も成績が良かった（平均着順が良い）コース。</summary>
        public string FavoriteCourseId
        {
            get
            {
                string best = null;
                double bestAverage = double.MaxValue;
                var sums = new Dictionary<string, (int sum, int count)>();
                foreach (var h in _history)
                {
                    sums.TryGetValue(h.CourseId, out var v);
                    sums[h.CourseId] = (v.sum + h.Rank, v.count + 1);
                }

                foreach (var pair in sums)
                {
                    double average = (double)pair.Value.sum / pair.Value.count;
                    if (average < bestAverage)
                    {
                        bestAverage = average;
                        best = pair.Key;
                    }
                }

                return best;
            }
        }

        /// <summary>保存データからの復元用。</summary>
        public static CharacterRecord Restore(IEnumerable<RaceHistoryEntry> history, IEnumerable<double> furnaceSeconds)
        {
            var record = new CharacterRecord();
            using (var seconds = furnaceSeconds.GetEnumerator())
            {
                foreach (var entry in history)
                {
                    record.Add(entry, seconds.MoveNext() ? seconds.Current : 0);
                }
            }

            return record;
        }
    }

    /// <summary>
    /// プレイヤーが育てる1個体の可変状態（08 §1）。セーブ対象。
    /// ScriptableObject には保存しない（CLAUDE.md §4）。
    /// </summary>
    public sealed class CharacterState
    {
        public CharacterState(
            string id,
            string name,
            string speciesId,
            CharacterStats stats,
            FurnaceStats furnace,
            Affinities affinities,
            Personality personality,
            int maxDurability = 100,
            int bornDay = 1,
            string lineageId = null,
            int generation = 1)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? id;
            SpeciesId = speciesId;
            Stats = stats ?? CharacterStats.Uniform(50);
            Furnace = furnace ?? FurnaceStats.Uniform(50);
            Affinities = affinities ?? Affinities.NeutralAll;
            Personality = personality;
            MaxDurability = Math.Max(1, maxDurability);
            Durability = MaxDurability;
            BornDay = bornDay;
            LineageId = lineageId;
            Generation = generation;
            Condition = Condition.Normal;
            Status = CharacterStatus.Active;
        }

        public string Id { get; }
        public string Name { get; private set; }
        public string SpeciesId { get; }
        public string LineageId { get; set; }
        public int Generation { get; set; }
        public int BornDay { get; }

        public CharacterStats Stats { get; set; }
        public FurnaceStats Furnace { get; set; }
        public Affinities Affinities { get; set; }
        public Personality Personality { get; set; }
        public Condition Condition { get; set; }

        /// <summary>疲労 0〜100。</summary>
        public int Fatigue { get; private set; }
        public int Durability { get; private set; }
        public int MaxDurability { get; private set; }

        public CharacterStatus Status { get; private set; }
        public int? EndedDay { get; private set; }
        /// <summary>引退・ロストの理由（08 §1 endReason）。</summary>
        public string EndReason { get; private set; }

        public CharacterRecord Record { get; private set; } = new CharacterRecord();

        // ---- 成長（M6） ----

        public GrowthProfile Growth { get; set; } = new GrowthProfile(GrowthType.Normal, 10, 24, 28, 16);

        /// <summary>生まれてからの日数（0始まり）。</summary>
        public int AgeDays(int today) => Math.Max(0, today - BornDay);

        /// <summary>【v1.2/Q-7】これまでに縮んだ寿命の合計日数（08 §1 lifespanLossDays）。戻らない。<see cref="LifespanRules.ApplyLoss"/> で増やす。</summary>
        public int LifespanLossDays { get; internal set; }

        public GrowthPhase PhaseOn(int today) => Growth.PhaseAt(AgeDays(today), LifespanLossDays);

        /// <summary>【v1.2】寿命が尽きた（散る）。</summary>
        public bool IsLifespanOver(int today) => Growth.IsLifespanOver(AgeDays(today), LifespanLossDays);

        /// <summary>今のフェーズの残り日数（枯葉は -1）。</summary>
        public int DaysLeftInPhase(int today) => Growth.DaysLeftInPhase(AgeDays(today), LifespanLossDays);

        // ---- 育成（M5） ----

        private readonly Dictionary<string, double> _bodyAccumulation = new Dictionary<string, double>();
        private readonly List<string> _bodyTraits = new List<string>();
        private readonly List<string> _traits = new List<string>();

        /// <summary>体質の隠れ累積値（05 §4: moisture / dryness / rapidExperience 等）。</summary>
        public IReadOnlyDictionary<string, double> BodyAccumulation => _bodyAccumulation;
        /// <summary>獲得済みの体質 id。</summary>
        public IReadOnlyList<string> BodyTraits => _bodyTraits;
        /// <summary>特性 id（02 §5）。継承・突然変異で付く。</summary>
        public IReadOnlyList<string> Traits => _traits;

        // ---- 継承（M7） ----

        private readonly List<GeneFactor> _factors = new List<GeneFactor>();

        /// <summary>親木から受け継いだ因子（05 §8）。</summary>
        public IReadOnlyList<GeneFactor> Factors => _factors;

        /// <summary>突然変異（05 §9）。なければ null。</summary>
        public string MutationId { get; set; }

        // ---- 格付け（Q-33） ----

        private readonly Dictionary<int, int> _winsByGrade = new Dictionary<int, int>();

        /// <summary>獲得賞金（コイシ）。出られる大会の格を決める。個体ごとで、次の世代には引き継がない（02 §2.2）。</summary>
        public int EarnedPrize { get; private set; }

        /// <summary>格ごとの勝利数（「重賞で1勝」などの出走資格に使う）。</summary>
        public IReadOnlyDictionary<int, int> WinsByGrade => _winsByGrade;

        public int WinsInGrade(int grade) => _winsByGrade.TryGetValue(grade, out int n) ? n : 0;

        private readonly HashSet<string> _enteredTournaments = new HashSet<string>();

        /// <summary>【Q-35】出走した大会（一生に一度のレースの判定に使う）。</summary>
        public IReadOnlyCollection<string> EnteredTournamentIds => _enteredTournaments;

        public bool HasEntered(string tournamentId) => _enteredTournaments.Contains(tournamentId);

        public void RecordEntry(string tournamentId)
        {
            if (!string.IsNullOrEmpty(tournamentId)) _enteredTournaments.Add(tournamentId);
        }

        public void AddEarnedPrize(int coins)
        {
            if (coins > 0) EarnedPrize += coins;
        }

        public void RecordGradeWin(int grade)
        {
            _winsByGrade[grade] = WinsInGrade(grade) + 1;
        }

        /// <summary>保存データからの復元用。</summary>
        public void RestoreGrades(int earnedPrize, IDictionary<int, int> winsByGrade, IEnumerable<string> enteredTournaments = null)
        {
            EarnedPrize = Math.Max(0, earnedPrize);
            _winsByGrade.Clear();
            if (winsByGrade != null)
            {
                foreach (var pair in winsByGrade) _winsByGrade[pair.Key] = pair.Value;
            }

            _enteredTournaments.Clear();
            if (enteredTournaments == null) return;
            foreach (var id in enteredTournaments) _enteredTournaments.Add(id);
        }

        // ---- 系譜・配合理論（Q-18〜Q-22） ----

        /// <summary>系譜（4代前まで。05 §11.3）。誕生時にコピーして持つ。</summary>
        public NagaRace.Domain.Lineage.Pedigree Pedigree { get; set; } = NagaRace.Domain.Lineage.Pedigree.Empty;

        /// <summary>
        /// 主能力の伸びしろ（上限。Q-22）。誕生時に決まり変わらない。画面には出さず、語り手が段階で伝える。
        /// null は上限なし（古いセーブ・テスト用の個体）。
        /// </summary>
        public CharacterStats Potential { get; set; }

        private readonly List<NagaRace.Domain.Lineage.BreedingTheory> _theories = new List<NagaRace.Domain.Lineage.BreedingTheory>();

        /// <summary>誕生時に成立した配合理論（08 inheritanceTheories）。</summary>
        public IReadOnlyList<NagaRace.Domain.Lineage.BreedingTheory> Theories => _theories;

        public void SetTheories(IEnumerable<NagaRace.Domain.Lineage.BreedingTheory> theories)
        {
            _theories.Clear();
            if (theories != null) _theories.AddRange(theories);
        }

        /// <summary>見た目の遺伝情報（Q-41。色・模様・大きさ。能力には効かない）。</summary>
        public LeafAppearance Appearance { get; set; } = LeafAppearance.Default;

        public void SetFactors(IEnumerable<GeneFactor> factors)
        {
            _factors.Clear();
            if (factors != null) _factors.AddRange(factors);
        }

        /// <summary>直前に行ったならし（同じならしの連続回数の判定に使う）。</summary>
        public string LastTrainingId { get; private set; }
        public int TrainingStreak { get; private set; }

        public void AddBodyAccumulation(string key, double amount)
        {
            _bodyAccumulation.TryGetValue(key, out double current);
            _bodyAccumulation[key] = Math.Max(0, current + amount);
        }

        public bool HasBodyTrait(string id) => _bodyTraits.Contains(id);

        public void AddBodyTrait(string id)
        {
            if (!_bodyTraits.Contains(id)) _bodyTraits.Add(id);
        }

        public void AddTrait(string id)
        {
            if (!_traits.Contains(id)) _traits.Add(id);
        }

        /// <summary>ならしを記録し、同じならしの連続回数（今回を含む）を返す。</summary>
        public int RecordTraining(string trainingId)
        {
            TrainingStreak = trainingId == LastTrainingId ? TrainingStreak + 1 : 1;
            LastTrainingId = trainingId;
            return TrainingStreak;
        }

        /// <summary>保存データからの復元用。</summary>
        public void RestoreTraining(IDictionary<string, double> accumulation, IEnumerable<string> bodyTraits, IEnumerable<string> traits, string lastTrainingId, int streak)
        {
            _bodyAccumulation.Clear();
            if (accumulation != null)
            {
                foreach (var pair in accumulation) _bodyAccumulation[pair.Key] = pair.Value;
            }

            _bodyTraits.Clear();
            if (bodyTraits != null) _bodyTraits.AddRange(bodyTraits);
            _traits.Clear();
            if (traits != null) _traits.AddRange(traits);
            LastTrainingId = lastTrainingId;
            TrainingStreak = streak;
        }

        public bool IsActive => Status == CharacterStatus.Active;

        public void Rename(string name)
        {
            if (!string.IsNullOrWhiteSpace(name)) Name = name.Trim();
        }

        public void SetFatigue(int value)
        {
            Fatigue = MathUtil.Clamp(value, 0, 100);
        }

        public void SetDurability(int value)
        {
            Durability = MathUtil.Clamp(value, 0, MaxDurability);
        }

        /// <summary>最大耐久を上げる（配合理論の効果。誕生時だけ）。上限は 100。</summary>
        public void IncreaseMaxDurability(int amount)
        {
            int before = MaxDurability;
            MaxDurability = Math.Min(100, MaxDurability + Math.Max(0, amount));
            Durability = Math.Min(MaxDurability, Durability + (MaxDurability - before));
        }

        /// <summary>最大耐久を下げる（大怪我、02 §9）。現在値も上限に合わせる。</summary>
        public void ReduceMaxDurability(int amount)
        {
            MaxDurability = Math.Max(1, MaxDurability - Math.Max(0, amount));
            Durability = Math.Min(Durability, MaxDurability);
        }

        public void Retire(int day)
        {
            if (!IsActive) return;
            Status = CharacterStatus.Retired;
            EndedDay = day;
            EndReason = "Retired";
        }

        /// <summary>【v1.2】寿命で散る（02 §6.3, §11.1）。</summary>
        public void Fall(int day)
        {
            if (!IsActive) return;
            Status = CharacterStatus.Fallen;
            EndedDay = day;
            EndReason = "Fallen";
        }

        /// <summary>保存データからの復元用。</summary>
        public void RestoreLifespanLoss(int days)
        {
            LifespanLossDays = Math.Max(0, days);
        }

        public void MarkLost(int day, string reason)
        {
            if (!IsActive) return;
            Status = CharacterStatus.Lost;
            EndedDay = day;
            EndReason = reason;
        }

        /// <summary>保存データからの復元用（Infrastructure の Save で使う）。</summary>
        public void RestoreRuntime(int fatigue, int durability, int maxDurability, CharacterStatus status, int? endedDay, string endReason, CharacterRecord record)
        {
            MaxDurability = Math.Max(1, maxDurability);
            Durability = MathUtil.Clamp(durability, 0, MaxDurability);
            Fatigue = MathUtil.Clamp(fatigue, 0, 100);
            Status = status;
            EndedDay = endedDay;
            EndReason = endReason;
            Record = record ?? new CharacterRecord();
        }
    }
}

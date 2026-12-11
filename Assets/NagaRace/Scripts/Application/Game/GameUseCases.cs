using System;
using System.Collections.Generic;
using System.Linq;
using NagaRace.Application.Lineage;
using NagaRace.Application.Race;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Common;
using NagaRace.Domain.Lineage;
using NagaRace.Domain.Race;
using NagaRace.Domain.Tournament;
using NagaRace.Domain.Training;

namespace NagaRace.Application.Game
{
    /// <summary>大会定義の取得元。</summary>
    public interface ITournamentCatalogRepository
    {
        TournamentCatalog Load();
    }

    /// <summary>新しくゲームを始める（07 §6 StartNewGame）。最初の葉っぱ3体を迎える。</summary>
    public sealed class NewGameUseCase
    {
        private static readonly (string species, string name)[] Starters =
        {
            ("maple", "アカネ"),
            ("ginkgo", "ギンナン"),
            ("lotus", "ハスマル"),
        };

        private readonly IBalanceRepository _balance;
        private readonly ISpeciesRepository _species;

        private readonly NagaRace.Application.Lineage.IPedigreeCatalogRepository _pedigrees;

        public NewGameUseCase(IBalanceRepository balance, ISpeciesRepository species, NagaRace.Application.Lineage.IPedigreeCatalogRepository pedigrees = null)
        {
            _pedigrees = pedigrees;
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _species = species ?? throw new ArgumentNullException(nameof(species));
        }

        public GameSession Start(ulong worldSeed)
        {
            var balance = _balance.Load();
            var session = new GameSession(worldSeed, 1);
            foreach (var (speciesId, name) in Starters)
            {
                var species = Find(speciesId);
                var random = session.RandomFor("starter", speciesId);
                // 若葉として、系統の能力レンジより少し低めに生まれる
                var generated = NpcFactory.Generate(new NpcSpec(new[] { species }, statOffset: -12), RandomStreams.StableHash(speciesId) ^ worldSeed, 1)[0];
                var c = new CharacterState($"{speciesId}-1", name, speciesId, generated.Stats, generated.Furnace, generated.Affinities, generated.Personality,
                    100, 1, $"lineage-{speciesId}", 1);
                c.Growth = GrowthProfile.Roll(GrowthType.Normal, balance, random);
                // 見た目（Q-41）: 種族の基本から少しずれる。能力の乱数とは別に、世界の Seed ごとに決める
                c.Appearance = NagaRace.Domain.Lineage.AppearanceInheritance.RollWild(NagaRace.Domain.Lineage.AppearanceInheritance.StreamFor($"{c.Id}:{worldSeed}"));
                AssignPedigree(c, species, worldSeed);
                session.Roster.Add(c);
            }

            // 【Q-19】最初から借りられる名木
            var pedigrees = _pedigrees?.Load();
            if (pedigrees != null)
            {
                foreach (var f in pedigrees.NewlyUnlocked(new HashSet<string>(), null, 0, false)) session.UnlockFamousTree(f.Id);
            }

            return session;
        }

        /// <summary>
        /// 【Q-36】始まりの葉っぱは系譜（大祖）と葉統を持つ。【Q-22】伸びしろは系統の能力レンジの上限 + 少し（別の乱数系列で決める）。
        /// </summary>
        private void AssignPedigree(CharacterState c, SpeciesDefinition species, ulong worldSeed)
        {
            var pedigrees = _pedigrees?.Load();
            var starter = pedigrees?.StarterFor(c.SpeciesId);
            if (starter == null) return;
            c.LineageId = starter.LineageId;
            c.Pedigree = pedigrees.PedigreeOfParents(starter.Sire, starter.Dam);
            var random = RandomStreams.Create(RandomStreams.StableHash($"potential:{c.Id}") ^ worldSeed, 0, RandomStreamId.Generation);
            var values = new int[6];
            var types = (StatType[])Enum.GetValues(typeof(StatType));
            for (int i = 0; i < types.Length; i++)
            {
                int top = species.BaseRanges.TryGetValue(types[i], out var range) ? range.Max : 70;
                values[i] = Math.Min(100, Math.Max(c.Stats[types[i]] + 10, top + random.Range(6, 16)));
            }

            c.Potential = new CharacterStats(values[0], values[1], values[2], values[3], values[4], values[5]);
        }

        private SpeciesDefinition Find(string id)
        {
            foreach (var s in _species.GetAll())
            {
                if (s.Id == id) return s;
            }

            throw new InvalidOperationException($"系統 {id} がありません。");
        }
    }

    /// <summary>その日の大会と出走資格。</summary>
    public sealed class TournamentOffering
    {
        public TournamentDefinition Tournament { get; set; }
        public RaceCourse Course { get; set; }
        public bool Eligible { get; set; }
        public string Reason { get; set; }
    }

    /// <summary>出走準備の結果。</summary>
    public sealed class PreparedRace
    {
        public TournamentDefinition Tournament { get; set; }
        public RaceRequest Request { get; set; }
        public RiskReport Risk { get; set; }
        public string CharacterId { get; set; }
        public int PlayerIndex => 0;
        /// <summary>【16 U-06】出走表の予想（印・得意・苦手）。枠順に並ぶ。</summary>
        public List<EntrantForecast> Forecasts { get; set; } = new List<EntrantForecast>();
    }

    /// <summary>【16 U-10】リザルトの着順表の1行。</summary>
    public sealed class StandingRow
    {
        public int Rank { get; set; }
        public string Name { get; set; }
        public string SpeciesId { get; set; }
        public string EntrantId { get; set; }
        public bool IsPlayer { get; set; }
        public bool Finished { get; set; }
        public double TimeSeconds { get; set; }
        public string TimeLabel { get; set; }
        /// <summary>出走前の印（予想が当たったかを見せる）。</summary>
        public ForecastMark Mark { get; set; }
    }

    /// <summary>レース後の結果（03 §8 Result）。</summary>
    public sealed class RaceDayOutcome
    {
        public TournamentDefinition Tournament { get; set; }
        public RacePlacing Placing { get; set; }
        public AftermathReport Aftermath { get; set; }
        public bool Won { get; set; }
        /// <summary>このレースで新しい格に出られるようになった（獲得賞金・勝利による。Q-33）。</summary>
        public bool Promoted { get; set; }
        /// <summary>新しく出られるようになった一番上の格（Promoted のときだけ）。</summary>
        public int PromotedGrade { get; set; }
        /// <summary>【Q-33・Q-34】賞金（コイシ）。獲得賞金と所持金の両方に入る。</summary>
        public int Prize { get; set; }
        /// <summary>反映後の獲得賞金。</summary>
        public int EarnedPrizeAfter { get; set; }
        /// <summary>【Q-19】このレースで借りられるようになった名木の名前。</summary>
        public List<string> UnlockedFamousTrees { get; } = new List<string>();
        public bool Lost { get; set; }
        /// <summary>【v1.2】レースの翌朝に寿命が尽きて散った（ParentTree に登録済み）。</summary>
        public bool Fallen { get; set; }
        public ParentTree ParentTree { get; set; }
        /// <summary>【16 U-10】全体の着順（着順の順）。</summary>
        public List<StandingRow> Standings { get; } = new List<StandingRow>();
        /// <summary>
        /// 【16 U-10】着差（秒）。勝ったときは2着との差、負けたときは1着との差。完走していなければ 0。
        /// </summary>
        public double MarginSeconds { get; set; }
        /// <summary>出走前の自分の予想順位（1始まり。予想がなければ 0）。</summary>
        public int ForecastRank { get; set; }
    }

    /// <summary>
    /// 大会の日（07 §6 EnterRace / StartRace / ResolveRace）。出走すると1日進む（02 §7）。
    /// </summary>
    public sealed class RaceDayUseCase
    {
        private readonly IBalanceRepository _balance;
        private readonly ICourseRepository _courses;
        private readonly ISpeciesRepository _species;
        private readonly ITournamentCatalogRepository _tournaments;
        private readonly ILineageCatalogRepository _lineage;

        private readonly NagaRace.Application.Lineage.IPedigreeCatalogRepository _pedigrees;

        public RaceDayUseCase(IBalanceRepository balance, ICourseRepository courses, ISpeciesRepository species, ITournamentCatalogRepository tournaments, ILineageCatalogRepository lineage,
            NagaRace.Application.Lineage.IPedigreeCatalogRepository pedigrees = null)
        {
            _pedigrees = pedigrees;
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _courses = courses ?? throw new ArgumentNullException(nameof(courses));
            _species = species ?? throw new ArgumentNullException(nameof(species));
            _tournaments = tournaments ?? throw new ArgumentNullException(nameof(tournaments));
            _lineage = lineage ?? throw new ArgumentNullException(nameof(lineage));
        }

        public TournamentCatalog Catalog => _tournaments.Load();

        public bool IsRaceDay(GameSession session) => TournamentSchedule.IsRaceDay(session.Date(_balance.Load()), Catalog);

        public int NextRaceDay(GameSession session) => TournamentSchedule.NextRaceDay(session.Day, _balance.Load().Calendar.DaysPerWeek, Catalog);

        /// <summary>
        /// day の大会（レースの日でなければ空）。カレンダー表示用に未来の日も指定できる。
        /// 出走資格は葉っぱごとの獲得賞金で決まる（Q-33）。characterId が null なら最初の現役の葉っぱで判定する。
        /// </summary>
        public List<TournamentOffering> Offerings(GameSession session, int day, string characterId = null)
        {
            var balance = _balance.Load();
            var character = characterId != null ? session.Roster.Find(characterId) : session.Roster.Active.FirstOrDefault();
            var list = new List<TournamentOffering>();
            foreach (var t in TournamentSchedule.Offerings(new GameDate(day, balance.Calendar), balance.Calendar.DaysPerWeek, Catalog))
            {
                bool eligible = TournamentSchedule.IsEligible(t, character, balance.Grades, out string reason, day);
                list.Add(new TournamentOffering { Tournament = t, Course = _courses.Get(t.CourseId), Eligible = eligible, Reason = reason });
            }

            return list;
        }

        /// <param name="manualSteer">【Q-16 改】進路を自分で操作する（false = おまかせ）。</param>
        public PreparedRace Prepare(GameSession session, string tournamentId, string characterId, AiStyle aiStyle, bool autoFurnace, bool manualSteer = false)
        {
            var balance = _balance.Load();
            if (!IsRaceDay(session)) throw new InvalidOperationException("今日はレースの日ではありません。");
            var tournament = Catalog.Get(tournamentId);
            var character = session.Roster.Find(characterId);
            if (character == null || !character.IsActive) throw new InvalidOperationException($"現役の個体 {characterId} がいません。");
            if (!TournamentSchedule.IsEligible(tournament, character, balance.Grades, out string reason, session.Day)) throw new InvalidOperationException(reason);

            var course = _courses.Get(tournament.CourseId);
            // 格が上の大会ほど流れが速い（04 §2.2）
            var conditions = session.TodayConditions(balance).WithFlowSpeed(Grades.FlowSpeedMultiplier(tournament.Grade, balance.Grades));
            var phase = character.PhaseOn(session.Day);
            var player = RaceEntrant.FromCharacter(character, true, aiStyle, autoFurnace, GrowthRules.RaceSpeedMultiplier(phase, balance)).WithManualSteer(manualSteer);

            // NPC は大会Seed（世界Seed・日・大会）で決まる
            ulong tournamentSeed = session.WorldSeed ^ RandomStreams.SplitMix64((ulong)session.Day) ^ RandomStreams.StableHash(tournament.Id);
            var entrants = new List<RaceEntrant> { player };
            entrants.AddRange(NpcFactory.Generate(new NpcSpec(_species.GetAll(), tournament.NpcStatOffset), tournamentSeed, balance.Race.EntrantCount - 1, tournament.Id));

            ulong raceSeed = RandomStreams.SplitMix64(tournamentSeed ^ RandomStreams.StableHash(characterId));
            var request = new RaceRequest(course, entrants, conditions, raceSeed);
            return new PreparedRace
            {
                Tournament = tournament,
                Request = request,
                Risk = RiskAssessment.Evaluate(course, conditions, player, balance),
                CharacterId = characterId,
                Forecasts = EntryForecast.Evaluate(request, balance),
            };
        }

        /// <summary>【16 U-10】着順表と着差を埋める（表示用。ゲームの状態は変えない）。</summary>
        private static void FillStandings(RaceDayOutcome outcome, PreparedRace race, RaceResult result)
        {
            var entrants = race.Request.Entrants;
            foreach (var p in result.Placings.OrderBy(p => p.Rank))
            {
                var e = entrants[p.EntrantIndex];
                var forecast = race.Forecasts?.FirstOrDefault(f => f.EntrantIndex == p.EntrantIndex);
                outcome.Standings.Add(new StandingRow
                {
                    Rank = p.Rank,
                    Name = e.Name,
                    SpeciesId = e.SpeciesId,
                    EntrantId = e.Id,
                    IsPlayer = p.EntrantIndex == race.PlayerIndex,
                    Finished = p.Finished,
                    TimeSeconds = p.FinishTimeSeconds,
                    TimeLabel = p.Finished ? p.FormatTime() : "―",
                    Mark = forecast?.Mark ?? ForecastMark.None,
                });
            }

            var me = outcome.Placing;
            outcome.ForecastRank = race.Forecasts?.FirstOrDefault(f => f.EntrantIndex == race.PlayerIndex)?.ForecastRank ?? 0;
            if (!me.Finished) return;
            var finished = result.Placings.Where(p => p.Finished).OrderBy(p => p.Rank).ToList();
            if (me.Rank == 1)
            {
                if (finished.Count > 1) outcome.MarginSeconds = finished[1].FinishTimeSeconds - me.FinishTimeSeconds;
            }
            else if (finished.Count > 0)
            {
                outcome.MarginSeconds = me.FinishTimeSeconds - finished[0].FinishTimeSeconds;
            }
        }

        /// <summary>この葉っぱが出られる一番上の格（新葉戦は数えない）。</summary>
        public static int TopEligibleGrade(CharacterState character, BalanceConfig balance)
        {
            int top = Grades.Local;
            for (int grade = Grades.Graded; grade <= Grades.MostHigherRiver; grade++)
            {
                var probe = new TournamentDefinition("probe", "probe", grade, "probe", 0);
                if (TournamentSchedule.IsEligible(probe, character, balance.Grades, out _)) top = grade;
            }

            return top;
        }

        /// <summary>レース結果を反映し、1日進める。Lost / 勝利の処理もここで行う。</summary>
        public RaceDayOutcome Complete(GameSession session, PreparedRace race, RaceResult result)
        {
            var balance = _balance.Load();
            var placing = result.PlacingOf(race.PlayerIndex);
            var character = session.Roster.Find(race.CharacterId);
            int topBefore = TopEligibleGrade(character, balance);
            var outcome = new RaceDayOutcome
            {
                Tournament = race.Tournament,
                Placing = placing,
                Aftermath = RaceAftermath.Apply(character, placing, race.Request.Course.Id, session.Day, balance),
                Won = placing.Rank == 1 && placing.Finished,
                Lost = placing.Lost,
            };
            FillStandings(outcome, race, result);

            // 【Q-33・Q-34】賞金は着順と格で決まり、葉っぱの獲得賞金と所持金の両方に入る（引き上げ・ロストは賞金なし）
            character.RecordEntry(race.Tournament.Id);
            outcome.Prize = PrizeRules.PrizeFor(race.Tournament, placing, balance.Grades);
            character.AddEarnedPrize(outcome.Prize);
            session.AddCoins(outcome.Prize);
            outcome.EarnedPrizeAfter = character.EarnedPrize;

            if (outcome.Won)
            {
                character.RecordGradeWin(race.Tournament.Grade);
                session.RecordWin(race.Tournament.Grade);
            }

            // 【Q-19】大会の結果で借りられる名木が増える（引き上げ・ロストは勝ちにならない）
            var pedigrees = _pedigrees?.Load();
            if (pedigrees != null)
            {
                foreach (var f in pedigrees.NewlyUnlocked(session.UnlockedFamousTreeIds.ToList(), race.Tournament.Id, race.Tournament.Grade, outcome.Won).ToList())
                {
                    if (session.UnlockFamousTree(f.Id)) outcome.UnlockedFamousTrees.Add(f.Name);
                }
            }

            int topAfter = TopEligibleGrade(character, balance);
            outcome.Promoted = !placing.Lost && topAfter > topBefore;
            outcome.PromotedGrade = outcome.Promoted ? topAfter : 0;

            if (placing.Lost)
            {
                session.Roster.MarkLost(character.Id, session.Day, RaceAftermath.LostReason(placing));
                // ロストしても親木には登録できる（後天因子は失われる: 05 §10）
                outcome.ParentTree = ParentTree.FromCharacter(character, _lineage.Load(), balance, session.Day);
                session.AddParentTree(outcome.ParentTree);
            }

            var fallen = LifespanEnd.RegisterFallen(session, session.AdvanceDay(balance), _lineage.Load(), balance);
            if (fallen.TryGetValue(character.Id, out var fallenTree))
            {
                outcome.Fallen = true;
                outcome.ParentTree = fallenTree;
            }

            return outcome;
        }
    }

    /// <summary>
    /// 【v1.2】寿命で散った個体を親木に登録する（02 §6.3: 後天因子は引退と同じく残る）。
    /// <see cref="GameSession.AdvanceDay"/> の後に呼ぶ。
    /// </summary>
    public static class LifespanEnd
    {
        /// <summary>散った個体 Id → 登録した親木。</summary>
        public static Dictionary<string, ParentTree> RegisterFallen(GameSession session, IReadOnlyList<DailyChange> changes, LineageCatalog lineage, BalanceConfig balance)
        {
            var trees = new Dictionary<string, ParentTree>();
            if (changes == null || lineage == null) return trees;
            foreach (var change in changes)
            {
                if (!change.Fallen) continue;
                var character = session.Roster.Find(change.CharacterId);
                if (character == null) continue;
                var tree = ParentTree.FromCharacter(character, lineage, balance, session.Day);
                session.AddParentTree(tree);
                trees[change.CharacterId] = tree;
            }

            return trees;
        }
    }

    /// <summary>任意引退（02 §10）。引退すると親木に系統登録する。</summary>
    public sealed class RetireUseCase
    {
        private readonly IBalanceRepository _balance;
        private readonly ILineageCatalogRepository _lineage;

        public RetireUseCase(IBalanceRepository balance, ILineageCatalogRepository lineage)
        {
            _balance = balance;
            _lineage = lineage;
        }

        public ParentTree Retire(GameSession session, string characterId)
        {
            var entry = session.Roster.Retire(characterId, session.Day);
            var tree = ParentTree.FromCharacter(entry.Character, _lineage.Load(), _balance.Load(), session.Day);
            session.AddParentTree(tree);
            return tree;
        }
    }
}

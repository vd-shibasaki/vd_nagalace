using System;
using System.Collections.Generic;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Common;
using NagaRace.Domain.Lineage;
using NagaRace.Domain.Race;

namespace NagaRace.Domain.Training
{
    /// <summary>1日経過したときの個体ごとの変化。</summary>
    public sealed class DailyChange
    {
        public string CharacterId { get; set; }
        public int DurabilityRecovered { get; set; }
        public int FatigueRecovered { get; set; }
        /// <summary>紅葉・枯葉期の衰えで下がった能力（なければ null）。</summary>
        public StatType? Declined { get; set; }
        public GrowthPhase PhaseBefore { get; set; }
        public GrowthPhase PhaseAfter { get; set; }
        /// <summary>【v1.2】寿命が尽きて散った（02 §6.3）。アルバムへ移した後。</summary>
        public bool Fallen { get; set; }
    }

    /// <summary>
    /// 1つのセーブデータ全体の進行状態（08 §7 の calendar / characters など）。
    /// 乱数は世界 Seed・日付・用途・個体 Id から毎回派生させるため、セーブ・ロードしても結果が変わらない。
    /// </summary>
    public sealed class GameSession
    {
        public GameSession(ulong worldSeed, int day = 1, Roster roster = null)
        {
            WorldSeed = worldSeed;
            Day = Math.Max(1, day);
            Roster = roster ?? new Roster();
        }

        public ulong WorldSeed { get; }
        /// <summary>通算日（1始まり）。1アクション = 1日。</summary>
        public int Day { get; private set; }
        public Roster Roster { get; }

        /// <summary>これまでに勝った最高グレード（0 = 未勝利）。上位大会の出走資格に使う。</summary>
        public int TopGradeWon { get; private set; }

        public void RecordWin(int grade)
        {
            if (grade > TopGradeWon) TopGradeWon = grade;
        }

        private readonly HashSet<string> _unlockedFamousTrees = new HashSet<string>();
        private readonly HashSet<string> _discoveries = new HashSet<string>();

        /// <summary>【Q-19】借りられる名木（大会で勝つと増える）。</summary>
        public IReadOnlyCollection<string> UnlockedFamousTreeIds => _unlockedFamousTrees;

        public bool UnlockFamousTree(string id) => !string.IsNullOrEmpty(id) && _unlockedFamousTrees.Add(id);

        /// <summary>【Q-20】配合の手帳: 一度成立させた配合理論・隠し配合（BreedingTheory の名前・隠し配合の id）。</summary>
        public IReadOnlyCollection<string> Discoveries => _discoveries;

        public bool Discover(string key) => !string.IsNullOrEmpty(key) && _discoveries.Add(key);

        private readonly HashSet<int> _wildAdoptedSeasons = new HashSet<int>();

        /// <summary>【Q-19】野生の葉っぱを迎えた季節（1季節に1体まで）。</summary>
        public IReadOnlyCollection<int> WildAdoptedSeasons => _wildAdoptedSeasons;

        public bool MarkWildAdopted(int seasonIndex) => _wildAdoptedSeasons.Add(seasonIndex);

        /// <summary>【Q-34】所持金（コイシ）。賞金が入る。課金では買えない。</summary>
        public int Coins { get; private set; }

        public void AddCoins(int coins)
        {
            Coins = Math.Max(0, Coins + coins);
        }

        /// <summary>使う。足りなければ false（減らさない）。</summary>
        public bool TrySpendCoins(int coins)
        {
            if (coins < 0 || coins > Coins) return false;
            Coins -= coins;
            return true;
        }

        private readonly List<ParentTree> _parentTrees = new List<ParentTree>();

        /// <summary>親木園（05 §6）。</summary>
        public IReadOnlyList<ParentTree> ParentTrees => _parentTrees;

        public ParentTree FindParentTree(string id)
        {
            foreach (var t in _parentTrees)
            {
                if (t.Id == id) return t;
            }

            return null;
        }

        public void AddParentTree(ParentTree tree)
        {
            if (FindParentTree(tree.Id) != null) throw new InvalidOperationException($"親木 {tree.Id} は登録済みです。");
            _parentTrees.Add(tree);
        }

        public GameDate Date(BalanceConfig balance) => new GameDate(Day, balance.Calendar);

        public RaceConditions TodayConditions(BalanceConfig balance) => WeatherForecast.For(WorldSeed, Date(balance), balance);

        /// <summary>その日・用途・個体に固有の乱数。</summary>
        public IRandomProvider RandomFor(string purpose, string characterId = null)
        {
            ulong key = WorldSeed;
            key ^= RandomStreams.SplitMix64((ulong)Day * 0xD1B54A32D192ED03UL);
            key ^= RandomStreams.SplitMix64(RandomStreams.StableHash(purpose));
            key ^= RandomStreams.SplitMix64(RandomStreams.StableHash(characterId) * 31UL);
            return new Pcg32Random(RandomStreams.SplitMix64(key), RandomStreams.SplitMix64(key ^ 0xA5A5A5A5UL));
        }

        /// <summary>
        /// 1日進める。全現役個体の自然回復と、紅葉・枯葉期の衰えを処理する。
        /// 【v1.2】枯葉期の最終日を過ぎた個体は散る（アルバムへ移す。親木への登録は Application 側で行う）。
        /// </summary>
        public List<DailyChange> AdvanceDay(BalanceConfig balance)
        {
            var changes = new List<DailyChange>();
            var fallen = new List<CharacterState>();
            int today = Day;
            Day++;
            foreach (var c in Roster.Active)
            {
                var change = new DailyChange
                {
                    CharacterId = c.Id,
                    PhaseBefore = c.PhaseOn(today),
                    PhaseAfter = c.PhaseOn(Day),
                };

                int durability = c.Durability;
                c.SetDurability(durability + balance.Training.DailyDurabilityRecovery);
                change.DurabilityRecovered = c.Durability - durability;

                int fatigue = c.Fatigue;
                c.SetFatigue(fatigue - balance.Training.DailyFatigueRecovery);
                change.FatigueRecovered = fatigue - c.Fatigue;

                change.Declined = GrowthRules.DailyDecline(c, change.PhaseAfter, balance, RandomFor("decline", c.Id));
                if (c.IsLifespanOver(Day))
                {
                    change.Fallen = true;
                    fallen.Add(c);
                }

                changes.Add(change);
            }

            // 現役一覧を回している間は移さない
            foreach (var c in fallen) Roster.Fall(c.Id, Day);
            return changes;
        }

        /// <summary>保存データからの復元・テスト用。</summary>
        public void SetDay(int day)
        {
            Day = Math.Max(1, day);
        }
    }
}

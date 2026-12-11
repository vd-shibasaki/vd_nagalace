using System.Collections.Generic;

namespace NagaRace.Infrastructure.Save
{
    // セーブデータの JSON 構造（08 §7）。Domain の型を直接シリアライズしないことで、
    // ドメインの変更とセーブ形式の変更を切り離す（形式を変えるときは schemaVersion を上げて Migration を書く）。

    public sealed class SaveDto
    {
        public WorldDto World { get; set; } = new WorldDto();
        public List<CharacterDto> Characters { get; set; } = new List<CharacterDto>();
        public List<ParentTreeDto> ParentTrees { get; set; } = new List<ParentTreeDto>();
        public SettingsDto Settings { get; set; } = new SettingsDto();
    }

    public sealed class WorldDto
    {
        /// <summary>ulong を安全に保存するため文字列にする。</summary>
        public string Seed { get; set; }
        public int Day { get; set; }
        public int TopGradeWon { get; set; }
        /// <summary>【Q-34】所持金（コイシ）。</summary>
        public int Coins { get; set; }
        /// <summary>【Q-19】借りられる名木。</summary>
        public List<string> UnlockedFamousTrees { get; set; } = new List<string>();
        /// <summary>【Q-20】配合の手帳（成立させた理論・隠し配合）。</summary>
        public List<string> Discoveries { get; set; } = new List<string>();
        /// <summary>【Q-19】野生の葉っぱを迎えた季節。</summary>
        public List<int> WildAdoptedSeasons { get; set; } = new List<int>();
    }

    public sealed class SettingsDto
    {
        public bool AutoFurnace { get; set; }
        /// <summary>【Q-16 改】進路を自分で操作する。古いセーブには無い（false = おまかせ）。</summary>
        public bool ManualSteer { get; set; }
        public string PlayerAiStyle { get; set; }
        public float PlaybackSpeed { get; set; } = 1f;
        public string SelectedCharacterId { get; set; }
        public List<string> TutorialSeen { get; set; } = new List<string>();
    }

    public sealed class CharacterDto
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string SpeciesId { get; set; }
        public string LineageId { get; set; }
        public int Generation { get; set; }
        public int BornDay { get; set; }
        /// <summary>StatType の順。</summary>
        public int[] Stats { get; set; }
        /// <summary>FurnaceStat の順。</summary>
        public int[] Furnace { get; set; }
        /// <summary>AffinityType の順。</summary>
        public int[] Affinities { get; set; }
        public string Personality { get; set; }
        public string Condition { get; set; }
        public int Fatigue { get; set; }
        public int Durability { get; set; }
        public int MaxDurability { get; set; }
        public string Status { get; set; }
        public int? EndedDay { get; set; }
        public string EndReason { get; set; }
        public GrowthDto Growth { get; set; }
        public Dictionary<string, double> BodyAccumulation { get; set; } = new Dictionary<string, double>();
        public List<string> BodyTraits { get; set; } = new List<string>();
        public List<string> Traits { get; set; } = new List<string>();
        public string LastTrainingId { get; set; }
        public int TrainingStreak { get; set; }
        public List<FactorDto> Factors { get; set; } = new List<FactorDto>();
        public string MutationId { get; set; }
        /// <summary>見た目（Q-41）。古いセーブには無い（null なら基本の見た目）。</summary>
        public AppearanceDto Appearance { get; set; }
        /// <summary>【Q-33】獲得賞金（コイシ）。</summary>
        public int EarnedPrize { get; set; }
        /// <summary>【Q-33】格ごとの勝利数（キーは格の番号）。</summary>
        public Dictionary<int, int> WinsByGrade { get; set; } = new Dictionary<int, int>();
        /// <summary>【Q-35】出走した大会（一生に一度のレースの判定）。</summary>
        public List<string> EnteredTournamentIds { get; set; } = new List<string>();
        /// <summary>【Q-21】系譜（4代前まで）。古いセーブには無い。</summary>
        public PedigreeDto Pedigree { get; set; }
        /// <summary>【Q-22】伸びしろ（StatType の順）。null は上限なし。</summary>
        public int[] Potential { get; set; }
        /// <summary>【Q-21】成立した配合理論。</summary>
        public List<string> Theories { get; set; } = new List<string>();
        public RecordDto Record { get; set; } = new RecordDto();
    }

    public sealed class AppearanceDto
    {
        public double HueShift { get; set; }
        public double SaturationShift { get; set; }
        public double BrightnessShift { get; set; }
        public string Pattern { get; set; }
        public double PatternStrength { get; set; }
        public string CarriedPattern { get; set; }
        public double Size { get; set; } = 1;
    }

    public sealed class GrowthDto
    {
        public string Type { get; set; }
        /// <summary>若葉・成長・最盛・紅葉・枯葉の日数（v1.2 より前のセーブは枯葉なしの4つ）。</summary>
        public int[] PhaseDays { get; set; }
        /// <summary>【v1.2】これまでに縮んだ寿命の合計日数（08 §1 lifespanLossDays）。</summary>
        public int LifespanLossDays { get; set; }
    }

    public sealed class FactorDto
    {
        public string FactorId { get; set; }
        public int Level { get; set; }
        public bool Acquired { get; set; }
    }

    public sealed class RecordDto
    {
        public double MaxFurnaceSeconds { get; set; }
        public List<RaceHistoryDto> History { get; set; } = new List<RaceHistoryDto>();
    }

    public sealed class RaceHistoryDto
    {
        public int Day { get; set; }
        public string CourseId { get; set; }
        public int Rank { get; set; }
        public long TimeMilliseconds { get; set; }
        public bool Retired { get; set; }
        public bool Lost { get; set; }
        /// <summary>【Q-31】引き上げた（競走中止）。古いセーブには無い（false）。</summary>
        public bool PulledOut { get; set; }
    }

    public sealed class ParentTreeDto
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string SourceCharacterId { get; set; }
        public string SpeciesId { get; set; }
        public string LineageId { get; set; }
        public int Generation { get; set; }
        public int[] Stats { get; set; }
        public int[] Furnace { get; set; }
        public int[] Affinities { get; set; }
        public string GrowthType { get; set; }
        public string Personality { get; set; }
        public List<FactorDto> Factors { get; set; } = new List<FactorDto>();
        public int RegisteredDay { get; set; }
        public bool FromLost { get; set; }
        /// <summary>見た目（Q-41）。古いセーブには無い。</summary>
        public AppearanceDto Appearance { get; set; }
        public PedigreeDto Pedigree { get; set; }
        public bool Famed { get; set; }
        public int[] Potential { get; set; }
    }

    /// <summary>系譜（08 §1 pedigree）。各側15マス、不明は null。</summary>
    public sealed class PedigreeDto
    {
        public List<PedigreeEntryDto> SideA { get; set; } = new List<PedigreeEntryDto>();
        public List<PedigreeEntryDto> SideB { get; set; } = new List<PedigreeEntryDto>();
    }

    public sealed class PedigreeEntryDto
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string LineageId { get; set; }
        public bool Famed { get; set; }
    }
}

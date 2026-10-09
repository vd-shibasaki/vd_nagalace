using NagaRace.Domain.Balance;

namespace NagaRace.Domain.Race
{
    /// <summary>
    /// 傷みの段階（Q-10）。耐久（HP）は数値で出さず、この5段階の見た目と実況で伝える。
    /// 境目は耐久の帯（70 / 40 / 20 / 10）に固定で対応させる（嘘をつかない。03 §1）。
    /// </summary>
    public enum DamageStage
    {
        /// <summary>元気（70以上）。</summary>
        Healthy = 0,
        /// <summary>かすり傷（40〜69）。ここまではロストしない。</summary>
        Scratched = 1,
        /// <summary>傷んでいる（20〜39）。ロスト判定がありうる。</summary>
        Damaged = 2,
        /// <summary>ぼろぼろ（10〜19）。危険帯。</summary>
        Battered = 3,
        /// <summary>限界（10未満）。</summary>
        Critical = 4,
    }

    public static class DamageStages
    {
        public static DamageStage Of(double durability, DurabilityBalance balance)
        {
            if (durability >= balance.GoodMin) return DamageStage.Healthy;
            if (durability >= balance.LightDamageMin) return DamageStage.Scratched;
            if (durability >= balance.DamagedMin) return DamageStage.Damaged;
            if (durability >= balance.CriticalMin) return DamageStage.Battered;
            return DamageStage.Critical;
        }

        /// <summary>画面に出す段階名（03 §1）。</summary>
        public static string Label(DamageStage stage)
        {
            switch (stage)
            {
                case DamageStage.Healthy: return "元気";
                case DamageStage.Scratched: return "かすり傷";
                case DamageStage.Damaged: return "傷んでいる";
                case DamageStage.Battered: return "ぼろぼろ";
                default: return "限界";
            }
        }
    }
}

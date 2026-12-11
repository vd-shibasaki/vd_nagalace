using NagaRace.Domain.Race;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 川辺の景色の作り（art_reference/design 05 コース設計資料の3つのテーマ）。見た目だけで、勝敗には影響しない。
    /// - Village: 里のせせらぎ（石垣・民家・水車・木の橋・桜・蓮の葉）
    /// - Rapids: 岩場の急流（大きな岩・白い泡・松・小さな滝）
    /// - Falls: 滝・鳥居の最終コース（崖・いくつもの滝・赤い鳥居）
    /// 【2026-11-27】6種に増やした（1コース1種）:
    /// - Town: 城下町の川（切れ目のない石垣・家並み・柳・赤い提灯・よく架かる太鼓橋）
    /// - Riverbed: 大河の河川敷（石垣なし・広い土手・小石の河原・菜の花・赤い鉄橋）
    /// - Bamboo: 竹林の古都（竹やぶ・石灯籠・紅葉・鳥居）
    /// </summary>
    internal enum CourseTheme
    {
        Village,
        Rapids,
        Falls,
        Town,
        Riverbed,
        Bamboo,
    }

    /// <summary>コースごとのテーマ。コースデータ（Domain）には持たせず、見た目の側で決める。</summary>
    internal static class CourseThemes
    {
        public static CourseTheme Of(RaceCourse course)
        {
            switch (course.Id)
            {
                // 最高峰の MOST HIGHER RIVER は滝と鳥居のクライマックス
                case "most_higher_river":
                    return CourseTheme.Falls;
                // 港丘川（武庫川の生瀬の峡谷）と激流の谷は岩場の急流
                case "minatooka":
                case "test_rapid":
                    return CourseTheme.Rapids;
                // 中つ都川（境川。田んぼの中を流れる）は里のせせらぎ
                case "nakatsumiyako":
                    return CourseTheme.Village;
                // 峠下川（江戸川の市川・松戸）は城下町の川
                case "togeshita":
                    return CourseTheme.Town;
                // 大都川（多摩川の府中）は大河の河川敷
                case "otomiyako":
                    return CourseTheme.Riverbed;
                // 古都川（宇治川）は竹林の古都
                case "kotogawa":
                    return CourseTheme.Bamboo;
            }

            // そのほかは里の川。ただし滝のある川は最終コースの作り、急流の多い川は岩場に寄せる
            int rapid = 0;
            foreach (var segment in course.Segments)
            {
                if (segment.HasTag(SegmentTags.Waterfall)) return CourseTheme.Falls;
                if (segment.HasTag(SegmentTags.Rapid)) rapid++;
            }

            return rapid * 2 > course.Segments.Count ? CourseTheme.Rapids : CourseTheme.Village;
        }

        /// <summary>この区間の岸を岩場（急流の作り）にするか。テーマが里でも、急流・滝の区間は岩場にする。</summary>
        public static bool Rocky(CourseTheme theme, FlowSegment segment)
        {
            if (theme == CourseTheme.Rapids || theme == CourseTheme.Falls) return true;
            return segment.HasTag(SegmentTags.Rapid) || segment.HasTag(SegmentTags.Waterfall);
        }
    }
}

using NagaRace.Domain.Race;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 川辺の景色の作り（art_reference/design 05 コース設計資料の3つのテーマ）。見た目だけで、勝敗には影響しない。
    /// - Village: 里のせせらぎ（石垣・民家・水車・木の橋・桜・蓮の葉）
    /// - Rapids: 岩場の急流（大きな岩・白い泡・松・小さな滝）
    /// - Falls: 滝・鳥居の最終コース（崖・いくつもの滝・赤い鳥居）
    /// </summary>
    internal enum CourseTheme
    {
        Village,
        Rapids,
        Falls,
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
                // 岩瀬ステークスの港丘川（渦とよどみ・増水）、Mountain Shape の中つ都川（急な落ち込み）、激流の谷は岩場の急流
                case "minatooka":
                case "nakatsumiyako":
                case "test_rapid":
                    return CourseTheme.Rapids;
                // せせらぎ杯の峠下川・大都川・古都川は里のせせらぎ
                case "togeshita":
                case "otomiyako":
                case "kotogawa":
                    return CourseTheme.Village;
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
            if (theme != CourseTheme.Village) return true;
            return segment.HasTag(SegmentTags.Rapid) || segment.HasTag(SegmentTags.Waterfall);
        }
    }
}

namespace NagaRace.Presentation.Characters
{
    /// <summary>
    /// 顔の表情。値は表情テクスチャ（4×4 マス）のマス番号と同じ。
    /// 並びを変えるときは Tools/make_face_atlas.py の EXPRESSIONS も合わせて変える。
    /// </summary>
    public enum FaceExpression
    {
        Normal = 0,
        Blink = 1,
        Excited = 2,
        /// <summary>キリッ（葉脈炉の始動中）。</summary>
        Determined = 3,
        /// <summary>必死（OVER FLOW 中）。</summary>
        Desperate = 4,
        /// <summary>びっくり（岩・渦）。</summary>
        Surprised = 5,
        /// <summary>いたた（ダメージ）。</summary>
        Hurt = 6,
        /// <summary>ボロボロ（傷みが重い・故障・ロスト）。</summary>
        Battered = 7,
        /// <summary>にっこり（1着・ゴール）。</summary>
        Joy = 8,
        Sad = 9,
        Cry = 10,
        /// <summary>ぐったり（疲れ。数値は出さず顔で伝える: Q-22）。</summary>
        Tired = 11,
        Sleepy = 12,
        Smug = 13,
        Angry = 14,
        /// <summary>うっとり（ホームでなでる）。</summary>
        Love = 15,
    }

    public static class FaceExpressionExtensions
    {
        /// <summary>目を開けている表情（ときどきまばたきさせる）。</summary>
        public static bool CanBlink(this FaceExpression expression)
        {
            switch (expression)
            {
                case FaceExpression.Normal:
                case FaceExpression.Excited:
                case FaceExpression.Determined:
                case FaceExpression.Sad:
                case FaceExpression.Tired:
                case FaceExpression.Smug:
                case FaceExpression.Angry:
                    return true;
                default:
                    return false;
            }
        }
    }
}

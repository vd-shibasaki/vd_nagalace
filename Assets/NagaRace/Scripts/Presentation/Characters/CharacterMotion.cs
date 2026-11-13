namespace NagaRace.Presentation.Characters
{
    /// <summary>正式モデルの体の動き（Animator のステート名と同じ）。</summary>
    public enum CharacterMotion
    {
        /// <summary>待機（息をするようにふくらむ。ループ）。</summary>
        Idle,
        /// <summary>歩き（クリボーのように体をゆらして足を交互に出す。ループ）。</summary>
        Walk,
        /// <summary>よろこび（縮んでから跳ねる。終わると待機に戻る）。</summary>
        Happy,
        /// <summary>いたた（つぶれて震える。終わると待機に戻る）。</summary>
        Hurt,

        // ならし（育成）の動き
        /// <summary>日なたぼっこ・朝露浴（ゆったりゆれてうっとり。ループ）。</summary>
        Bask,
        /// <summary>風ならし・激流ならし（前にかがんでふんばる。ループ）。</summary>
        Brace,
        /// <summary>小川流し・渦・石間抜け（足をばたばたさせて水をかく。ループ）。</summary>
        Paddle,
        /// <summary>ぶつかり稽古（ためて体当たり。終わると待機に戻る）。</summary>
        Tackle,
        /// <summary>葉脈炉同調（縮んで力をため、伸びる。ループ）。</summary>
        Charge,
        /// <summary>休養（こてんと傾いてすやすや。ループ）。</summary>
        Sleep,
        /// <summary>へとへと（しなだれて、そのまま止まる）。</summary>
        Tired,
    }
}

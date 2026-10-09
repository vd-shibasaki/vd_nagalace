# 11. 非同期PvP・バックエンド（MVP後）

## 1. 原則

コアループが面白いことを確認してから導入。

## 2. 非同期PvP

相手プレイヤーの現役キャラを「RaceSnapshot」として保存。

マッチング:
- Rating
- Character strength band
- League

相手本人はオフラインでもよい。

### 2.1 他プレイヤーの親木【Q-19】

接ぎ木の相手として、他プレイヤーの親木を借りられるようにする（05 §11.1 で MVP の対象外とした入手先）。導入は非同期PvP と同じ時期。

- 公開するのは親木のスナップショット（系譜4代・葉統・先天因子・後天因子・伸びしろの傾向・戦績）。持ち主の手元の親木は減らない
- 系譜には名木・大祖の id をそのまま使い、配合理論（05 §11.3）はローカルと同じ規則で判定する。ただし判定・生成に使う系譜と伸びしろはサーバ側の記録で検証し、クライアントの計算結果をそのまま信用しない（§3）
- 借り賃をコイシで払うかは導入時に決める。払う場合も課金で買えないコイシだけを使う（Q-34）。お金がなくても自分の親木・始まりの親木で次の世代を迎えられる原則は変えない
- 強すぎる親木が出回って強さがインフレしないよう、借りられる回数・期間の上限を検討する（§6）

## 3. 改ざん対策

クライアント結果を全面信用しない。

将来:
- seed発行
- race input log（Tick 付きの入力列。§5）
- 系譜・伸びしろ・因子の検証（§2.1）
- result validation
- suspicious result detection

## 4. Ranking

- Weekly
- Season
- Course Time
- MOST HIGHER RIVER record

## 5. Ghost / Replay

Replayデータ:
- snapshot
- seed
- 入力列（Tick 付き。時刻ではなく Tick 番号で記録する。v1.1）
  - 【Q-15】予熱の止め位置
  - 葉脈炉の始動・解除
  - 【Q-31】引き上げ

動画そのものを保存しない。

## 6. Live Ops

候補:
- 季節
- 雨季
- 紅葉祭
- 特殊大会
- 限定外観

強さのインフレを避ける。

## 7. 課金

購入してしか勝てないキャラは禁止方針。

【Q-7・Q-34】能力・伸びしろ・寿命を上げる商品は売らない。コイシ（ゲーム内のお金）は課金で買えない。課金による復活も行わない（CLAUDE.md §9）。PvP の公平性はこの前提で守る（01 §10）。

## 8. Analytics

最低限:
- tutorial completion
- training choices
- race starts
- furnace activation timing
- 【Q-15】preheat stop position / furnace budget usage（予熱の止め位置・炉の予算の使い方）
- overflows
- 【Q-31】pull-outs（引き上げ）
- retirements
- losses
- grafting
- 【Q-21】inheritance theories（成立した配合理論）
- 【Q-27】weekly plan edits（週の予定の組み替え）
- 【Q-34】koishi income / spending（コイシの出入り）
- session length

目的:
面白さ改善。
過度な課金誘導のためだけに使用しない。

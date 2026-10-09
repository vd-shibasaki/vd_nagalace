# 08. データモデル・セーブ仕様

> **v1.1 改訂（2026-10-02 仕様レビュー）** CharacterState に不足項目を追加、Replay入力をTick番号に変更。追記箇所には【v1.1】を付ける。
>
> **v1.2 改訂（2026-10-08）** 寿命・枯葉・始まりの親木・語り手・プレイヤーの項目と、そのMigrationを追記。追記箇所には【v1.2】を付ける。

## 1. CharacterState

```json
{
  "id": "uuid",
  "name": "アカネ",
  "speciesId": "maple",
  "lineageId": "lineage-001",
  "generation": 3,
  "ageTurn": 27,
  "growthPhase": "Growth",
  "condition": "Good",
  "fatigue": 18,
  "durability": 76,
  "maxDurability": 92,
  "stats": {
    "flowSpeed": 72,
    "acceleration": 81,
    "buoyancy": 48,
    "stability": 45,
    "toughness": 55,
    "judgement": 68
  },
  "furnace": {
    "output": 84,
    "startup": 70,
    "criticalDuration": 52,
    "cooling": 40,
    "durability": 58
  },
  "traits": ["rapid_lover", "late_boost"],
  "bodyTraits": ["slightly_dry"],
  "geneFactors": ["high_output"],
  "record": {
    "starts": 12,
    "wins": 4
  },
  "status": "Active"
}
```

【v1.1】追加項目（上記JSONに加える）:

```json
{
  "personality": "gambler",
  "growthType": "Normal",
  "affinities": { "rapid": 70, "whirlpool": 40, "narrow": 55, "deep": 45,
                  "sprint": 60, "middle": 55, "long": 35 },
  "bodyAccumulation": { "moisture": 0, "dryness": 34, "toughness": 0,
                        "rapidExperience": 12, "collisionExperience": 5, "furnaceStress": 20 },
  "parentTreeIds": ["tree-a", "tree-b"],
  "bornDay": 1,
  "endedDay": null,
  "endReason": null
}
```

- `stats.toughness` は主能力「頑丈」。HP相当は `durability / maxDurability`（02 §4）
- `status`: `Active` / `Retired` / `Lost`。Lost・引退後もデータは削除せず Album から参照する
- `endReason`: `Retired` / `LostRapidAccident` / `LostFurnace` / `LostDurability` 等

【v1.2】追加・変更項目（2026-10-08）:

```json
{
  "growthPhaseDays": { "Young": 10, "Growing": 24, "Peak": 28, "Autumn": 16, "Withered": 14 },
  "lifespanLossDays": 3,
  "witheredChosen": false,
  "originTreeId": "starter-tree-rapid",
  "narratorId": "narrator-bold",
  "witheredTraitId": "trait-last-flow",
  "potential": { "flowSpeed": 88, "acceleration": 74, "buoyancy": 70, "stability": 81, "toughness": 66, "judgment": 79 },
  "pedigree": { "sireSideIds": [], "damSideIds": [] },
  "inheritanceTheories": ["Resonance", "VariedFlow"]
}
```

- `growthPhaseDays`: 誕生時に決めた各フェーズの日数。枯葉（Withered）も日数を持つ（02 §6.3）
- `lifespanLossDays`: これまでに縮んだ寿命の合計日数。枯葉→紅葉の順に削った結果のフェーズ日数は、`growthPhaseDays` と `lifespanLossDays` から毎回計算する（保存は元の日数と合計だけ）
- `witheredChosen`: 紅葉期の最終日に「まだ走らせる」を選んだか。false のまま紅葉期を終えた個体は引退扱い
- `originTreeId`: 芽吹きで生まれた場合の始まりの親木。接ぎ木で生まれた場合は null（`parentTreeIds` を使う）
- 【Q-22】`potential`: 主能力ごとの伸びしろ（上限）。誕生時に決まり変わらない。画面には出さない（05 §11.4）
- 【Q-21】`pedigree`: 4代前までの祖先 id（A側・B側、各15本。葉っぱ id または名木 id）。親木から計算できるが、親木が消えても系譜を表示できるよう誕生時にコピーして持つ
- 【Q-21】`inheritanceTheories`: 誕生時に成立した配合理論（05 §11.3）。アルバム・系譜・配合の手帳に使う
- 【Q-8】`witheredTraitId`: 枯葉専用の特性。誕生時に決まり、枯葉になるまで画面に出さない（02 §6.2）
- 【Q-6】`narratorId`: この個体の担当の語り手。迎えた時点で決まり、以後変わらない（02 §15）
- `status` に `Fallen`（寿命で散った）を追加。後天因子の扱いは `Retired` と同じ
- `endReason` に `LifespanEnded`（寿命）・`LostTraining`（調教でのロスト）を追加
- 寿命の残り・調子・疲労は保存するが画面には数値で出さない（02 §8.1）

## 2. SpeciesDefinition

```json
{
  "id": "maple",
  "displayName": "モミジ",
  "baseRanges": {},
  "growthBias": {},
  "affinityBias": {},
  "visualAddress": "character/maple/default"
}
```

### 2.1 NarratorDefinition【v1.2】

```json
{
  "id": "narrator-bold",
  "displayName": "（未定）",
  "style": "攻めの育て屋",
  "trainingMultiplier": { "rapid_training": 1.2, "rest": 0.9 },
  "fatigueMultiplier": 1.15,
  "lifespanLossMultiplier": 1.2,
  "furnaceGrowthMultiplier": 1.0,
  "visualAddress": "narrator/bold/default",
  "commentSetId": "comments/bold"
}
```

- 補正値はすべて暫定（13 調整可能）。得意と不得意の両方を持たせる
- コメントは段階（寿命・調子・疲労・寿命の縮み）ごとの文面セット。段階との対応は全語り手で共通、言い回しだけ変える

### 2.2 StarterTreeDefinition【v1.2】

```json
{
  "id": "starter-tree-rapid",
  "displayName": "（未定）",
  "speciesId": "lotus",
  "lineageId": "lineage-starter-rapid",
  "baseRanges": {},
  "affinityBias": { "rapid": 15 },
  "furnaceBias": {},
  "growthTypeWeights": { "Normal": 2, "Early": 1, "Late": 1, "Lasting": 1 },
  "description": "激流が得意な系統"
}
```

- 【Q-14】3本の種類: furnace＝モミジ（maple）/ sturdy＝イチョウ（ginkgo）/ rapid＝ハス（lotus）（02 §16）
- 始まりの親木はゲーム開始時に `parentTrees[]` に登録する。`origin: "Starter"`、使用回数の上限なし

## 3. RaceCourse

```json
{
  "id": "stream_001",
  "name": "公園の小川",
  "distance": 1200,
  "danger": 1,
  "weatherTags": [],
  "segments": []
}
```

## 4. TrainingResult

```json
{
  "characterId": "uuid",
  "trainingId": "rapid_training",
  "statDeltas": {},
  "fatigueDelta": 18,
  "durabilityDelta": -4,
  "traitEvents": [],
  "injury": null
}
```

## 5. RaceSnapshot

非同期PvPを見据える。

```json
{
  "characterId": "uuid",
  "version": 1,
  "stats": {},
  "furnace": {},
  "traits": [],
  "aiStyle": "Standard",
  "visualIds": {}
}
```

個人セーブ全体を相手へ配布しない。

## 6. RaceReplay

```json
{
  "raceSeed": 12345678,
  "courseId": "course_001",
  "entrants": [],
  "playerInputs": [
    {"tick": 428, "type": "FurnaceOn"},
    {"tick": 490, "type": "FurnaceOff"}
  ]
}
```

【v1.1】入力時刻は秒（float）ではなく **Tick番号（int）** で記録する。float秒は丸め誤差で再生時に1Tickずれる可能性があるため。
あわせて `simVersion`（シミュレーションロジックのバージョン）と `balanceHash`（使用したバランス設定のハッシュ）を記録し、不一致のリプレイは再生しない。

【Q-15】スタート前の予熱の結果を `preheatStop`（止めた位置。0〜1000 の整数、押さなかった場合は null）として持つ。始動入力 `FurnaceOn` はそのまま Tick で記録し、ぴったり始動かどうかは Tick から再計算する（保存しない）。葉力チャンスの入力（`LeafChance`）は廃止する。【Q-31】引き上げ（棄権）は `{"tick": n, "type": "PullOut"}` で記録する。旧形式のリプレイは `simVersion` 不一致として再生しない。

## 7. SaveGame

```text
schemaVersion
user
calendar
characters[]
lineages[]
parentTrees[]
inventory
album[]
raceHistory[]
settings
```

【Q-34】`user.koishi`（所持金）と `user.totalKoishiEarned`（累計）を持つ。個体は `earnedPrize`（獲得賞金。格付けに使う）を持つ。`inventory` に育成の道具、`home` に飾り・親木園の手入れの段階を持つ。

【Q-23】`activeCharacterId`（現役。最大1体）と `seedlingCharacterId`（苗。最大1体、なければ null）を持つ。苗は `status: Seedling` とし、育成・出走の対象外。

【v1.2】`user` に `playerName`・`narratorId` を持つ（【Q-13】`playerAppearanceId` は持たない。プレイヤーは姿を出さない）。【Q-6】`user.narratorId` は「次に迎えるときの既定の語り手」（最後に選んだ語り手）。補正・コメントには個体の `narratorId` を使う。`parentTrees[]` の各要素に `origin`（`Starter` / `Character`）を持つ。

## 8. Migration

schemaVersion更新時:
`ISaveMigration`

例:
V1 -> V2。

古いセーブが読めない変更を無処理で入れない。

【v1.2】v1.2 の項目追加は Migration で埋める:
- `growthPhaseDays.Withered`: 成長タイプのレンジから Seed 固定で決める。すでに枯葉の個体は、その日から枯葉期を始めたものとして日数を与える
- `lifespanLossDays`: 0
- `witheredChosen`: すでに枯葉の個体は true、それ以外は false
- `user.playerName` / `user.narratorId`: 既定値を入れ、次回起動時に設定できるようにする（はじまりはやり直さない）
- 始まりの親木: 未登録なら既定の1本を登録する
- 【Q-6】個体の `narratorId`: `user.narratorId` を入れる
- 【Q-8】個体の `witheredTraitId`: 個体の Seed で抽選して入れる
- 【Q-22】個体の `potential`: 現在の能力 ＋ 系統の基準から決めた余裕（既存の個体が急に伸びなくならないよう、現在値 +15 を下限にする）
- 【Q-21】個体の `pedigree`: 親木の記録からたどれる範囲で埋め、たどれない祖先は空にする

## 9. マスターデータ

ゲームバランス数値はコード直書きしない。

対象:
- stat cap
- training values
- furnace values
- durability
- growth
- race randomness
- lost risk
- tournament rewards

ScriptableObject または JSON/CSVインポートから管理。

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
  "lineageId": "line-kouen",
  "generation": 3,
  "ageTurn": 27,
  "growthPhase": "Growing",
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

- `growthPhase`: `Young`（若葉）/ `Growing`（成長）/ `Peak`（最盛）/ `Autumn`（紅葉）/ `Withered`（枯葉）。`growthPhaseDays` のキーと同じ名前を使う（v1.1 の旧値 `Growth` は Migration で `Growing` に読み替える。§8）

【v1.1】追加項目（上記JSONに加える）:

```json
{
  "personality": "gambler",
  "growthType": "Normal",
  "affinities": { "rapid": 70, "whirlpool": 40, "narrow": 55, "deep": 45,
                  "sprint": 60, "middle": 55, "long": 35 },
  "bodyAccumulation": { "moisture": 0, "dryness": 34, "toughness": 0,
                        "rapidExperience": 12, "collisionExperience": 5, "furnaceStress": 20,
                        "rockExperience": 0 },
  "parentTreeIds": ["tree-a", "tree-b"],
  "bornDay": 1,
  "endedDay": null,
  "endReason": null
}
```

- `stats.toughness` は主能力「頑丈」。HP相当は `durability / maxDurability`（02 §4）
- 【Q-29】`bodyAccumulation.rockExperience`: 体質「岩慣れ」の累積値（05 §2.0）
- `status`: `Active` / `Retired` / `Lost`。Lost・引退後もデータは削除せず Album から参照する（全値の一覧は下の【Q-23】を参照）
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
  "potential": { "flowSpeed": 88, "acceleration": 74, "buoyancy": 70, "stability": 81, "toughness": 66, "judgement": 79 },
  "pedigree": { "sideA": [], "sideB": [] },
  "inheritanceTheories": ["Resonance", "VariedFlow"]
}
```

【Q-19〜Q-34】追加項目（2026-10-09）:

```json
{
  "birthOrigin": "Graft",
  "earnedPrize": 3200,
  "record": {
    "starts": 12, "wins": 4, "retired": 0, "pulledOut": 1,
    "winsByGrade": { "Debut": 1, "Local": 2, "Graded": 1, "G1": 0, "MostHigherRiver": 0 },
    "wonTournamentIds": ["tour-mebuki-cup"]
  },
  "eventLog": [
    { "day": 35, "eventId": "ev-gambler-rapid", "choiceId": "go-together" }
  ]
}
```

- 【Q-19】`birthOrigin`: `Sprout`（芽吹き。`originTreeId` を使う）/ `Graft`（接ぎ木。`parentTreeIds` を使う）/ `Wild`（野生の葉っぱ。`parentTreeIds` は空、`pedigree` だけを持つ）
- 【Q-33】`earnedPrize`: 獲得賞金（コイシ）。出られる大会の格を決める（02 §2.2）。個体ごとで、次の世代には引き継がない
- 【Q-31/Q-33】`record`（§1 冒頭の `record` を置き換える）: 格のキーは 02 §2.2 の 新葉戦＝`Debut` / 地方＝`Local` / 重賞＝`Graded` / `G1` / `MostHigherRiver`。`retired`（リタイア）・`pulledOut`（引き上げ＝競走中止）・`winsByGrade`（格ごとの勝利数。「重賞で1勝」の出走資格に使う）・`wonTournamentIds`（勝った大会。名葉の記憶 05 §11.3 に使う。ロストしても残る Q-32）
- 【Q-28】`eventLog`: 週の途中の出来事と選んだ選択肢。アルバム・系譜で読み返す（05 §12.1）。「同じ出来事は1世代で1回まで」の判定にも使う

- `growthPhaseDays`: 誕生時に決めた各フェーズの日数。枯葉（Withered）も日数を持つ（02 §6.3）
- `lifespanLossDays`: これまでに縮んだ寿命の合計日数。枯葉→紅葉の順に削った結果のフェーズ日数は、`growthPhaseDays` と `lifespanLossDays` から毎回計算する（保存は元の日数と合計だけ）
- `witheredChosen`: 紅葉期の最終日に「まだ走らせる」を選んだか。false のまま紅葉期を終えた個体は引退扱い
- `originTreeId`: 芽吹きで生まれた場合の始まりの親木。接ぎ木で生まれた場合は null（`parentTreeIds` を使う）
- 【Q-22】`potential`: 主能力ごとの伸びしろ（上限）。誕生時に決まり変わらない。画面には出さない（05 §11.4）
- 【Q-21】`pedigree`: 4代前までの祖先 id（`sideA` = 親木A側、`sideB` = 親木B側、各15本。葉っぱ id・名木 id・大祖 id）。各側の並びは世代順・左から（[0] 親、[1..2] 祖父母、[3..6] 曾祖父母、[7..14] 高祖父母）。不明な祖先は null。親木から計算できるが、親木が消えても系譜を表示できるよう誕生時にコピーして持つ。芽吹きの個体は `sideA` に始まりの親木とその系譜（§2.2）を入れ、`sideB` は空
- 【Q-21】`inheritanceTheories`: 誕生時に成立した配合理論（05 §11.3）。アルバム・系譜・配合の手帳に使う。値: `Resonance`（葉脈の共鳴）/ `OverResonance`（濃すぎる共鳴）/ `VariedFlow`（多彩な流れ）/ `Confluence`（流れの合流）/ `ClearFlow`（澄んだ流れ）/ `HiddenPair`（隠し配合）/ `ResemblesA` / `ResemblesB`（A似・B似）/ `FamedMemory`（名葉の記憶）
- 【Q-8】`witheredTraitId`: 枯葉専用の特性。誕生時に決まり、枯葉になるまで画面に出さない（02 §6.2）
- 【Q-41】`appearance`: 見た目の遺伝情報 `{ hueShift, saturationShift, brightnessShift, pattern, patternStrength, carriedPattern, size }`。`pattern` / `carriedPattern` は `None` / `Variegated` / `Margin` / `Stripe` / `Autumn` / `VeinGlow`。`carriedPattern`（隠れた模様）は画面に出さない。親木（`parentTrees[]`）も同じ形で持つ。古いセーブに無い場合は基本の見た目（すべて0・大きさ1・模様なし）として読む（05 §13）
- 【Q-6】`narratorId`: この個体の担当の語り手。迎えた時点で決まり、以後変わらない（02 §15）
- `status` に `Fallen`（寿命で散った）を追加。後天因子の扱いは `Retired` と同じ
- `endReason` に `LifespanEnded`（寿命）・`LostTraining`（調教でのロスト）を追加
- 寿命の残り・調子・疲労は保存するが画面には数値で出さない（02 §8.1）。【Q-10】耐久（durability）、【Q-22】伸びしろ（potential）も同じく数値で出さない
- 【Q-23】`status` の全値: `Seedling`（苗。育成・出走の対象外）/ `Active`（現役。最大1体）/ `Retired`（引退）/ `Fallen`（寿命で散った）/ `Lost`（ロスト）。遷移: Seedling →（現役が引退・散る・ロスト）→ Active → Retired / Fallen / Lost。【Q-32】Retired・Fallen・Lost のどれでも親木になれる（Lost は後天因子を失う）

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
  "lineageId": "line-mikagami",
  "baseRanges": {},
  "affinityBias": { "rapid": 15 },
  "furnaceBias": {},
  "growthTypeWeights": { "Normal": 2, "Early": 1, "Late": 1, "Lasting": 1 },
  "description": "激流が得意な系統",
  "pedigree": { "sideA": [], "sideB": [] },
  "symbolFactorId": "rapid_master"
}
```

- 【Q-14】3本の種類: furnace＝モミジ（maple）/ sturdy＝イチョウ（ginkgo）/ rapid＝ハス（lotus）（02 §16）
- 始まりの親木はゲーム開始時に `parentTrees[]` に登録する。`origin: "Starter"`、使用回数の上限なし
- 【Q-36】`pedigree`: 始まりの親木も系譜（大祖を含む祖先。12）を持つ。形式は CharacterState の `pedigree` と同じ（§1）。芽吹きの子・接ぎ木の子の系譜計算と配合理論の判定に使う
- 【Q-36】`symbolFactorId`: 系統の象徴となる**先天因子**を1つ持つ（05 §6.1 の「未決」を確定）。後天因子は持たない

### 2.3 FamousTreeDefinition【Q-19】

```json
{
  "id": "famous-tree-001",
  "displayName": "（12 の叩き台）",
  "speciesId": "maple",
  "lineageId": "line-kouen",
  "pedigree": { "sideA": [], "sideB": [] },
  "factorIds": [],
  "wonTournamentIds": [],
  "rentKoishi": 1500,
  "unlockCondition": { "type": "WinTournament", "tournamentId": "tour-mebuki-cup" }
}
```

- 名木は定義データ。セーブには解放状態（`unlockedFamousTreeIds`。§7）だけを持ち、`parentTrees[]` には入れない
- `rentKoishi`: 【Q-34】借り賃（02 §17）。`wonTournamentIds` は名葉の記憶（05 §11.3）に使う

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

- `segments[]` の各要素は 04 §2 の FlowSegment（【Q-15】`furnaceZone`、【Q-17】`flowProfile`・`obstacles[]` を含む）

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
  "personality": "gambler",
  "affinities": {},
  "witheredTraitId": null,
  "aiStrategy": "Standard",
  "visualIds": {}
}
```

- 【Q-16】`aiStrategy`: AI作戦 `Safe` / `Standard` / `Aggressive`（04 §3）。旧名 `aiStyle` から改名

個人セーブ全体を相手へ配布しない。

## 6. RaceReplay

```json
{
  "simVersion": 3,
  "balanceHash": "sha1-...",
  "raceSeed": 12345678,
  "courseId": "course_001",
  "conditions": { "weather": "Rain", "waterLevel": "High", "roughnessMod": 1.0 },
  "entrants": [],
  "player": { "aiStrategy": "Standard", "autoFurnace": false, "preheatStop": 712 },
  "playerInputs": [
    {"tick": 428, "type": "FurnaceOn"},
    {"tick": 490, "type": "FurnaceOff"},
    {"tick": 1210, "type": "PullOut"}
  ]
}
```

- 【Q-15/Q-31】入力の種類: `FurnaceOn` / `FurnaceOff` / `PullOut` / `AutoFurnaceOverride`（おまかせ炉から手動への切替。04 §8.5）
- `conditions` は 04 §2.1 の RaceConditions。世界 Seed から再計算できるが、Replay 単体で再生できるよう保存する
- 【Q-36】レース中は入力のたびにこの形式で保存しておき、強制終了からの再開時に最後まで再シミュレーションして結果を確定する（07 §9）

【v1.1】入力時刻は秒（float）ではなく **Tick番号（int）** で記録する。float秒は丸め誤差で再生時に1Tickずれる可能性があるため。
あわせて `simVersion`（シミュレーションロジックのバージョン）と `balanceHash`（使用したバランス設定のハッシュ）を記録し、不一致のリプレイは再生しない。

【Q-15】スタート前の予熱の結果を `preheatStop`（止めた位置。0〜1000 の整数、押さなかった場合は null）として持つ。始動入力 `FurnaceOn` はそのまま Tick で記録し、ぴったり始動かどうかは Tick から再計算する（保存しない）。葉力チャンスの入力（`LeafChance`）は廃止する。【Q-31】引き上げ（棄権）は `{"tick": n, "type": "PullOut"}` で記録する。旧形式のリプレイは `simVersion` 不一致として再生しない。

## 7. SaveGame

```text
schemaVersion
user                     // playerName, narratorId, koishi, totalKoishiEarned
calendar                 // 日付・世界Seed
activeCharacterId        // 【Q-23】
seedlingCharacterId      // 【Q-23】
characters[]
lineages[]
parentTrees[]
unlockedFamousTreeIds[]  // 【Q-19】解放済みの名木
theoryNotebook           // 【Q-20】配合の手帳 { discoveredTheoryIds[], discoveredHiddenPairIds[] }
wildEncounter            // 【Q-19】{ season, candidateIds[], adoptedId | null, passed }
weekPlan                 // 【Q-27】{ weekStartDay, days[4], currentDayIndex, stopReason | null }
pendingRace              // 【Q-36】レース中の再開用（Replay 形式。終われば null）
inventory                // 【Q-34】育成の道具
home                     // 【Q-34】飾り・親木園の手入れの段階
album[]
raceHistory[]            // 着順・賞金・競走中止（PullOut）を含む
settings
```

- 【Q-27】天気予報と週末の川の見込みは世界 Seed と日付から再計算できるので保存しない（05 §12）。保存するのは組んだ予定と進み具合だけ
- 【Q-28】出来事の履歴は個体の `eventLog`（§1）に持つ

【Q-34】`user.koishi`（所持金）と `user.totalKoishiEarned`（累計）を持つ。個体は `earnedPrize`（獲得賞金。格付けに使う）を持つ。`inventory` に育成の道具、`home` に飾り・親木園の手入れの段階を持つ。

【Q-23】`activeCharacterId`（現役。最大1体）と `seedlingCharacterId`（苗。最大1体、なければ null）を持つ。苗は `status: Seedling` とし、育成・出走の対象外。

【v1.2】`user` に `playerName`・`narratorId` を持つ（【Q-13】`playerAppearanceId` は持たない。プレイヤーは姿を出さない）。【Q-6】`user.narratorId` は「次に迎えるときの既定の語り手」（最後に選んだ語り手）。補正・コメントには個体の `narratorId` を使う。`parentTrees[]` の各要素に `origin`（`Starter` / `Character`）を持つ。【Q-19】`Character` には野生の葉っぱ出身の個体も含む。名木は `parentTrees[]` に入れず、定義データ（§2.3）＋ `unlockedFamousTreeIds` で扱う。【Q-32】`Character` の元の個体の `status` は `Retired` / `Fallen` / `Lost` のどれでもよい。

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
- 【Q-21】個体の `pedigree`: 親木の記録からたどれる範囲で埋め、たどれない祖先は空にする（キーは `sideA` / `sideB`。旧 `sireSideIds` / `damSideIds` は読み替える）
- 【Q-22】`potential` のキー `judgment` は `judgement` に読み替える

【Q-19〜Q-36】2026-10-09 の項目追加の Migration:
- `growthPhase`: 旧値 `Growth` → `Growing`
- 個体の `bodyAccumulation.rockExperience`: 0
- 個体の `inheritanceTheories`: 空配列
- 個体の `birthOrigin`: `originTreeId` があれば `Sprout`、それ以外は `Graft`
- 個体の `earnedPrize`: 過去の `raceHistory` の賞金から合計する。たどれなければ 0
- 個体の `record`: `retired` / `pulledOut` は `raceHistory` から数え、なければ 0。`winsByGrade` / `wonTournamentIds` は `raceHistory` から埋め、たどれなければ `wins` を全部 `Local` として扱う
- 個体の `eventLog`: 空配列
- `user.koishi` / `user.totalKoishiEarned`: 全個体の `earnedPrize` の合計（なければ 0）
- `activeCharacterId`: `status: Active` の個体が1体ならその個体。**複数いる場合は、最後に育成・出走した1体を現役にし、残りは `Retired`（引退扱い）にして `parentTrees[]` へ登録する**。いなければ null
- `seedlingCharacterId`: null
- `unlockedFamousTreeIds`: 旧セーブの勝利実績から解放条件を満たす名木を解放する
- `theoryNotebook`: 既存個体の `inheritanceTheories` から発見済みにする（空なら空）
- `wildEncounter` / `weekPlan` / `pendingRace`: null（次の週・季節から始める）
- `inventory` の道具・`home`: 既定値
- 始まりの親木の `pedigree` / `symbolFactorId`（【Q-36】）: 定義データから参照するのでセーブの変換は不要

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
- 【Q-15】furnace budget / preheat / furnaceZone multipliers / rampFullSeconds
- 【Q-17】flow profile / obstacles
- 【Q-21】inheritance theories / leaf lines / hidden pairs / famous trees
- 【Q-27/Q-28】weather forecast error / weekend river / weekly events
- 【Q-33/Q-34】prize grades / shop prices

ScriptableObject または JSON/CSVインポートから管理。（M1〜M7 は JSON。07 §10.1）

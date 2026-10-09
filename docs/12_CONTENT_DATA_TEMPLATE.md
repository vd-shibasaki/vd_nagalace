# 12. コンテンツ追加テンプレート

> **id の書き方** 既存の JSON データ（種類・ならし・因子）は snake_case（例: `maple` / `sun` / `rapid_master`）。v1.2 以降に追加する定義（語り手・始まりの親木・名木・大会・出来事・特性・葉統・大祖）は 08 に合わせて `種類-名前` のハイフン区切り（例: `narrator-careful` / `tour-mebuki-cup` / `trait-last-flow` / `line-kouen`）。葉統を指すキー名は、実装（CharacterState.LineageId）に合わせてどの定義でも `lineageId` とする。
> キー名は 08 のデータモデルに合わせる。

## Character Species

```yaml
id: maple
displayName: モミジ
archetype: speed
visualAddress: character/maple/default
lineageId: line-kouen         # 始祖の葉統（下の「葉統」）。子の葉統は A似・B似の側を継ぐ
baseRanges:
  flowSpeed: [55, 75]
  acceleration: [65, 85]
  buoyancy: [35, 55]
  stability: [30, 55]
  toughness: [30, 55]
  judgement: [45, 70]
furnace:
  output: [70, 90]
  criticalDuration: [35, 60]
affinityBias: {}               # 02 §5.2
growthBias: {}
personalityWeights:            # 性格（1つ・AI傾向。02 §5.1）
  Gambler: 2
  Standard: 1
traitWeights:                  # 特性（0〜数個・能力補正。02 §5.1）
  trait-rapid-lover: 2
  trait-last-stretch: 1
```

種類の一覧（MVP）:

| id | 種類 | 備考 |
|---|---|---|
| maple | モミジ | 始まりの親木（葉脈炉）。Q-14 |
| ginkgo | イチョウ | 始まりの親木（丈夫）。Q-14 |
| lotus | ハス | 始まりの親木（激流）。Q-14 |
| sakura | サクラ | |
| acorn | ドングリ | |
| bad_leaf | 悪葉っぱ | |
| sasa | ササ | 【Q-25】新しい種類（笹舟の葉統）。見た目は既存種類の色違いで代用してよい（06 §14） |
| pine | 松葉 | 【Q-25】新しい種類（松風の葉統。まつおうじ葉しょう）。同上 |

## Training

```yaml
id: sun
name: 日向ならし
fatigue: 8
risk: 1
growth:                        # キーは 05 §2.1 の内部パラメータ
  stats.flowSpeed: 1.0
  furnace.output: 0.6
weather:                       # 【Q-29】05 §2.0 の ○・△ を倍率で持つ
  Sunny: 1.3
  Cloudy: 1.0
  Rain: 0.5
  HeavyRain: 0.3
  Wind: 1.0
season:                        # 【Q-29】季節の味付け（軽め）
  Summer: 1.15
waterLevelBonus: {}            # 【Q-29】石間抜けのみ（例: { Low: 1.3, Normal: 1.0, High: 0.8 }）
rainRestBonus: null            # 【Q-29】休養のみ。雨・大雨の日の回復倍率
body:                          # 体質の累積値（05 §4）
  dryness: 10
```

## Tournament

【Q-33・Q-35】格は獲得賞金で決まる（02 §2.2）。大一番は年に1回、決まった週に開かれる（02 §2.1）。

```yaml
id: tour-mebuki-cup
name: 芽吹きの杯
week: Spring2                  # 02 §2.1 の週（春1＝Spring1 … 冬3＝Winter3）
grade: G1                      # Debut / Local / Graded / G1 / MostHigherRiver（08 の格のキー）
courseId: stream_mebuki
distance: 1600
danger: 1
targetDurationSeconds: [60, 80]  # 04 §1。最高峰のみ 90〜110 を許容
entry:
  minEarnedPrize: 8000         # 獲得賞金の下限（02 §2.2）
  orWinsByGrade: { Graded: 1 } # または格ごとの勝利数
  phases: [Young, Growing]     # 若葉三冠の年齢条件（紅葉の杯は [Growing]）
  oncePerLife: true            # 一生に一度（若葉三冠）
prize:
  first: 5000                  # コイシ
  placeRates: [0.4, 0.25]      # 2着・3着は1着の 40% / 25%
riverNote: 小回り。カーブが多く流心が外へ寄る   # 04 §5.2 の流れの地図の方針
```

- 水量はデータに持たない。大会当日を含まない直前4日（前週の最終日を含む）の雨で決まる（05 §12。Q-36）
- 地方・新葉戦は毎週いくつか開かれる。`week` の代わりに `weeks: [...]` を持ってよい

## Trait

特性（02 §5.1）と枯葉専用の特性（02 §6.2）を同じ形で持つ。

```yaml
id: trait-rapid-lover
name: 激流好き
category: Normal               # Normal / Withered（枯葉専用。Q-8）
description: 激流区間で流速が上がるが、穏やかな区間では少し落ち着かない。
effects: []
inheritable: true              # 枯葉専用は false（継承せず、後天因子にも入れない）
```

```yaml
id: trait-last-flow
name: 最後のひと流れ
category: Withered
description: 最終区間で速度アップ。
effects: []
inheritable: false
drawWeights:                   # 【Q-8】誕生時の抽選の重み（系統・性格）
  byPersonality: { Cautious: 1, Gambler: 1 }
  bySpecies: {}
```

## Narrator【v1.2】

```yaml
id: narrator-careful
displayName: （未定）
style: 慎重な世話焼き
creature: frog                 # 【Q-12】カワセミ＝kingfisher / カエル＝frog / カワウソ＝otter
trainingMultiplier:            # ならし id ごとの調教の伸び
  rapid: 0.9                   # 不得意
  rest: 1.3                    # 休養の回復（得意）
fatigueMultiplier: 1.0
lifespanLossMultiplier: 0.7    # 寿命が縮みにくい（得意）
furnaceGrowthMultiplier: 1.0   # 炉の職人は 1.0 超
visualAddress: narrator/careful/default
commentSetId: comments/careful # 段階ごとの文面。段階の対応は全語り手共通
```

## Starter Tree【v1.2】

```yaml
id: starter-tree-sturdy
displayName: （未定）
speciesId: ginkgo
lineageId: line-ginsen         # 葉統 id（下の「葉統」の銀扇）
description: 丈夫な系統
baseRanges:
  toughness: [50, 70]
affinityBias: {}
furnaceBias: {}
growthTypeWeights:
  Lasting: 2
  Normal: 1
pedigree:                      # 【Q-36】系譜（大祖を含む）を持つ。系譜表の一番上は大祖
  sideA: [daiso-kitanomaiha]
  sideB: []
symbolFactorId: sturdy         # 【Q-36】系統を象徴する先天因子を1つ。後天因子は持たない
```

## Withered（枯葉化）【v1.2】

```yaml
witheredTransform:
  flowSpeed: +6
  acceleration: +3
  judgement: +4
  buoyancy: -6
  toughness: -10
  furnaceOutput: +8
  criticalDuration: -6
  maxDurabilityMultiplier: 0.5
witheredDaily:                 # 【Q-9】枯葉期の毎日の「乾き」（02 §6.1）
  gainChance: 0.4              # 流速か加速 +1
  lossChance: 0.5              # 浮力・頑丈・安定のどれか −1
  maxDurabilityPerDay: -1
judgementPerWitheredRace: 1    # 【Q-9】枯葉期のレース1回ごと
judgementPerWitheredRaceCap: 5
witheredDays:
  Early: [8, 12]
  Normal: [12, 16]
  Late: [12, 20]
  Lasting: [16, 24]
lifespanLoss:
  overflowDaysPerSecond: 1     # 【Q-36】RiskZone 合計1秒ごとに1日（端数切り上げ）
  overflowMaxDays: 3           # 1レースの上限
  majorInjury: 4
  highFatigue: 1
  autumnMinDays: 4
  minRemainingDays: 4
```

## Event（出来事）【Q-28】

```yaml
id: ev-gambler-rapid
kind: Personality              # Personality（葉っぱの個性）/ Nature（自然）/ Encounter（川辺の出会い）
title: 勝手に激流を見に行った
conditions:                    # 性格・体質・成長フェーズ・季節・担当の語り手
  personality: [Gambler]
  seasons: []
  phases: [Growing, Peak]
oncePerGeneration: true        # 続きもの・季節ものは false
text: comments/events/gambler-rapid
choices:
  - id: scold
    result: { condition: -1, body: { rapidExperience: 3 } }
  - id: go-together
    result: { stats.flowSpeed: 2, affinity.rapid: 3 }
    lifespanWarning: false     # 寿命を縮める選択肢は true。選ぶ前に語り手が必ず伝える
```

- 結果は小さく（能力 ±1〜3 等）。**出来事で Lost は起きない**（05 §12.1）
- 量の目安: 個性 12・自然 8・出会い 8 の計28本程度

## Inheritance Theory（配合理論の設定）【Q-21】

```yaml
resonance:                     # 葉脈の共鳴
  factorRateBonus: 20          # 継承率 +20ポイント（加算・上限90%。05 §8）
overResonance:                 # 濃すぎる共鳴
  minCount: 7
  maxDurabilityMultiplier: 0.9
  lateLifeDaysMultiplier: 0.8  # 紅葉期・枯葉期の日数
variedFlow:                    # 多彩な流れ
  minLinesInGreatGrandparents: 7
  lateLifeDaysMultiplier: 1.15
confluence:                    # 流れの合流
  resonanceEffectMultiplier: 1.5
  overResonancePenaltyMultiplier: 0.5
famousMemory:                  # 名葉の記憶
  potentialPerFamousLeaf: 2
  potentialCapPerStat: 10
potentialSlowdown:             # 伸びしろに近いほど鈍る（05 §11.4）
  - { remainingBelow: 10, multiplier: 0.5 }
  - { remainingBelow: 5, multiplier: 0.25 }
```

## Famous Tree（名木）【Q-19】

```yaml
id: famous-tree-kaedenoumigami
displayName: カエデノウミガミ
speciesId: maple
lineageId: line-kouen
pedigree: { sideA: [], sideB: [] }
factorIds: [high_output_vein]
wonTournamentIds: []
rentKoishi: 800                # 【Q-34】借り賃
unlockCondition: { type: Initial }   # Initial / WinTournament / EnterTournament / WinGrade
narratorHints: { constitution: B, temper: A, record: A, stamina: A, consistency: A }  # 語り手のひとことの材料。数値では見せない
```

- 元ネタ（下の表の社内用の列）はデータに持たせない（Q-25）

## Wild Encounter（野生の葉っぱ）【Q-19】

```yaml
season: Spring
count: [2, 3]                  # 季節ごとに出会う数
pedigreeSources: [famous-tree-*]  # 解放前の名木を含む
strengthBand: byRiverGrade     # 出会った川（大会の格）に応じた強さ帯
priceKoishi: [300, 5000]
```

## Annual Schedule（年間日程）【Q-35】

```yaml
weeks:
  Spring1: [tour-village-cup, local-*, debut-*]
  Spring2: [tour-mebuki-cup, local-*, debut-*]
  # … 02 §2.1 の表のとおり。冬1 が MOST HIGHER RIVER
```

## Shop Item（コイシの使い道）【Q-34】

```yaml
id: item-warm-moss
category: TrainingTool         # TrainingTool / HomeDecoration / GardenCare
priceKoishi: 300
effect: { restRecoveryMultiplier: 1.1 }  # 能力・伸びしろ・寿命を直接上げる効果は置かない（10 H-09）
```

- 親木園の手入れ（GardenCare）の効果は、苗の見た目・居心地（演出）と親木を残せる数に限る。能力には効かない（05 §11.5）

数値はすべて暫定。

実際のフォーマットはScriptableObjectまたはインポート形式に合わせて決定する。

## 葉統・名木・隠し配合（叩き台）【Q-18〜】（2026-10-09）

> 05 §11 の配合理論を MVP で成立させるためのデータ案。**名前・効果・解放条件はすべて叩き台**で、ユーザー確認前。決まったら 13 に記録する。

### 葉統（8種類）

葉統は「始祖となった葉っぱから続く家系」。種類（モミジ等）とは別の値で、接ぎ木で種類が混ざっても葉統は系譜で続く（子の葉統は A似・B似の側を継ぐ）。

| 葉統 | 読み | 始祖の種類 | 傾向 | 合流先（流れの合流の相手） | 由来・イメージ |
|---|---|---|---|---|---|
| 紅炎 | ほむら | モミジ | 葉脈炉・瞬発 | 水鏡 / 銀扇 | 紅葉の赤。炉の熱 |
| 銀扇 | ぎんせん | イチョウ | 頑丈・安定・長距離 | 花筏 / 団栗 | イチョウの扇形 |
| 水鏡 | みかがみ | ハス | 浮力・渦・激流 | 笹舟 / 紅炎 | 水面に映るハス。火を冷ます水 |
| 花筏 | はないかだ | サクラ | 加速・回避・狭所 | 水鏡 / 松風 | 川面を流れる桜の花びら |
| 団栗 | どんぐり | ドングリ | 接触・重さ・短距離 | 黒葉 / 銀扇 | 転がる木の実 |
| 笹舟 | ささぶね | ササ | 判断・流れ読み・持続 | 花筏 / 団栗 | 川に流して遊ぶ笹舟（本作の原点。02 §1） |
| 黒葉 | くろは | 悪葉っぱ | 妨害・奇襲・炉の爆発力 | 紅炎 / 笹舟 | ちょっと悪そうでかわいい家系 |
| 松風 | まつかぜ | 松葉 | 全体に高い・寿命が長め | 銀扇 / 水鏡 | まつおうじ葉しょうの家系。名木は葉しょうのみ |

- 始まりの親木の葉統: 葉脈炉＝紅炎 / 丈夫＝銀扇 / 激流＝水鏡（Q-14 の御三家）。【Q-36】始まりの親木は系譜（大祖）と、系統を象徴する先天因子1つ（暫定: 紅炎＝高速葉脈 `high_output_vein` / 銀扇＝強靭 `sturdy` / 水鏡＝急流巧者 `rapid_master`）を持つ
- 多彩な流れ（曾祖父母8本で7種類以上）は、8種類しかないのでとても難しい。野生の葉っぱで珍しい葉統を入れることが鍵になる
- ササ・松葉は新しい種類。MVP では見た目を既存種類の色違いで代用してよい（06 §14）

### 命名の方針（Q-25）
- **名木と大祖**は、実在の名馬を元ネタにした名前にする。ただし【Q-26】**元の名前の音を残さず、意味で連想させる**（商標の「類似」を避けるため）
  - よい例: サンデーサイレンス → スイレンワンデー（語順を入れ替えて睡蓮に）/ ハーツクライ → ハッパナキ（心の叫び → 葉っぱが泣く）/ オグリキャップ → ドングリボウシ（キャップ → 帽子）
  - 避ける例: 主要な音をそのまま残すもの（「〜クライ」「〜キャップ」「オルフェ〜」など）
  - 競馬好きへのオマージュは、名前よりも特徴（毛色・地方出身・気性・得意距離など一般的な特徴）で出す
- **始まりの親木・まつおうじ葉しょう・語り手・葉統**はオリジナルの名前にする（本作の顔）
- 実名そのものは使わない。実在馬の戦績・逸話をそのまま再現しない
- 下表の「元ネタ」列は**社内資料のみ**。ゲームのデータ・画面には出さない（データには持たせない）
- 発売前に権利の確認を行う（J-PlatPat での商標調査と、弁理士の確認。09 リリース前チェック）

### 大祖（系譜に何度も出てくる祖先）と共鳴効果
ダビスタの「インブリード効果」にあたる。祖ごとに共鳴したときの効果が決まっている。悪い効果を持つ祖もいる。

| 大祖 | 元ネタ（社内用） | 共鳴効果（暫定） | 主に出てくる系譜 |
|---|---|---|---|
| スイレンワンデー | サンデーサイレンス | 流速・炉出力 | フカキナガレ（父）・ハッパナキ（父）・コガネザイク（祖父）・キンノササブネ（祖父）・始まりの親木（水鏡）。多くの系譜にいるので、重ねると濃すぎる共鳴になりやすい |
| キタノマイハ | ノーザンダンサー | 頑丈・最大耐久 | ドングリボウシ・メイモンイチョウ（母方）・始まりの親木（銀扇） |
| カワノヤマシ | ミスタープロスペクター | 流速・加速 | シマノハスオウ（父）・カエデノウミガミ（祖父） |
| ハノワ | ヘイロー | 加速・短距離適性（早熟寄り） | スイレンワンデー（父）・ハナビラハヤテ（母方） |
| ムハイノコケ | ネアルコ | 安定・浮力 | キタノマイハ（祖父）・マツリクロハ（母方） |
| アラナミノハ | ナスルーラ | 流速が上がるが、**判断がぶれる**（気が荒い） | ハナビラハヤテ（祖父）・マツリクロハ（父方）・始まりの親木（紅炎） |
| マツオウ | （オリジナル） | 全能力が少し・寿命やや長め（誕生時） | まつおうじ葉しょう（祖父）・ササノカゲキオウ（母方） |

→ 名木どうし・始まりの親木との接ぎ木で自然に共鳴が起き、同じ大祖を重ねすぎると濃すぎる共鳴になる。スイレンワンデーは「強いが濃くなりやすい」祖の代表。

- 【Q-36】始まりの親木は系譜（大祖）を持つ（05 §6.1）。始まりの親木の系譜表では、一番上に大祖が並ぶ。上表の「始まりの親木（水鏡 / 銀扇 / 紅炎）」はその系譜に出てくる大祖
- 【Q-36】大祖「アバレナス」は「アラナミノハ」に改名した（Q-26: 元の名前の音を残さない）
- 大祖の id は `daiso-` ＋ 読み（例: `daiso-kitanomaiha`）。葉統の id は `line-` ＋ 読み（例: 紅炎＝`line-kouen`、銀扇＝`line-ginsen`、水鏡＝`line-mikagami`）

### 名木（12本）
評価（A〜C）は名木を選ぶときの目安。数値ではなく語り手のひとことで伝える（例:「実績は申し分ないけど、気が荒い子が出やすいよ」）。
- 体質: 子の疲労・故障のしにくさ / 気性: 子の判断のぶれ / 実績: 名葉の記憶の強さ / 底力: 子の炉と最終区間の強さ / 安定: 子の能力のばらつきの小ささ

| 名木 | 元ネタ（社内用） | 葉統 | 種類 | 得意 | 成長 | 体質 | 気性 | 実績 | 底力 | 安定 | 解放条件 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| カエデノウミガミ | ロードカナロア | 紅炎 | モミジ | 炉出力・短距離 | 持続 | B | A | A | A | A | 最初から |
| ハッパナキ | ハーツクライ | 銀扇 | イチョウ | 頑丈・長距離 | 晩成 | B | A | A | A | B | 最初から |
| シマノハスオウ | キングカメハメハ | 水鏡 | ハス | 浮力・激流 | 普通 | B | A | A | B | A | 最初から |
| ハナビラハヤテ | サクラバクシンオー | 花筏 | サクラ | 加速・短距離 | 早熟 | B | B | A | B | A | 地方大会で1勝 |
| ドングリボウシ | オグリキャップ | 団栗 | ドングリ | 接触・頑丈 | 普通 | A | B | A | A | B | 地方大会で1勝 |
| キンノササブネ | ゴールドシップ | 笹舟 | ササ | 判断・持続 | 普通 | A | C | A | A | C | Village Mountain City Cup に出走 |
| コガネザイク | オルフェーヴル | 紅炎 | モミジ | 炉出力・臨界 | 普通 | B | C | A | A | C | Village Mountain City Cup で勝利 |
| メイモンイチョウ | メジロマックイーン | 銀扇 | イチョウ | 安定・最大耐久 | 晩成 | A | A | A | B | A | Village Mountain City Cup で勝利 |
| マツリクロハ | キタサンブラック | 黒葉 | 悪葉っぱ | 妨害・持続 | 持続 | A | B | A | A | B | Mountain Shape Championship に出走 |
| フカキナガレ | ディープインパクト | 水鏡 | ハス | 流速・浮力（万能） | 持続 | B | B | A | A | A | Mountain Shape Championship で勝利 |
| ササノカゲキオウ | テイエムオペラオー | 笹舟 | ササ | 判断・頑丈 | 晩成 | A | A | A | B | A | Moon Mountain Masters で勝利 |
| まつおうじ葉しょう | （オリジナル） | 松風 | 松葉 | 全体 | 持続 | A | A | A | A | A | MOST HIGHER RIVER で勝利 |

- キンノササブネ・コガネザイクは「強いが気性 C・安定 C」。当たれば大物、外れも多い。濃すぎる共鳴との駆け引きの材料にする
- 葉しょうの祖父マツオウは、ササノカゲキオウの母方にもいる。葉しょうを解放する前でも松風の血を少し入れられる

### 野生の葉っぱ（セリ）
- 季節ごとに2〜3体と出会う。系譜は名木（**まだ解放していない名木を含む**）とその子孫から生成する
- 野生だけの珍しい葉統の血（黒葉・松風など）を持つ個体がまれに出る。解放前の名木の血を先に手に入れられるのが、野生を迎える価値
- 野生の葉っぱの能力・伸びしろは、出会った川（大会の格）に応じた強さ帯で決める

### 隠し配合（7組）
4代内に組がそろうと成立する。濃すぎる共鳴では無効。

| 名前（仮） | 組 | 効果（暫定） |
|---|---|---|
| 紅葉狩り | カエデノウミガミ ＋ ハナビラハヤテ | 炉出力 +3（【Q-36】伸びしろは主能力6つだけのため変更）。葉脈が紅白になる |
| 火と水 | コガネザイク ＋ フカキナガレ | 炉の予算の土台 +0.3秒 |
| どんぶらこ | ドングリボウシ ＋ キンノササブネ | 激流適性 +10 |
| 月夜の笹舟 | ササノカゲキオウ ＋ シマノハスオウ | 判断の伸びしろ +5 |
| 黒い花筏 | マツリクロハ ＋ ハナビラハヤテ | 突然変異「黒葉」が出やすい |
| 山の古木 | メイモンイチョウ ＋ ハッパナキ | 最大耐久 +5 |
| 松に月 | まつおうじ葉しょう ＋ ササノカゲキオウ | 全能力の伸びしろ +2 |

## 大会・値段（叩き台）【Q-33〜Q-35】（2026-10-09）

> 02 §2.1 の年間日程の大一番と、格ごとの賞金・値段の案。すべて暫定。

| 大一番 | 週 | 距離（暫定） | 川の個性（04 §5.2 の流れの地図） | 1着賞金 |
|---|---|---|---|---|
| Village Mountain City Cup | 春1 | 1,600m | 流心が左右に大きく動く、岩少なめ | 2,000コイシ |
| 芽吹きの杯 | 春2 | 1,600m | 小回り。カーブが多く流心が外へ寄る | 5,000コイシ |
| 若葉ダービー | 春3 | 2,000m | 中盤に岩場、最終直線が長い勝負所 | 8,000コイシ |
| 梅雨のグランプリ | 夏1 | 2,200m | 増水しやすい。渦と岩の裏のよどみが多い | 8,000コイシ |
| Mountain Shape Championship | 秋1 | 1,200m | 短い急流。流心が速く荒い | 6,000コイシ |
| 紅葉の杯 | 秋2 | 2,400m | 長い川。予算の配分が勝負 | 6,000コイシ |
| Moon Mountain Masters | 秋3 | 2,000m | 夜の川。分岐が多い | 8,000コイシ |
| MOST HIGHER RIVER | 冬1 | 2,400m | 最上川がモデル。三難所・最上峡・白糸の滝（下の「川」）。90〜110秒（04 §1） | 15,000コイシ |

- 地方・新葉戦の1着賞金: 300〜800コイシ。重賞: 1,500〜3,000コイシ。2〜3着は1着の 40% / 25%
- 名木の借り賃: 最初から解放の名木 500〜1,000 / G1 級 3,000〜8,000 / まつおうじ葉しょう 20,000コイシ
- 野生の葉っぱ: 300〜5,000コイシ（系譜と出会った川の格で変わる）

## 川（コース）【Q-37・Q-38】（2026-10-09）

> 中央競馬の競馬場をもじった川と、最上川がモデルの MOST HIGHER RIVER。名前は Q-26 の方針（音を残さず意味で連想）。元の競馬場の列は**社内資料のみ**。数値・名前は叩き台。

### 競馬場の特徴 → 川のつくり（04 §5.2 の流れの地図）
| 競馬場の特徴 | 川での表し方 |
|---|---|
| 右回り・左回り | カーブで流心が寄る側（外側が速い） |
| 直線の長さ | 最終区間の勝負所（Prime）の長さ。炉の予算の使いどころが変わる |
| 坂 | 段差・小さな滝・ゴール前の急流 |
| 小回り・大回り | カーブの多さ。横移動の速さと判断が効く |
| 芝・ダート | 澄んだ川・**濁り川**（`mud` タグ。流れが重く浮力が効く）。MVP は澄んだ川のみ |
| 洋芝 | 冷たく澄んだ北の川（水が重く浮力が効く） |

### 実在の川の形をなぞる（Q-39）
| 川（ゲーム内） | 形をなぞる実在の川（区間） |
|---|---|
| 大都川 | 多摩川（府中〜二子玉川あたり） |
| 峠下川 | 江戸川（市川〜松戸あたり） |
| 古都川 | 宇治川〜三川合流（淀あたり） |
| 港丘川 | 武庫川（宝塚〜仁川あたり） |
| 中つ都川 | 境川（豊明あたり） |
| MOST HIGHER RIVER | 最上川（碁点・隼・三ヶ瀬〜最上峡） |

- 地図データ・地図画像は使わない（Google マップ等の地図や航空写真をなぞるのは利用規約で禁止）。川のおおまかな特徴（どちらへ大きく曲がるか、中州・合流・峡谷の位置）を手で10〜20点ほどに描き、コースデータの `path`（中心線の点列。m）にする。曲線はなめらかにつなぐ
- 急な曲がりはなめらかにし、競馬場の特徴（長い直線・坂）に合わせて直線を伸ばすなどデフォルメする。形の手直しは、地図を見た人が「ここはもっと右に曲がる」と口頭で伝えて点を直す
- 元の川の名前は画面に出さない

### 川の一覧
| 川（案） | 元の競馬場（社内用） | 個性 | 開く大一番 | MVP |
|---|---|---|---|---|
| 大都川（おおみやこがわ） | 東京 | 左回り。とても長い最終直線。ゆるい坂 | 若葉ダービー・Moon Mountain Masters | ○ |
| 峠下川（とうげしたがわ） | 中山 | 右回りの小回り。ゴール前に急な落ち込み | 芽吹きの杯・Mountain Shape Championship | ○ |
| 古都川（ことがわ） | 京都 | 中盤に上って下る段差（坂）。平らな直線 | 紅葉の杯 | ○ |
| 港丘川（みなとおかがわ） | 阪神 | 外回りの長い直線と、ゴール前の急坂 | 梅雨のグランプリ | ○ |
| 中つ都川（なかつみやこがわ） | 中京 | 左回り。直線の入口に坂 | Village Mountain City Cup | ○ |
| 越の長瀬（こしのながせ） | 新潟 | 日本一長い直線。曲がらない「まっすぐの川」もある | 夏の地方大会 | MVP 後 |
| 北野川（きたのがわ） | 札幌 | 平坦で小回り。冷たく澄んだ水 | 夏の地方大会 | MVP 後 |
| 潮見川（しおみがわ） | 函館 | 河口の川。潮の満ち引きで水量が変わる | 夏の地方大会 | MVP 後 |
| 福峰川（ふくみねがわ） | 福島 | 小回りで起伏が多い | 春・秋の地方大会 | MVP 後 |
| 西港川（にしみなとがわ） | 小倉 | 平坦で小回り。冬にも開かれる | 冬の地方大会 | MVP 後 |

- MVP は大一番を開く5本＋MOST HIGHER RIVER の6本（CLAUDE.md §2「大量コースを先行しない」）。地方大会・新葉戦は MVP の5本を短い距離で使い回す
- 同じ川でも距離（1,200〜2,400m）でスタート位置を変え、別のコースとして使う

### MOST HIGHER RIVER（最上川がモデル）【Q-38】
年の終わりの最高のレース（有馬記念にあたる）。日本三大急流の一つ、最上川の舟下りの道すじをなぞる。

| 区間（暫定） | モデル | 川のつくり |
|---|---|---|
| 序盤 | 穏やかな本流 | 広く緩い流れ。位置取りの読み合い |
| 第1の難所「碁石瀬」 | 碁点 | 碁石のような岩が点々と並ぶ瀬。岩の間の速い筋をどう通るか |
| 第2の難所「はやぶさ瀬」 | 隼 | 速く荒い流心。浮力・安定が低いと姿勢を崩す |
| 峡谷 | 最上峡 | 両岸が迫る narrow。接触が増える。脇に白糸の滝（見せ場・演出） |
| 第3の難所「三つ瀬」 | 三ヶ瀬 | 3つに分かれる分岐。合流後が最終区間 |
| 最終区間 | 河口へ向かう長い流れ | 勝負所（Prime）。炉の予算の使い切りどころ |

- 難所の名前は実在の地名をそのまま使わず、意味で連想させる（Q-26）。「最上川」の名前そのものは画面に出さず、MOST HIGHER RIVER と呼ぶ
- 葉しょうの記録 01:42.186（約102秒）は、このコースの記録（04 §1 の最高峰 90〜110秒）


# 12. コンテンツ追加テンプレート

## Character Species

```yaml
id: maple
name: モミジ
archetype: speed
visual: character/maple/default
base:
  flowSpeed: [55, 75]
  acceleration: [65, 85]
  buoyancy: [35, 55]
  stability: [30, 55]
  toughness: [30, 55]
  judgement: [45, 70]
furnace:
  output: [70, 90]
  criticalDuration: [35, 60]
traits:
  weighted:
    - rapid_lover
    - late_boost
```

## Training

```yaml
id: sun_training
name: 日向ならし
fatigue: 8
durabilityRisk: 1
growth:
  flowSpeed: 1.0
  furnaceOutput: 0.6
weather:
  sunny: 1.3
  rainy: 0.5
bodyAccumulation:
  dryness: 10
```

## Tournament

```yaml
id: village_mountain_cup
name: Village Mountain City Cup
courseId: stream_002
grade: 2
distance: 1200
danger: 1
entryRules: []
rewards: {}
```

## Trait

```yaml
id: rapid_lover
name: 激流好き
description: 激流区間で流速が上がるが、穏やかな区間では少し落ち着かない。
effects: []
```

## Narrator【v1.2】

```yaml
id: narrator-careful
name: （未定）
style: 慎重な世話焼き
training:
  multiplier: 0.9          # 調教の伸び（不得意）
  rest_recovery: 1.3       # 休養の回復（得意）
fatigueMultiplier: 1.0
lifespanLossMultiplier: 0.7  # 寿命が縮みにくい（得意）
visual: narrator/careful/default
comments: comments/careful   # 段階ごとの文面。段階の対応は全語り手共通
```

## Starter Tree【v1.2】

```yaml
id: starter-tree-sturdy
name: （未定）
speciesId: ginkgo
description: 丈夫な系統
base:
  toughness: [50, 70]
affinityBias: {}
growthTypeWeights:
  Lasting: 2
  Normal: 1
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
witheredDays:
  Early: [8, 12]
  Normal: [12, 16]
  Late: [12, 20]
  Lasting: [16, 24]
lifespanLoss:
  overflow: [1, 3]
  majorInjury: 4
  highFatigue: 1
  autumnMinDays: 4
  minRemainingDays: 4
```

数値はすべて暫定。

実際のフォーマットはScriptableObjectまたはインポート形式に合わせて決定する。

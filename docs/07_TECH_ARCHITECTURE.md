# 07. 技術アーキテクチャ

> **v1.1 改訂（2026-10-02 仕様レビュー）** Unityバージョンの具体化、Assembly Definition の依存関係、乱数・バランス設定の配置、iOSビルド環境を追記。追記箇所には【v1.1】を付ける。

## 1. 基準エンジン

**Unity 6.3 LTS**

【v1.1】エディタは `6000.3.x`（6.3 LTS の最新パッチ）を使用し、`ProjectSettings/ProjectVersion.txt` で固定する。
6.4 等の非LTSでプロジェクトを開かない（アップグレードは別タスクとして判断する）。

レンダリング:
**URP**

入力:
**Unity Input System**

アセット:
正式運用では **Addressables** 採用候補。
MVP初期は直接Prefab参照でもよいが、Resourcesフォルダ乱用禁止。

## 2. DCC

**Blender 5.2 LTS** を基準。

## 3. Unity Scenes

```text
Boot
Title
Home
Training
RaceCalendar
Race
ParentTree
WorldMap
Album
```

ただし各UIを完全にScene分割するかはプロトタイプ後決定。
Raceは独立Scene必須。

## 4. Assembly Definitions

```text
NagaRace.Domain
NagaRace.Application
NagaRace.Infrastructure
NagaRace.Presentation
NagaRace.Tests
```

Domain -> Unity Presentationへの依存禁止。

【v1.1】参照関係（矢印 = 参照する側 → される側）:

```text
NagaRace.Presentation   → Application, Domain
NagaRace.Infrastructure → Application, Domain
NagaRace.Application    → Domain
NagaRace.Domain         → （なし）  ※ asmdef の noEngineReferences = true で UnityEngine 参照を禁止
NagaRace.Tests.EditMode → Domain, Application, Infrastructure
NagaRace.Tests.PlayMode → 全て（M2以降）
```

- テストは EditMode / PlayMode で asmdef を分ける（旧記載の `NagaRace.Tests` 1本を置換）
- Application が必要とする外部I/O（保存・時刻・設定読込）は Application 側にインターフェースを置き、Infrastructure が実装する

## 5. Domain

主要クラス候補:

```text
CharacterId
CharacterState
CharacterDefinition
CharacterStats
FurnaceStats
Condition
Fatigue
Durability
Trait
Affinity
GrowthProfile
RaceCourse
FlowSegment
RaceEntrant
RaceState
RaceSimulator
RaceEvent
TrainingDefinition
TrainingResolver
ParentTree
Lineage
GeneFactor
GraftingResolver
```

【Q-6〜Q-36】追加の候補（2026-10-09）:

```text
// レース（04）
RacerState            // Tick ごとの状態（04 §16）
RaceConditions        // weather / waterLevel / roughnessMod（04 §2.1）
FlowProfile           // 【Q-17】流れの地図（流心・岸・渦）
Obstacle              // 【Q-17】岩・よどみ・脇の速い筋
FurnaceZone           // 【Q-15】Prime / Normal / Poor
FurnaceBudget         // 【Q-15】炉の予算・overrunSeconds・riskZoneSeconds
Preheat               // 【Q-15】予熱の止め位置 → 予算・熱いまま
// 個体・寿命・語り手
Lifespan              // 【v1.2】フェーズ日数・寿命の縮み
Narrator              // 【v1.2/Q-6】語り手（担当は個体ごと）
Potential             // 【Q-22】伸びしろ
// 接ぎ木・系譜
Pedigree              // 【Q-21】4代の系譜（A側・B側）
InheritanceTheory     // 【Q-21】配合理論の種類
TheoryResolver        // 【Q-21】配合理論の成立判定
FamousTree            // 【Q-19】名木
WildLeafEncounter     // 【Q-19】野生の葉っぱとの出会い
Seedling              // 【Q-23】苗（現役1体＋苗1つ）
// 週の予定
WeekPlan              // 【Q-27】4日分の予定と止まる条件
WeatherForecast       // 【Q-27】予報（世界Seed＋日付）
WeekendRiver          // 【Q-27/Q-36】直前4日の雨 → waterLevel
WeeklyEvent           // 【Q-28】出来事
// お金・格付け
Wallet                // 【Q-34】コイシ
PrizeGrade            // 【Q-33】獲得賞金による格付け
```

## 6. Application

UseCase:
- StartNewGame（【v1.2】プレイヤー名 → 語り手 → 始まりの親木 → 芽吹きの1体 → 名前）
- ExecuteTraining（【Q-27】週の予定の1日分の実行として PlanWeek / ExecuteWeekDay から呼ぶ）
- 【Q-27】PlanWeek（予報・週末の川の見込みを出し、4日分の予定を組む）
- 【Q-27】ExecuteWeekDay（1日進める。予報の外れ・怪我・出来事・寿命や伸びしろの段階変化で止まる）
- 【Q-27】ReplanWeek（止まったところから組み替える）
- 【Q-28】ResolveWeeklyEvent（出来事の選択肢を解決し、個体の記録に残す）
- EnterRace（AI作戦・おまかせ炉の設定を含む）
- 【Q-15】SetPreheat（スタート前の予熱の止め位置）
- StartRace
- ActivateFurnace
- StopFurnace
- 【Q-31】PullOut（引き上げ・棄権）
- ResolveRace（賞金をコイシと獲得賞金へ。寿命の縮みは RaceAftermath）
- 【v1.2】ChooseWitheredOrRetire（紅葉期の最終日の「引退する / まだ走らせる」）
- RetireCharacter
- ExecuteGrafting（【Q-19】相手は自分の親木・始まりの親木・名木）
- 【Q-19/Q-34】RentFamousTree（名木の借り賃をコイシで払う）
- 【Q-19/Q-23】AdoptWildLeaf（野生の葉っぱを迎える。コイシ）
- 【Q-23】PlantSeedling（苗を植える。担当の語り手もここで決める）
- 【Q-23】PromoteSeedling（現役が終わったとき苗を現役にする）
- 【Q-34】SpendKoishi（親木園の手入れ・ホームの飾り・育成の道具）
- SaveGame
- LoadGame

## 7. Presentation

Race:
- RacePresenter
- RacerView
- RaceCamera
- RaceHud
- FurnaceHud（【Q-15】予算＝葉脈の光のゲージ・勝負所の表示）
- PreheatView（【Q-15】スタート前の予熱ゲージ）
- PullOutButton（【Q-31】長押し1秒の引き上げ）
- NarratorCommentView（語り手・実況のひとこと）
- VfxController
- AudioController

Domain RaceEventをViewへ変換する。

## 8. ScriptableObject

定義データ:
- SpeciesDefinition
- TraitDefinition
- TrainingDefinition
- CourseDefinition
- TournamentDefinition（【Q-33】格・賞金を含む）
- BalanceConfig
- 【v1.2】NarratorDefinition / StarterTreeDefinition（08 §2.1・§2.2）
- 【Q-19】FamousTreeDefinition（名木）
- 【Q-25】LeafLineDefinition（葉統・合流先）/ HiddenPairDefinition（隠し配合）
- 【Q-28】WeeklyEventDefinition（出来事の文面と選択肢）
- 【Q-34】ShopItemDefinition（育成の道具・飾り・手入れ）

可変状態をScriptableObjectへ保存しない。
※ M1〜M7 はいずれも JSON で持つ（§10.1）。上の名前は定義データの種類を指す。

## 9. セーブ

MVP:
ローカルJSON。

必須:
- schemaVersion
- checksum or validation
- backup slot

保存契機:
- 育成後
- レース後
- 接ぎ木後
- 引退後
- 設定変更後
- 【Q-27】週の予定の1日実行後・予定を組んだ／組み替えた後
- 【Q-28】出来事の選択後
- 【Q-23】苗を植えた後・苗が現役になった後
- 【Q-34】コイシを使った後

レース途中の強制終了:
MVPではレース開始時点を保存し、再開時は再レースまたはSeed復元。
【Q-36】再レースは行わない。再開時は、同じ Seed＋記録済みの入力（予熱・炉・引き上げ等。入力は都度保存する）でレースを最後まで再シミュレーションして結果を確定する（やり直し不可）。ロストや寿命の縮みをやり直しで避けられないようにするため（Q-7・Q-30）。

## 10. 乱数

`IRandomProvider`

本番:
Seeded PRNG。

テスト:
FixedRandomProvider。

UnityEngine.RandomをDomainから直接呼ばない。

【v1.1】`IRandomProvider` と Seeded PRNG 実装（PCG32 等）は **Domain に置く**（純粋な計算であり、レース再現性の中核のため）。
CLAUDE.md の Infrastructure 欄にある RandomProvider は、Seed の発行元（新規レースのSeed生成など）を指すものと読み替える。
`System.Random` は .NET 実装差があるため使用しない。サブストリーム派生は 04 §1.2。

### 10.1 バランス設定・定義データ【v1.1】

- 正本: `Assets/NagaRace/Config/*.json`（バランス値。M0 で `config/` から移動し一本化）。TextAsset として参照（Resources は使わない）
- 読込: Infrastructure で JSON → Domain の POCO（`BalanceConfig` 等）へ変換して渡す。Domain は JSON ライブラリに依存しない
- JSON ライブラリ: `com.unity.nuget.newtonsoft-json`（JsonUtility はネスト配列・Dictionary を扱えないため）
- EditMode テストも同じ JSON を読み、テスト専用の数値をコードに直書きしない（境界テスト用の上書きは可）
- コース・系統などの定義データも M1〜M7 は JSON で持つ。ScriptableObject 化（Inspector編集）はデザイナー運用が必要になる M8 で再判断する

## 11. Performance

目標:
- 8体レース
- 60fpsを理想
- 重い端末では30fps選択肢
- GC AllocをレースTickで極力出さない

ProfilerをPhase 1から使用。

## 12. Input

Action Map候補:

### UI
- Navigate
- Submit
- Cancel
- Point
- Click

### Race
- PreheatStop（【Q-15】スタート前に1回押して予熱を止める）
- FurnaceActivate
- FurnaceRelease
- PullOutHold（【Q-31】長押し1秒で引き上げ）
- Skill（手動のスキル入力は M9 以降に検討。04 §15）

【Q-15】旧 ChargeTap / ChargeSwipe（葉力チャンス）は葉力の廃止に伴い削除した。

スマホTouchとGamepadを同じActionへ束ねる。

## 13. カメラ

Cinemachine系利用は候補。
ただしMVPは簡易追従でよい。

カメラ:
- Player follow
- Wide pack view
- Event cut
- Finish

演出過多で順位が見えない問題に注意。

## 14. Addressables

商品化フェーズで:
- Character visuals
- Course visuals
- Seasonal assets
- Event assets

をグループ化。

ゲームロジック定義はバージョン整合性に注意。

## 15. Backend

Phase 1〜2:
なし。

Phase 3:
抽象インターフェースを通して追加。

必要機能:
- Auth
- Cloud Save
- Async PvP snapshot
- Ranking
- Season
- Remote Config
- Telemetry

製品選定は実装時に再評価。

## 16. Switch

MVPの時点でSwitch SDK依存コードを入れない。

Input System / UI / Safe Area / aspect / performance設計をクロスプラットフォームに保つ。

商品性確認後、任天堂開発環境を取得して移植工程を切り出す。

## 17. ビルド環境【v1.1】

- iOS ビルドには macOS + Xcode が必要。現在の開発環境は Windows のため、iOS 実機検証の手段（Mac 端末 または Unity Build Automation 等のクラウドビルド）を M9 までに用意する
- Android は Windows で完結する

# ながレース — 統合要件定義・開発仕様書

# 01. プロダクト要件定義

## 1. タイトル
**ながレース / NAGARE RACE**

## 2. ジャンル
育成レースシミュレーション / カジュアル観戦レース / コレクション

## 3. 対象プラットフォーム

### 第1段階
- Windows PC（開発・検証）
- iOS
- Android

### 第2段階
- Nintendo Switch
- PCストア展開

Switch固有開発は、MVPで商品性を確認してから着手する。

## 4. 画面方向
**横画面 / 16:9基準**

理由:
- 8体レースの横方向の流れを見せやすい
- 川・背景・順位表示との相性がよい
- 将来のSwitch展開とUI資産を共有しやすい

スマホのノッチ・セーフエリア対応を行う。

## 5. 想定プレイ時間

### 短時間
5〜10分:
- ならし
- 1〜3レース
- キャラ確認

### 中時間
20〜40分:
- 大会ローテーション
- 育成
- 接ぎ木
- 複数レース

### 長期
数週間〜数か月:
- 葉統作り
- MOST HIGHER RIVER制覇
- 葉しょう記録更新
- 図鑑・殿堂

## 6. ターゲット体験

「かわいい」「癒やされる」で入って、
「この個体を勝たせたい」で育て、
「ここで葉脈炉を使うか」で熱くなり、
「ロストしたけど忘れられない」で物語が残る。

## 7. コアループ

```text
ホーム
 ↓
天候・状態確認
 ↓
ならし / 休養 / 接ぎ木
 ↓
大会選択
 ↓
出走判断
 ↓
自動レース
 ↓
葉力蓄積
 ↓
葉脈炉判断
 ↓
結果 / ダメージ / 成長
 ↓
引退 or 続投
 ↓
次世代へ
```

## 8. 非目標

MVPでは以下を目標にしない。

- 本格操作レース
- オープンワールド
- MMORPG
- リアルタイム8人通信対戦
- リアル流体シミュレータ
- 写実的な葉っぱ生態シミュレーション
- 高難度アクションゲーム

## 9. 成功条件

### コアループ成功
テスターが、
- 自分の葉っぱに名前を付けたくなる
- もう1戦見たいと思う
- 育成方針を変えて試したくなる
- 葉脈炉発動を迷う
- 接ぎ木結果を楽しみにする

### ロスト成功
ロスト後の反応が
「意味不明に消された」
ではなく
「無理させた結果だけど惜しかった」
になること。

## 10. 収益化方針（商品化フェーズ）

Pay to Winを避ける。

候補:
- 広告削除
- 見た目スキン
- ホーム装飾
- 所持枠
- シーズンパス
- レース演出
- 記念フォトフレーム
- 追加ストーリー / コースパック

MVPでは課金機能を実装しない。


---

# 02. ゲームデザイン詳細

## 1. 世界観

葉っぱ、花びら、木の実など「流れるもの」たちが、自分の流れを求めて各地の川を走る世界。

レースは危険な殺し合いではなく、文化・スポーツ・憧れ。

最高峰:
**MOST HIGHER RIVER**

伝説のレーサー:
**まつおうじ葉しょう**

記録（仮）:
`01:42.186`

## 2. 大会階層

1. 地方の小規模大会
2. Village Mountain City Cup
3. Mountain Shape Championship
4. Moon Mountain Masters
5. MOST HIGHER RIVER

最高峰はゲーム開始直後からワールドマップ遠景に表示する。

## 3. キャラクター系統

### モミジ
- 瞬発
- 高速
- 葉脈炉高出力
- 耐久低め

### イチョウ
- 安定
- 耐久
- 長距離
- 扱いやすい

### ハス
- 浮力
- 渦耐性
- 深水
- 高水量

### サクラ
- 軽量
- 回避
- 狭所
- 器用

### ドングリ / 木の実
- 重量
- 接触
- 安定
- 短距離は苦手

### 悪葉っぱ
- 妨害
- 接触
- 奇襲
- 不安定

## 4. 個体能力

MVPでは以下の6主能力を採用。

| 能力 | 内容 |
|---|---|
| 流速 | 通常速度 |
| 加速 | 流れ変更・復帰時の伸び |
| 浮力 | 荒れた水面、深水への強さ |
| 安定 | 接触、波、姿勢崩れへの強さ |
| 耐久 | ダメージ耐性 |
| 判断 | AIの流路選択精度 |

葉脈炉は別ステータス。

### 葉脈炉
- 出力
- 起動
- 臨界
- 冷却
- 炉耐久

## 5. 隠し / 特性

能力値を完全公開しすぎない。

例:
- 激流好き
- 雨好き
- 風乗り
- 負けず嫌い
- 慎重
- 勝負師
- 接触嫌い
- 喧嘩葉
- 最後のひと伸び
- 逆境
- 冷却上手
- 二重葉脈

「育てたら特徴がわかってくる」余白を残す。

## 6. 成長

### フェーズ
- 若葉
- 成長
- 最盛
- 紅葉
- 枯葉

固定日数ではなくキャラごとの成長タイプで幅を持たせる。

MVPの初期値例:
- 若葉: 8〜12ターン
- 成長: 18〜30ターン
- 最盛: 20〜35ターン
- 紅葉: 12〜20ターン
- 枯葉: 以降

全て外部データで変更可能にする。

## 7. 時間進行

リアル時間待ちを基本にしない。

**1アクション = 1ゲーム内日**

アクション:
- ならし
- 休養
- 大会
- 特殊イベント

プレイヤーは好きなペースでゲーム内時間を進める。

## 8. 調子・疲労

### 調子
5段階:
- 絶好調
- 好調
- 普通
- 不調
- 絶不調

### 疲労
0〜100。

疲労増加:
- 強いならし
- レース
- 葉脈炉酷使

疲労が高いほど:
- 成長効率低下
- 判断ミス
- 故障率上昇

## 9. 耐久と傷

耐久は現在値 / 最大値。

最大耐久そのものがキャリアを通して低下するケースも設ける。

例:
大怪我:
`100/100 → 回復後 82/82`

「使い込んだエース」の歴史が数値にも残る。

## 10. 引退

プレイヤーが任意に引退できる。

メリット:
- 因子の安全な保存
- 親木への系統登録
- 殿堂
- 思い出写真

引退せず走らせ続ける:
- 記録を狙える
- ただしロストリスク増

## 11. ロスト

危険度を事前に見せる。

例:
- 安全
- 注意
- 危険
- 極危険

ロスト候補:
- 激流事故
- 葉脈炉重大破損
- 耐久0での大事故

通常の低危険レースでの即死級ロストは禁止。

## 12. 思い出アルバム

ロスト / 引退後もキャラはゲームから消えた感覚にしない。

保存:
- 写真
- 生涯成績
- 勝利
- ライバル
- 好きだったコース
- 葉脈炉最大出力
- 最終レース
- 系譜
- コメント

## 13. 悪葉っぱ

「強い妨害キャラ」ではなく、戦術型。

スキル:
- 体当たり
- 泥はね
- 渦発生
- 流路ブロック
- 葉力減衰
- どんぐり落とし

使用には:
- 葉力
- クールダウン
- 自身のバランス悪化

などの代償を付ける。

## 14. レースのドラマ

毎レースに最低1回、
「順位が動きそうな見せ場」を作る。

例:
- 分岐
- 急流
- 滝
- 渦
- 狭い岩間
- 最終直線

完全ランダム演出ではなく、コース設計に組み込む。


---

# 03. 画面・UI仕様

## 1. 画面一覧

MVP必須:

| ID | 画面 | 必須 |
|---|---|---|
| SC-01 | Boot | ○ |
| SC-02 | Title | ○ |
| SC-03 | Home | ○ |
| SC-04 | Character List | ○ |
| SC-05 | Character Detail | ○ |
| SC-06 | Training | ○ |
| SC-07 | Race Calendar | ○ |
| SC-08 | Race Entry | ○ |
| SC-09 | Race | ○ |
| SC-10 | Race Result | ○ |
| SC-11 | Parent Tree / Grafting | Phase2 |
| SC-12 | Album | Phase2 |
| SC-13 | World Map | Phase2 |
| SC-14 | Settings | ○ |
| SC-15 | Debug Balance | 開発用 |

## 2. Home

### 役割
ゲームの中心拠点。

### 表示
- 季節
- ゲーム内日付
- 天気
- 水量傾向
- 次の大会
- 育成中キャラ
- コンディション警告
- 親木園への入口
- アルバム入口

### ビジュアル
メニュー表ではなく「川辺の小さな拠点」。

葉っぱたちが:
- 眠る
- 日向ぼっこ
- 水に浮く
- 他キャラと話す

など短いIdleを行う。

## 3. Character Detail

上部:
- キャラ3D
- 名前
- 系統
- 世代
- 成長フェーズ
- 調子
- 耐久

タブ:
1. 能力
2. 適性
3. 葉脈炉
4. 特性
5. 戦績
6. 系譜
7. 思い出

### 能力
数字だけでなくS〜E程度の視認性を持たせる。
内部値は整数0〜100等でもよい。

## 4. Training

カードUI。

各カード:
- メニュー名
- 予想効果
- 疲労
- 耐久リスク
- 天候補正
- おすすめ度

例:
`激流ならし`
- 流速 +++
- 胆力 +++
- 耐久 --
- 本日: 大雨 BONUS

実行前に危険度が高い場合のみ確認ダイアログ。

## 5. Race Calendar

大会一覧:
- 日付
- グレード
- 距離
- 水量
- コース種
- 推奨適性
- 賞
- 危険度

「次へ」だけの一本道にしない。

## 6. Race Entry

出走8体を表示。

自キャラ:
- 調子
- 適性
- 耐久
- 危険度
- AI作戦

AI作戦:
- 安全
- 標準
- 攻める

MVPでは3択。

## 7. Race

### HUD
左上:
- 順位 3/8
- キャラ名

右上:
- ミニマップ
- 残距離 / セクション

下:
- 葉力ゲージ
- 葉脈炉ボタン
- 臨界カウント
- 耐久

通知:
- 流れに乗った
- 接触
- 特性発動
- 妨害
- WARNING

### 葉脈炉起動
画面中央を塞がない。
短いカメラ寄り + 葉脈発光。

### 臨界
- UI振動
- 警告音
- 色変化
- カウント

演出が強くてもキャラの位置を見失わないこと。

## 8. Result

表示:
- 順位
- タイム
- 獲得
- 能力成長
- 耐久変化
- 疲労
- 新特性
- 傷

ロスト時は通常のリザルト画面と分ける。

## 9. Lost / Retirement

ロスト演出:
- 過度に悲惨にしない
- 静かな水面
- 最後の写真
- 戦績
- 「思い出アルバムへ」

スキップ可能。

## 10. Parent Tree / Grafting

左:
親木A

右:
親木B

中央:
継承予測

表示:
- 系統
- 主因子
- 相性
- 予測幅
- 特異葉可能性（正確な確率を出さなくてもよい）

実行後:
若葉候補3体を提示。

## 11. World Map

下位大会から最高峰へ川がつながる構図。

MOST HIGHER RIVERは最初から表示するがロック。

## 12. レスポンシブ

基準:
1920x1080相当の16:9。

スマホ:
Safe Area。

Switch:
TV / 携帯モード双方で読める文字サイズ。

## 13. 参考

`art_reference/nagarace_loose_style.png`
- キャラの雰囲気

`art_reference/nagarace_screen_samples.png`
- 情報配置の参考

画面内テキストは最終実装で可読性を優先し、画像生成サンプルの文字をそのまま使用しない。


---

# 04. レースシミュレーション仕様

## 1. 基本

- 出走: 8体
- 基本時間: 45〜90秒
- 直接ステアリングなし
- 内部シミュレーションTickと描画を分離
- Seed付き疑似乱数
- 同Seed・同初期状態・同プレイヤー入力なら同結果を目指す

## 2. コース内部表現

川をNavMesh任せにせず、
**Flow Graph + Spline** で表現する。

### FlowSegment

```text
id
length
baseFlowSpeed
waterDepth
roughness
danger
width
tags[]
nextSegments[]
```

### タグ例
- calm
- rapid
- whirlpool
- narrow
- waterfall
- mud
- shortcut
- collision_heavy

## 3. 進路選択

各キャラは分岐時にスコアリング。

概念式:

```text
routeScore =
  expectedSpeed
+ suitability
+ personalityBonus
+ positionStrategy
- dangerAversion
- collisionRisk
+ randomNoise
```

### 性格
慎重:
dangerAversion 高。

勝負師:
shortcut 加点。

悪葉っぱ:
opponentDensity の高いルートを好む場合あり。

## 4. 移動速度

初期概念式:

```text
effectiveSpeed =
 baseCourseFlow
 * characterFlowRate
 * courseSuitability
 * conditionModifier
 * fatigueModifier
 * statusModifier
 + accelerationEffect
 + boostEffect
```

数値は `game_balance_defaults.json` で調整。

## 5. 追い抜き

完全物理接触だけに依存しない。

- Lane offset
- Character radius
- Overlap score
- Speed difference

を使い、見た目は物理的に接触しても内部結果は制御可能にする。

## 6. 接触

接触結果:
- 軽い減速
- 姿勢崩れ
- 流路変更
- 耐久微減

重大事故は危険Segment + 高速 + 低耐久等の条件でのみ発生。

## 7. 葉力

葉力ゲージ:
0〜100。

獲得:
- 良い流れ
- タイミング入力
- 特性
- 後方ボーナス等

MVP:
タップ連打競争にしない。

入力イベント例:
「葉力チャンス」が3〜5回発生。
短いタップ / スワイプで追加取得。

何もしなくても基礎量は溜まる。

## 8. 葉脈炉

### 起動条件
- 葉力 >= 50（仮）
- 故障していない
- クールダウン外

### 起動
葉力を初期消費し、継続中も消費。

### 効果
- 速度
- 加速
- 接触耐性
- 一部妨害耐性

### 臨界
キャラごとにSafeDuration。

例:
`Safe 3.5 sec`

SafeDurationを超えるとRiskZone。

RiskZone:
毎Tick故障リスクが増加。

概念:

```text
risk =
 baseOverrunRisk
 * overrunSeconds
 * damageModifier
 * furnaceFragility
 * fatigueModifier
```

乱数により結果:
- Safe
- MinorDamage
- FurnaceDamage
- Blow
- Critical

## 9. ブロー

### Minor
- 速度低下
- 炉停止

### Blow
- 大失速
- 耐久大幅減
- リタイア可能性

### Critical
ロスト判定候補。

ただし:
- 耐久十分
- 低危険コース

ではCriticalを極めて低くする。

## 10. 妨害

悪葉っぱAI / スキル。

### 体当たり
対象:
隣接相手。

結果:
- 相手減速
- 自分もバランス減
- 双方耐久微減

### 泥はね
- 視界 / 判断デバフ
- 数秒

### 渦
- FlowSegment上に短時間DangerZone追加

### 葉力妨害
- 相手葉力獲得率低下

PvPで妨害によるCritical Lostは発生させない。

## 11. ゴール

着順判定はSpline上の進捗値 + Finish crossing time。

同着対応:
ミリ秒順位。

## 12. Replay

MVP後半で、
- seed
- entrant snapshots
- player inputs

を保存し、簡易リプレイ可能にする。

非同期PvPの基礎になる。


---

# 05. 育成・親木・接ぎ木仕様

## 1. 育成思想

「ステータス+3」だけの古典的コマンド育成にしない。

プレイヤーは、
**今日の自然条件を見て、その葉っぱをどんな体質に仕上げるか**
を考える。

## 2. ならし

### 朝露浴
向く:
回復 / 冷却 / 浮力。

体質候補:
瑞々しい。

### 日向ならし
向く:
軽量 / 最高速 / 炉出力。

リスク:
乾燥。

### 風ならし
向く:
姿勢 / 加速 / 横流れ。

特性:
風乗り。

### 小川流し
向く:
基礎流速 / 判断 / 経験。

### 激流ならし
向く:
高速 / 胆力 / 激流適性 / 炉。

リスク:
傷 / 耐久減 / ロスト（極端な条件のみ）。

### 渦ならし
向く:
旋回 / 渦耐性。

### 石間抜け
向く:
反応 / 回避。

### ぶつかり稽古
向く:
接触 / 妨害耐性。

性格変化候補:
負けず嫌い / 喧嘩葉。

### 葉脈炉同調
向く:
葉脈炉各能力。

### 休養
疲労・調子回復。

## 3. 成長結果

1回のならしで決めるもの:

```text
baseGrowth
x growthPhase
x talent
x weatherAffinity
x condition
x fatiguePenalty
x randomRange
```

加えて:
- trait event
- body type shift
- visual change
- injury

## 4. 体質

隠れ累積値を持つ。

例:
- moisture
- dryness
- toughness
- rapidExperience
- collisionExperience
- furnaceStress

閾値で体質を獲得。

例:
`dryness >= 70 -> 乾き葉`

体質は完全な上位互換にしない。

## 5. おまかせ育成

方針:
- スピード
- 安全
- 耐久
- 葉脈炉
- 急流
- 妨害

AIが危険度上限を守って育成。

ユーザー設定:
- 安全第一
- 標準
- 攻める

## 6. 親木

各ランナーは「葉統」に属する。

引退した優秀個体の実績から「継承因子」を親木系統へ登録できる。

「葉っぱそのものが生殖する」という表現にはしない。

世界観上:
**葉っぱが残した流れ・葉脈の記憶を親木が受け取り、次の若葉へ伝える。**

## 7. 接ぎ木

親木A + 親木B。

継承候補:
- 基礎能力レンジ
- 成長型
- 適性
- 葉脈炉
- 性格傾向
- 因子

候補3体を生成。

### 生成
各能力:
- Parent A contribution
- Parent B contribution
- species bias
- mutation
- random variance

## 8. 因子

因子例:
- 高速葉脈
- 長時間臨界
- 強冷却
- 急流巧者
- 雨巧者
- 高浮力
- 強靭
- 接触巧者

1個体に主要因子2〜4程度。

全部継承しない。

## 9. 突然変異

低確率。

- 二重葉脈
- 黄金
- 黒葉
- 斑入り
- 特殊シルエット

「レア = 必ず強い」にしない。

例:
二重葉脈:
出力 +++
炉耐久 --

## 10. 引退 vs 続投

引退:
因子を安全に登録。

続投:
記録を伸ばせる。
ロストすると一部の後天因子登録チャンスを失う。

この葛藤を重要なゲーム性とする。


---

# 06. キャラクターデザイン・3D制作仕様

## 1. 最優先アート方向

参考:
`art_reference/nagarace_loose_style.png`

### キーワード
- ゆるい
- まるい
- ぷにっとした印象
- 小さい手足
- シンプルな黒目
- 葉っぱの形がそのまま個性
- かわいい70 / 熱い20 / 少し変10

### 避ける
- 戦闘アニメのような険しい顔
- 鎧
- 武器
- 過剰なディテール
- 人型すぎる体
- リアルな人間の歯
- ホラー系の悪葉っぱ

悪葉っぱも「いたずら好き」に見える範囲。

## 2. シルエット

遠目でも種類がわかる。

- モミジ: ギザギザ・横広
- イチョウ: 扇形
- ハス: 丸
- サクラ: 小さく尖る
- 悪葉っぱ: やや尖るが丸みを残す
- 葉しょう: 古い葉、傷、落ち着き

## 3. 体格

葉っぱ本体が胴体。

手足:
短く小さい。

水上:
下半分が少し水に浸かる。

陸:
ぴょこぴょこ移動。

## 4. 顔

目:
シンプルな楕円 / 丸。

口:
小さい。

眉:
必要時のみ。

表情はテクスチャ差替えまたは簡易Mesh。

## 5. 3D制作方式

### 推奨
**共通リグ + 種類別Leaf Mesh**

共通:
- Root
- Body
- FaceAnchor
- Arm_L
- Arm_R
- Leg_L
- Leg_R
- LeafTip bones

種類ごと:
- body leaf mesh
- leaf vein texture
- silhouette
- color

## 6. ポリゴン

初期目安:
- 3,000〜6,000 tris / racer
- Hero/close-up: 最大8,000程度
- LOD: 40〜60%削減版

スマホ実機プロファイルを優先し、数値固定はしない。

## 7. テクスチャ

推奨:
- Base Color
- Normal（必要な場合）
- Mask（wet / damage / vein glow等）

512〜1024基準。

8体同時表示のためAtlas化を検討。

## 8. 状態表現

Shader / Maskで:
- 濡れ
- 乾燥
- 傷
- 紅葉
- 葉脈炉発光
- 臨界
- 汚れ

メッシュを状態ごとに別制作しすぎない。

## 9. アニメーション

MVP必須:
- Idle
- Hop
- FloatIdle
- FlowNormal
- FlowFast
- TurnLean
- Hit
- Stun
- BoostStart
- BoostLoop
- BoostEnd
- OverFlow
- Win
- Lose
- Sleep

### ゆるさ
動きはカチッとさせず:
- 少し遅れて葉先がついてくる
- 着地時に柔らかくつぶれる
- 水に浮く時に上下

## 10. 外注時の納品

必須:
- `.blend`
- `.fbx`
- textures PNG/TGA
- rig
- animation clips
- material setup memo
- commercial use rights confirmation

### 三面図
正面 / 横 / 背面。

### 共通リグ準拠
外注先にSkeleton templateを渡す。

## 11. 制作フロー

```text
コンセプト
 ↓
シルエット承認
 ↓
三面図
 ↓
Blender low-poly
 ↓
UV
 ↓
Texture
 ↓
Common Rig
 ↓
Animation check
 ↓
FBX
 ↓
Unity Prefab
 ↓
Shader mask設定
 ↓
実機確認
```

## 12. 背景

主役キャラ:
オリジナル推奨。

背景:
市販アセットを改造してよい。

既製品候補:
- 岩
- 草
- 木
- 民家
- 橋
- 小物
- 山

水と川のレース部分は独自セットアップ。

## 13. 水

「流体シミュレーション」でゲームを動かさない。

見た目:
- URP shader
- flow map
- foam
- ripple
- particles

内部:
Flow Graph。

## 14. 正式モデルを作るタイミング

Phase 1は仮モデル。

「葉脈炉を含むレースが面白い」と確認できたら:
- モミジ
- イチョウ
- 悪葉っぱ

の3体のみ正式化。

その後量産する。


---

# 07. 技術アーキテクチャ

## 1. 基準エンジン

**Unity 6.3 LTS**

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

## 6. Application

UseCase:
- StartNewGame
- ExecuteTraining
- EnterRace
- StartRace
- ActivateFurnace
- StopFurnace
- ResolveRace
- RetireCharacter
- ExecuteGrafting
- SaveGame
- LoadGame

## 7. Presentation

Race:
- RacePresenter
- RacerView
- RaceCamera
- RaceHud
- FurnaceHud
- VfxController
- AudioController

Domain RaceEventをViewへ変換する。

## 8. ScriptableObject

定義データ:
- SpeciesDefinition
- TraitDefinition
- TrainingDefinition
- CourseDefinition
- TournamentDefinition
- BalanceConfig

可変状態をScriptableObjectへ保存しない。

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

レース途中の強制終了:
MVPではレース開始時点を保存し、再開時は再レースまたはSeed復元。

## 10. 乱数

`IRandomProvider`

本番:
Seeded PRNG。

テスト:
FixedRandomProvider。

UnityEngine.RandomをDomainから直接呼ばない。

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
- ChargeTap
- ChargeSwipe
- FurnaceActivate
- FurnaceRelease
- Skill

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


---

# 08. データモデル・セーブ仕様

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
    {"t": 21.42, "type": "FurnaceOn"},
    {"t": 24.51, "type": "FurnaceOff"}
  ]
}
```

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

## 8. Migration

schemaVersion更新時:
`ISaveMigration`

例:
V1 -> V2。

古いセーブが読めない変更を無処理で入れない。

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


---

# 09. MVP実装計画

## Milestone 0 — Project Bootstrap

### 作業
- Unity 6.3 LTSで3D URP Project
- Git初期化
- Assembly Definition
- Input System
- 基本Folder
- EditMode Test設定
- Debug Scene

### 完了条件
- 空Sceneが実行可能
- Test Runnerが動く
- Domain assemblyがPresentationに依存しない

---

## Milestone 1 — Race Core

### 作業
- CharacterStats
- RaceCourse
- FlowSegment
- Racer
- RaceSimulator
- Seed RNG
- 8 racer simulation
- 簡易順位

### 表示
カプセル / 色板でよい。

### 完了条件
- 8体がゴール
- Seed固定で同結果
- 能力差が長期的に順位へ影響

---

## Milestone 2 — Race View

### 作業
- Spline river
- RacerView
- カメラ
- HUD
- ミニマップ簡易
- Splash placeholder

### 完了条件
「自分のキャラがどれか」「何位か」が常に分かる。

---

## Milestone 3 — 葉力 / 葉脈炉

### 作業
- LeafPower
- Furnace state machine
- Safe
- Risk
- OverFlow
- Blow
- Player Input
- AI炉使用（NPC）

### 完了条件
- いつ発動するかで順位が変わる
- 早すぎ / 遅すぎの違いがある
- 限界まで引っ張る緊張感がある

---

## Milestone 4 — Durability / Lost

### 作業
- Durability
- Fatigue
- damage
- retirement
- lost evaluation
- album record

### 完了条件
- 危険表示あり
- 低危険レースで不条理ロストしない
- ロストキャラがアルバムに残る

---

## Milestone 5 — Training

### 作業
- Game calendar
- Weather
- Training definitions
- training resolution
- condition
- fatigue
- body trait accumulation

### 完了条件
- 10〜20ターン育成するとキャラの方向性に差が出る
- 同じコマンド連打だけが最適にならない

---

## Milestone 6 — Growth

### 作業
- Growth profile
- phases
- peak
- decline

### 完了条件
- 出走時期 / 引退時期を考える理由が生まれる

---

## Milestone 7 — Parent Tree / Grafting

### 作業
- Lineage
- ParentTree
- factors
- grafting
- 3 offspring candidates
- mutation

### 完了条件
- 親の特徴を感じる
- しかし完全コピーではない
- 「次はこの組み合わせ」と考えたくなる

---

## Milestone 8 — UI Loop

### 作業
- Home
- Character
- Training
- Calendar
- Entry
- Race
- Result
- Album

### 完了条件
新規ゲームから20ターン以上遊べる。

---

## Milestone 9 — Art Vertical Slice

正式キャラ:
- モミジ
- イチョウ
- 悪葉っぱ

正式コース:
- 小川1本

### 完了条件
ゲームの最終イメージを判断できる。

---

## Milestone 10 — Internal Alpha

### 作業
- balance
- save migration
- logs
- crash-safe
- performance
- tutorial

### 完了条件
第三者へビルドを渡して説明なしで遊べる。

---

# Claudeへの重要指示

一度に全Milestoneを実装しない。

各Milestone:
1. Plan
2. 実装
3. Tests
4. Editor確認方法
5. ユーザー確認
6. 次Milestone

の順。


---

# 10. 受入条件・テスト仕様

## A. Race Core

### A-01
Given:
同じ8キャラ、同じコース、同じSeed。

When:
プレイヤー入力なし。

Then:
同じ着順・主要イベントになる。

### A-02
高流速キャラ100回 vs 低流速キャラ100回で、
高流速側が統計的に優位になる。
ただし100%固定勝利にはしない。

## B. Furnace

### B-01
葉力不足時に始動できない。

### B-02
SafeDuration内解除でOverFlowしない。

### B-03
RiskZone滞在時間が長いほど重大故障率が上がる。

### B-04
同じ炉性能でも低耐久・高疲労の方が故障しやすい。

## C. Lost

### C-01
安全コース + 耐久80以上 + 通常走行で突然Lostしない。

### C-02
耐久低下・極危険・OverFlow等が重なる場合のみLost候補になる。

### C-03
PvPの妨害スキル単独ではLostしない。

### C-04
Lost後にCharacter Listから現役として消えるが、Albumに存在する。

## D. Training

### D-01
天候により育成結果が変化。

### D-02
疲労高状態で高負荷訓練を繰り返すと効率が落ちる。

### D-03
特定ならしの累積で体質が付く。

## E. Growth

若葉と最盛期で成長係数が異なる。

紅葉期では一部能力が緩やかに下降可能。

## F. Grafting

### F-01
子候補が親の能力レンジを一定程度反映。

### F-02
3候補が完全同一にならない。

### F-03
突然変異はSeedでテスト可能。

## G. Save

### G-01
保存 -> 再起動 -> 読込で主要状態一致。

### G-02
schemaVersion不一致時にMigration処理。

### G-03
壊れたJSONでクラッシュせずバックアップを試行。

## H. UI

### H-01
レース中、自キャラが常に識別できる。

### H-02
葉脈炉状態が0.5秒以内に判断できる。

### H-03
危険な育成 / 出走前に危険度を確認できる。

## I. Performance

Phase 1の標準テスト端末群で8体レースが許容fpsを維持する。
具体的な端末下限は実機検証後に確定し、本書へ追記する。

## J. UXテスト質問

テスターへ:
1. 自分のキャラを応援したか？
2. 次のレースを見たかったか？
3. 葉脈炉をいつ押すか迷ったか？
4. 育成結果に納得感があったか？
5. ロストが理不尽だったか？
6. 次世代を作りたいか？

5が強くYesならロスト設計を修正。


---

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

## 3. 改ざん対策

クライアント結果を全面信用しない。

将来:
- seed発行
- race input log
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
- furnace input timestamps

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

PvP公平性のため、
能力販売は慎重に扱う。

## 8. Analytics

最低限:
- tutorial completion
- training choices
- race starts
- furnace activation timing
- overflows
- retirements
- losses
- grafting
- session length

目的:
面白さ改善。
過度な課金誘導のためだけに使用しない。


---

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

実際のフォーマットはScriptableObjectまたはインポート形式に合わせて決定する。


---

# 13. 決定事項

## 決定済み

- タイトル: ながレース
- キャラは葉っぱ等の自然物
- キャラデザインはかなりゆるめ
- ダビスタ型育成の考える楽しさを参考にする
- ただし育成テーマは自然の「ならし」
- レースは基本オート
- 直接ハンドル操作なし
- レース中は葉力を貯める
- 任意タイミングで葉脈炉
- 葉脈炉は臨界までカウントダウン
- 引っ張りすぎで故障
- 完全ロストあり
- ロストはアルバムへ
- 悪葉っぱあり
- PvP妨害あり
- 妨害単独で相手完全ロストは禁止
- 親木・接ぎ木・葉統
- MOST HIGHER RIVERが最高峰
- まつおうじ葉しょうが伝説
- iOS / Android先行
- Switchは後続
- Unity + Blender
- MVPはアートよりゲーム性優先

## 調整可能

- 能力数
- 成長期間
- レース秒数
- Lost確率
- 葉力獲得速度
- 炉SafeDuration
- 接ぎ木候補数
- 大会数
- 1シーズン長

これらはコード定数ではなくデータ化する。


---

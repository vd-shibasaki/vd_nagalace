# 15. アート素材制作ガイド（キャラクター・背景・素材）

キャラクター・背景・UI・エフェクト・音の素材を、**何を・どの順で・どう作って・どうゲームに入れるか**をまとめる。
外部ツール（画像生成AI / Tripo などの画像→3D / Blender / 外注）で作る前提。

- 見た目の方針の正本: `CLAUDE.md` §6・§10、`docs/06_CHARACTER_ART_3D.md`、`art_reference/design/nagarace_design_handoff_v1/`（以下 handoff）
- 本書は上の資料と今のコードから、制作の手順と受け口をまとめたもの。新しい仕様は決めない。資料にない数値は **目安（提案）** と書く
- 資料どうしの食い違いは §9 に一覧した。決まったら 13 に記録する

---

## 1. 作る順番

### 1.1 方針

- 正式モデルは「葉脈炉を含むレースが面白い」と確かめてから作る（06 §14）。それまでは仮モデル（コードで作った形）で開発を止めない（CLAUDE.md §6）
- 大量キャラ・大量コース・高価な3Dアセットの大量導入はしない（CLAUDE.md §2）。**1体・1コースを最後まで作って入れ、スクショで確かめてから次へ**
- 川・水面・UI・演出は仮のままにしない。キャラは後で差し替えてよい（品質方針）
- 背景は一枚絵ではなくモジュール単位（handoff DESIGN_HANDOFF §7）。市販アセットの改造も可（06 §12）。主役キャラはオリジナル

### 1.2 段階

| 段階 | 作るもの | 根拠 |
|---|---|---|
| A. すぐ着手できる（コード変更なし） | 表情アトラス v2 の取り込み、UI 全身アイコンの作り直し、UI アイコン（天気・危険度・格・コイシ・傷み5段階） | handoff 03_FACE_ATLAS、06 §15 |
| B. 縦切り（M9 Art Vertical Slice） | 正式キャラ **モミジ・イチョウ・ハス・悪葉っぱ** の4体、語り手1体（2D）、葉の舟、正式コース **小川1本** 分の背景モジュール、水面・しぶき・葉脈炉の VFX | 09 M9、06 §14 |
| C. 縦切りのあと | サクラ・ササ（笹舟）→ 松葉・ドングリ、語り手の残り2体、ホーム・親木園・苗、MVP の残りの川 | 06 §14、12「川の一覧」 |
| D. MVP 後 | 地方の川、季節の差分セット、Addressables 化 | 07 §14、12 |

- ササ・松葉は、正式化までは既存種類の色違いで代用（06 §2・§14）
- 名木・大祖は種類ごとのモデルの色違い・小物で区別し、個別モデルは作らない（06 §14）
- 枯葉・傷み・寿命の段階は**別メッシュを作らず** Mask とシェーダーで表す（06 §8）

---

## 2. 素材の全体リスト

優先度: **S** = 段階 A / **A** = 段階 B（M9）/ **B** = 段階 C / **C** = MVP 後。
参考画像のパスは `art_reference/design/nagarace_design_handoff_v1/` を `HO/` と略す。

### 2.1 キャラクター（3D）

| 素材 | 個数 | 仕様 | 優先 | 今の仮実装 | 参考画像 |
|---|---|---|---|---|---|
| モミジ（アカネ） | 1 | 3,000〜6,000 tris（寄りのカット用は最大 8,000）、LOD は 40〜60% 削減版。顔なし。テクスチャ 512〜1024 | A | `CharacterRig.cs`（球の体＋`CharacterMeshes.Crown(Maple)` の冠＋球の手足） | `HO/02_CHARACTER_MODEL/akane_model_sheet.png`、`art_reference/tripo/akane/` |
| イチョウ（イチョウ助） | 1 | 同上 | A | 同上（`LeafShape.Ginkgo`） | `ichousuke_model_sheet.png`、`tripo/ichousuke/` |
| ハス（ハスまる） | 1 | 同上 | A | 同上（`LeafShape.Lotus`） | `hasumaru_model_sheet.png`、`tripo/hasumaru/` |
| 悪葉っぱ（ワルモミジ / クロガシ） | 2 | 同上。種族 `bad_leaf` に見た目2種（個体 id で選ばれる） | A（先に1体） | 同上（`LeafShape.Spiky`） | `warumomiji_model_sheet.png`、`kurogashi_model_sheet.png` |
| サクラ（サクライ） | 1 | 同上。頭の花のアクセント | B | 同上（`LeafShape.Sakura`＋`AddFlower`） | `sakurai_model_sheet.png` |
| ササ（笹舟） | 1 | 細長い舟形（06 §2） | B | なし（色違い代用） | なし（設定画を新規に起こす） |
| ドングリ | 1 | 丸く重そう・帽子（殻斗） | B | 同上（帽子は球＋軸） | `donguri_model_sheet.png` |
| 松葉（まつおうじ葉しょう） | 1 | 細い2本の針が根元でつながる形。古い葉・傷・落ち着き | B | 同上（今は `Spiky`） | `matsuouji_hashou_model_sheet.png` |
| 葉の舟 | 1（全キャラ共通） | 目安（提案）500〜1,500 tris。+Z が進行方向。中央がくぼみ、両端と左右のふちが上がる | A | `CharacterMeshes.Boat`（長さ約 2.2・幅約 1.3 のローカル寸法） | `HO/05_ENVIRONMENT_COURSE/environment_asset_modeling.png`「小舟」 |
| 共通リグ | 1 | Root / Body(LeafCenter) / LeafTip 系 / Arm_L・R / Leg_L・R / FaceAnchor | A | なし（`CharacterRig` が手続きで揺らす） | handoff DESIGN_HANDOFF §4 |
| アニメーション | 種類×共通 | 06 §9 の一覧（Idle, FloatIdle, FlowNormal, BoostStart … DryTransform, Scatter） | A は最小限（§4.6） | `CharacterRig`（振り向き・まばたき）、`RacerView`（浮き沈み・ぐらつき・回転・引き上げ）をコードで動かしている | — |

### 2.2 キャラクター（2D・テクスチャ）

| 素材 | 個数 | 仕様 | 優先 | 今の仮実装 | 参考画像 |
|---|---|---|---|---|---|
| 表情アトラス | 見た目ごとに1枚（今は8枚） | 2048×2048・透過 PNG・4×4・1マス 512。並びは §4.4 の表。ゲームでは 1024 に縮めて使う | S | `Assets/NagaRace/Art/Textures/Faces/face_<key>.png`（`Tools/make_face_atlas.py` の v1） | `HO/03_FACE_ATLAS/<key>_atlas_v2.png`（最新版） |
| 全身アイコン | 見た目ごとに1枚 | 256×256 透過 PNG、Sprite。順位表・ミニマップ・リザルト・カード | S | `Assets/NagaRace/Art/Textures/Icons/icon_<key>.png`（`Tools/make_ui_icons.py` が tripo の front.png から背景を抜いたもの） | `HO/04_UI_RACE/race_ui_design.png` の順位列 |
| 傷み5段階の顔アイコン | 自キャラ用×5段階 | レース HUD 右下。元気 / かすり傷 / 傷んでいる / ぼろぼろ / 限界 | S | HUD は全身アイコン＋段階名の文字 | 06 §8.0、03 §1 の表 |
| Mask テクスチャ | 種族ごとに1枚 | RGB = 葉の面 / 葉脈 / ふち（06 §7）。damage は5段階で切り替え | A | なし（頂点カラーで模様を描いている） | 06 §7・§8 |
| 全種族共通の模様 | 模様ごとに1枚 | 斑入り・覆輪・縞・紅葉・葉脈の光（Q-41）。Mask の上に重ねる | B | `CharacterMeshes` の頂点カラー | 05 §13 |
| 語り手（カワセミ / カエル / カワウソ） | 3体×表情数種 | 2D 立ち絵＋表情差分。ボイスなし。葉っぱの 1.5 倍程度まで（暫定）。なでる・すくい上げる手の動き | A（1体）/ B（残り） | なし | 06 §8.1、02 §15 |
| 苗 | 数段階 | 鉢に植わった小さな若葉。育ち具合の段階 | B | なし | 06 §12 |

### 2.3 背景・コース（3D モジュール）

handoff の Tripo ブリーフで「別モデルで納品」とされているもの＋今のコードにあるもの。

| 素材 | 個数（目安） | 仕様 | 優先 | 今の仮実装 | 参考画像 |
|---|---|---|---|---|---|
| 岩 大 / 中 / 小 / 平たい岩 | 各2〜3種 | 苔あり・なし。水の中に置く岩は流れの地図の岩（`flow.rocks`）の位置に置かれる | A | `NatureProps.Rock`（`RiverEnvironmentBuilder.BuildRiverRocks` / `BuildShoreAndVegetation`） | `environment_asset_modeling.png`「岩・石」、`environment_reference_board.png` ⑥ |
| 丸い広葉樹 / 針葉樹 / 茂み | 各2〜3種 | 高さ 2.6〜4.2 m（広葉樹）・3.5〜6 m（針葉樹）を 0.8〜1.6 倍で散らしている | A | `NatureProps.RoundTree` / `PineTree` / `Bush` | 同「木」 |
| 桜の木 | 2〜3種 | 高さ 2.4〜3.6 m を 0.85〜1.35 倍 | A | `RiversideProps.CherryTree` | 同「桜の木」 |
| 葦・ガマ・水草 | 各2種 | 岸の際に置く | A | `NatureProps.Reeds`、`RiversideProps.Cattails` | 同「水草・ガマ」、board ⑦ |
| 蓮の葉・ハスの花 | 葉3種＋花1 | 水面に浮かべる。葉の半径 0.35〜0.7 m | A | `RiversideProps.LilyPads` | 同「蓮の葉・ハス」 |
| 花 | 2〜3種 | 草地に散らす小物 | B | `NatureProps.Flowers` | — |
| 木橋（太鼓橋） | 1 | 川をまたぐ。今は川幅＋両岸 4.5 m ずつの長さ、高さ 6.8 m、幅 3.2 m で置いている。**長さが川ごとに変わる**ので、橋桁の中央を伸ばせる作り（中央・両端の3分割）にする（提案） | A | `RiversideProps.ArchBridge` | 同「木の橋」、board ⑤ |
| 鳥居 | 1 | 柱の間 5.2 m・高さ 5.6 m で置いている | A | `RiversideProps.Torii` | 同「鳥居」 |
| 灯籠 | 1 | 高さ約 1.9 m | A | `RiversideProps.Lantern` | 同「のぼり・灯籠」 |
| のぼり | 1（布の色はマテリアルで4色） | 高さ 4.2 m | A | `RiversideProps.Banner` | 同上 |
| 木の柵 | 1（1区間 約 8.6 m） | 岸に沿って連続で置く | A | `RiversideProps.Fence` | 同「木の柵」 |
| ゴールゲート | 1 | 川幅＋3.2 m の幅、高さ 5.2 m。**幅が川ごとに変わる**ので柱と横断幕を別パーツに（提案） | A | `RiversideProps.GoalArch`（`BuildGates`） | 同「ゴールゲート」、board ⑨ |
| スタートゲート | 1 | 今は色違いの門 | A | `RiverEnvironmentBuilder.BuildGates` の `AddGate` | — |
| 看板・チェックポイント | 1〜2 | 区間の目印 | B | なし | 同「看板・チェックポイント」、board ⑧ |
| 桟橋・船着き場 | 1〜2 | ホームとスタート地点 | B | なし | 同「桟橋・船着き場」 |
| 水車 | 1 | ホーム・里の川 | B | なし | 同「水車」 |
| 村の家 | 1〜2 | 遠景〜中景 | B | なし | 同「村の家」 |
| 崖・滝（直線 / コーナー / 滝 小・大 / 滝つぼ） | 5前後 | 滝の水そのものは Unity のシェーダーで作る。3D 側は岩と崖の形だけ | B（MOST HIGHER RIVER の白糸の滝） | なし（`waterfall` タグの区間は橋を避けるだけ） | 同「崖・滝」、board ④ |
| 地形（岸・草地・丘） | — | 今は川からの距離で高さと色を決める手続き生成。差し替えるならテクスチャ（砂利・草地）とブレンド用のシェーダー | A（色と質感の調整） | `RiverEnvironmentBuilder.BuildTerrain`、`TerrainStyle` | `environment_reference_board.png` ②③ |
| 遠景の山 | 3〜5種 | 霧の中に置く大きな塊。最高峰（MOST HIGHER RIVER の源）はひときわ高い1体 | A | `RiverEnvironmentBuilder.BuildMountains` | `HO/01_CONCEPT/game_world_style_board.png` |
| 空 | 1〜季節数 | グラデーション＋雲。天気（晴・曇・雨・大雨・風）で色を変える | A | `SkyGradient.shader`、`SceneAtmosphere` | — |
| ホームの拠点 | 1式 | 池・砂利の岸・丘・小物。遠景に MOST HIGHER RIVER（ロック中は霞） | B | `HomeScenery.cs` | `environment_reference_board.png` ① |
| 親木園 | 1式＋手入れの段階差分 | Q-24・Q-34 | B | なし | 06 §12 |
| ホームの飾り小物 | 数点 | 見た目だけ（Q-34） | C | なし | 06 §12 |

### 2.4 水・エフェクト

水そのものは Unity のシェーダーで作る（handoff Tripo ブリーフ「水」、06 §13）。

| 素材 | 仕様 | 優先 | 今の仮実装 |
|---|---|---|---|
| 水面シェーダー | 流心の白い筋と速い波紋 / よどみの泡 / 渦の回る泡 / 岩の脇の細い白波。見た目と内部の流れを一致させる（Q-17） | A | `Art/Shaders/RiverWater.shader`（uv0 = 横位置・距離、uv1 = 流速・泡、頂点カラー = 流心・渦・深さ・荒れ。テクスチャなしの手続きノイズ） |
| 泡・波紋のテクスチャ（任意） | タイル可能なグレースケール 512〜1024（目安・提案）。手続きノイズを置き換えるとき用 | B | なし |
| 滝の水 | スクロールする縦の帯＋滝つぼのしぶき | B | なし |
| 水しぶき | 粒のテクスチャ（透過 PNG、128〜256・提案）、ぶつかり・着水・急流 | A | `RaceVfxController`（`Splash.mat` = URP Particles/Unlit ＋組み込みの粒子画像） |
| 航跡 | 舟の後ろの帯 | A | `RacerView` の Wake（`SoftAdditive.shader`） |
| 葉脈炉の光 | 葉脈が光る（Mask の葉脈チャンネル）、足元の光の輪、始動時の水しぶき | A | `CharacterRig.SetLeafTint`（HDR の色でブルーム）、`RacerView` の光の輪 |
| 予熱・熱いまま | 葉脈が赤く脈打つ（Q-15） | A | 同上 |
| OVER FLOW | 葉が一瞬色あせる（Q-7）、警告の色変化 | A | 同上 |
| 故障・ダメージ | 破片が散る、煙（提案） | B | なし |
| 傷みの段階が下がった瞬間 | 葉が揺れる・破片が散る（06 §8.0） | A | 表情の切り替えのみ |
| 散る（寿命） | 風に乗って舞い上がる（06 §8.1） | B | なし |
| 桜の花びらが舞う | 環境の演出（参考画像にある） | B | なし |
| タップの葉っぱ | UI のタップ演出 | S | `TapEffectLayer`（`UiSprites.Leaf`） |

### 2.5 UI

| 素材 | 仕様 | 優先 | 今の仮実装 | 参考画像 |
|---|---|---|---|---|
| タイトルロゴ「ながレース」 | 透過 PNG。横長・縦長の2種（提案） | A | なし（文字） | `HO/04_UI_RACE/race_ui_design.png` 左上 |
| パネル・カード・ボタンの枠 | 9スライス（§4.8）。暗い半透明のガラス板が基本（03 §7） | S | `UiSprites.Rounded`（96px・角丸 30）/ `RoundedSmall`（48px・角丸 14） | 同上 |
| 円・輪・ふんわり光 | — | S | `UiSprites.Circle` / `Ring` / `SoftCircle` | — |
| 葉脈炉ボタン | 丸いボタン・炎の印・状態の帯・脈打ち・冷却の影 | A | `FurnaceHud`（`UiSprites.Flame` / `Ring`） | `race_ui_design.png` ⑥ |
| 葉脈の光（予算の残り）の5区切り | — | A | `FurnaceHud` | 同 ⑤（形のみ参考。「葉の力」は廃止） |
| 順位の大きな数字・順位バッジ | 黄色のグラデーション＋濃い縁取り。上位3は金銀銅の丸 | A | `RaceHud`（文字＋`UiGradient`） | 同 ① |
| ミニマップの印 | 勝負所（光る帯・金）・悪所（くすんだ色・灰）・流心の線・岩・渦 | A | `MinimapView` | 同 ④、06 §15 |
| 時計・速さ | — | S | `UiSprites.Clock` | 同 ③ |
| リザルトの装飾 | 月桂樹の着順（1st 金 / 2nd 銀 / 3rd 銅の葉） | A | `RaceResultView`（`UiSprites.Leaf` など） | 同 ⑧ |
| 天気5種 | 晴 / 曇 / 雨 / 大雨 / 風。4つ並べて読める大きさ | S | なし | 06 §15 |
| 週末の川の見込み | 水量 Low / Normal / High と荒れを川の絵の差で | S | なし | 06 §15 |
| 危険度4段階 | 安全 / 注意 / 危険 / 極危険 | S | 文字 | 06 §15 |
| 格のバッジ | 新葉戦 / 地方 / 重賞 / G1 / MOST HIGHER RIVER | S | 文字 | 06 §15 |
| コイシ | 川原のきれいな丸い石 | S | なし | 06 §15 |
| 育成メニュー（ならし）のアイコン | 朝露浴・日向ならし・風ならし・小川流し・激流ならし・渦ならし・石間抜け・ぶつかり稽古・葉脈炉同調・休養（05 §2） | B | 文字 | — |
| 能力のアイコン | 流速・加速・浮力・安定・頑丈・判断（12 の stats） | B | 文字 | — |
| 出来事の挿絵の枠 | 葉っぱの個性 / 自然 / 川辺の出会い（Q-28） | B | なし | 06 §15 |
| 引き上げボタン | 1秒長押し・円形ゲージ | A | `RaceHud` | 03 §7 |
| フォント | 本文は M PLUS Rounded 1c（Medium / Bold、OFL）。見出しの筆文字は Yuji Syuku（OFL。2026-11-26 追加。ライセンスは `YujiSyuku-OFL.txt`）。正式な日本語フォントは未決（09 M10） | — | `Assets/NagaRace/Art/Fonts/` | — |

### 2.6 音（一覧のみ）

`Assets/NagaRace/Audio/` は空。ボイス収録・音声の実況は MVP で行わない（CLAUDE.md §2、03 §7）。資料にあるのは「警告音」「ぴったり始動の短い効果音」まで。以下は目安（提案）。

| 種類 | 素材 |
|---|---|
| BGM | タイトル / ホーム / 育成 / 大会・出走登録 / レース（通常・最終直線）/ リザルト（勝ち・負け）/ ロスト・引退 / MOST HIGHER RIVER |
| 環境音 | 川のせせらぎ・急流・滝・雨・風・鳥 |
| SE（レース） | スタート、葉脈炉 始動・ループ・解除、ぴったり始動、OVER FLOW の警告音、接触、岩、渦、着水、故障、引き上げ、ゴール |
| SE（UI） | タップ、決定、戻る、コイシ、育成の結果（伸びた・伸びない）、傷みの段階が下がった |
| 声 | なし（語り手・実況は文字） |

---

## 3. 作り方（ツール別のワークフロー）

### 3.1 キャラクター

```text
1. 設定画（画像生成AI / イラスト）
2. シルエットの確認（§5.1 の 1〜3）
3. 顔なしの4面図（正面・左・右・背面。白背景・同一スケール）
4. Tripo などで 3D 生成
5. Blender で整える（形・ポリゴン・原点・UV・Mask・リグ・FaceAnchor・顔の曲面）
6. FBX で書き出し → Unity に取り込み → Prefab
7. ゲーム内でスクショ確認（レースの距離で8体並べる）
```

**1〜3. 設定画と4面図**

- 見た目は `HO/01_CONCEPT/latest_character_style_reference.png` と `HO/03_FACE_ATLAS` を優先（handoff README_FIRST）
- 4面図: 正面・左・右・後ろ、Tポーズ不要、自然な待機、白背景、同一スケール、影は薄く、装飾を勝手に足さない（handoff §8）
- **顔なし版で作る**（Q-40）。顔はアトラスで後から貼る
- 色は「基本の色」で生成する。生成モデルは色が焼き込まれるため（06 §7）
- 横並びの設定画から単体画像を切り出すのは `Tools/make_tripo_views.py`:
  ```
  python -I Tools/make_tripo_views.py
  ```
  出力は `art_reference/tripo/<id>/front.png / left.png / right.png / back.png / sheet_3view.png`（1024×1024・白背景・足元の高さをそろえる）。新しいキャラを足すときはスクリプト内の `SHEETS` に（出力名・元画像・キャラが写っている縦の範囲）を1行足す
- 今の `art_reference/tripo/` は**顔あり**の旧設定画から切り出したもの。正式モデル用には顔なし版を作り直す

**4. Tripo で 3D 生成**

- マルチビュー: front / left / back / right をそれぞれの枠へ。1枚だけなら front.png（`art_reference/tripo/README.md`）
- 1体につき数回生成し、シルエットがいちばん設定画に近いものを選ぶ

**5. Blender で整える**

| 作業 | 内容 |
|---|---|
| 形 | 葉っぱのシルエットが主役（CLAUDE.md §10）。過剰な葉脈の凹凸・鋭すぎる棘は削る（handoff Tripo ブリーフ NG）。横から見ても薄すぎない（§5.1 の 6） |
| ポリゴン | 3,000〜6,000 tris（寄りは最大 8,000）。LOD は 40〜60% 削減（06 §6） |
| 原点 | 足元の中心（`art_reference/tripo/README.md`）。+Z を顔の正面、+Y を上（Unity 側。§4.2） |
| 底面 | 水に浮かべても破綻しない（下半分が少し水に浸かる。06 §3） |
| UV | 重なりなし。Mask を描くため葉の面・葉脈・ふちが分かれて塗れるように |
| テクスチャ | Base Color は白黒に近い陰影・葉脈の凹凸だけ。色はマテリアルで付ける（06 §7）。Mask の RGB = 葉の面 / 葉脈 / ふち。512〜1024 |
| リグ | 共通リグ: Root / Body（LeafCenter）/ LeafTip 系 / Arm_L・Arm_R / Leg_L・Leg_R / FaceAnchor（06 §5、handoff §4）。しなりはボーン＋頂点シェーダー＋軽いスプリングで、全面物理は使わない |
| 顔の曲面 | FaceAnchor の子に、顔の位置の体の表面に沿った曲面（別オブジェクト）を作る。UV は 0〜1 で、表情アトラスの1マスがそのまま乗るように。目・口を体に彫り込まない（Tripo ブリーフ） |
| マテリアル | 体・葉・顔を別マテリアルに（§4.5）。名前は分かりやすく |
| 書き出し | FBX（Apply Transform、スケール 1、+Y 上）。`.blend` も残す |

**6〜7. Unity へ** は §4 の手順で。

### 3.2 背景モジュール

```text
1. 参考画像からモジュールを1つずつ切り出す（handoff 05_ENVIRONMENT_COURSE）
2. 単体の設定画（正面・側面・背面・上面。白背景・接地面が明確。handoff §8）
3. Tripo で 3D 生成、または市販アセットを改造（06 §12）
4. Blender で整える（大きさを §4.3 に合わせる、原点＝接地面の中心、まとめられる部品はまとめる）
5. FBX → Unity → Prefab → 置き換え（§4.7）→ スクショ確認
```

- デフォルメの比率をそろえる（絵本とゲームの中間。リアルにしない）
- 和風の装飾を全部に載せない（handoff §9）
- 色は今の仮実装と同じく頂点カラーで塗っても、テクスチャでもよい。画面全体で数が多いもの（木・岩・草）は頂点カラーかアトラス1枚にまとめると描画が軽い（今の `MeshBuilder` は 220 m ごとに1メッシュへまとめて描画回数を減らしている）
- 長さが川ごとに変わるもの（橋・ゴールゲート・柵）は、伸ばせる部品の組み合わせで作る（提案）

### 3.3 表情アトラス

- 仕様: 2048×2048・透過 PNG・4×4・1マス 512・左上から右へ 00〜15（§4.4）
- **最新版は `HO/03_FACE_ATLAS/<key>_atlas_v2.png`**。まだゲームに入っていない（ゲームに入っているのは `Tools/make_face_atlas.py` が生成した v1）
- 描き直すときの方針（03_FACE_ATLAS/README）: 記号・絵文字っぽさを弱める / 虹彩に濃淡と複数のハイライト / 眉は細く / ほっぺはぼかし / 口は小さめ / 悪葉っぱも怖くしすぎない / 03〜04 は葉脈炉の緊張感 / 09〜11 は悲惨にしすぎない
- 各マスの中で顔の中心・大きさをそろえる（まばたきで顔が動かないように）。1マスの外へはみ出さない（となりのマスが映る）
- 仮の絵を作り直すなら `python -I Tools/make_face_atlas.py`（出力は `art_reference/faces/`）。キャラごとの描き分けはスクリプト内の `STYLES`、表情の並びは `EXPRESSIONS`。**並びを変えたら `FaceExpression.cs` も合わせる**

### 3.4 UI 素材

- 解像度: 基準は 1920×1080 相当の 16:9（03 §12）。スマホは Safe Area。アイコンは 2 倍で描いて縮める（提案）
- 形式: 透過 PNG（sRGB）。Unity では Sprite（2D and UI）で読み込む
- 枠・ボタン・パネルは 9スライス: 角の丸み（今は 96px の画像で角丸 30px）を残し、中央が伸びる。枠の太さ・影を含めた余白を上下左右で同じにする
- 色を後から変えるもの（キャラ色・系統色で染めるアイコン、`UiSprites.LeafFace` のように `Image.color` で染めるもの）は**白〜グレーで描く**
- 生成画像の文字はそのまま使わない（03 §13）。文字は Unity 側のフォントで入れる
- 全身アイコンの仮を作り直すなら `python -I Tools/make_ui_icons.py`（`art_reference/tripo/<id>/front.png` の白背景を抜いて 256px にし、`Assets/NagaRace/Art/Textures/Icons/` へ。同時に `art_reference/faces/<id>_atlas.png` を `Assets/NagaRace/Art/Textures/Faces/` へコピーする点に注意 → §4.4）

---

## 4. Unity への取り込み規約

### 4.1 フォルダと命名

今あるフォルダ（`Assets/NagaRace/Art/`）に合わせる。`Models/` `Prefabs/` 以下は新設の提案。

```text
Assets/NagaRace/
  Art/
    Characters/CharacterVisuals.asset   … 見た目の一覧（今ある）
    Fonts/                              … 今ある
    Materials/                          … 今ある（共通マテリアル）
    Shaders/                            … 今ある
    Textures/Faces/face_<key>.png       … 表情アトラス（今ある）
    Textures/Icons/icon_<key>.png       … 全身アイコン（今ある）
    Models/Characters/<species>/        … 提案: chr_<species>.fbx, tex_<species>_base.png, tex_<species>_mask.png
    Models/Environment/<group>/         … 提案: env_rock_l_01.fbx, env_torii_01.fbx …
    Textures/UI/                        … 提案: ui_panel_glass.png, ui_icon_weather_rain.png …
    Textures/VFX/                       … 提案: vfx_splash.png, vfx_foam.png …
  Prefabs/                              … 今は空。提案: Characters/, Environment/, VFX/
  Audio/                                … 今は空。提案: BGM/, SE/, Ambience/
```

- `<key>` は見た目の key（`akane` `ichousuke` `hasumaru` `sakurai` `donguri` `warumomiji` `kurogashi` `matsuouji_hashou`）。`<species>` は種族 id（`maple` `ginkgo` `lotus` `sakura` `acorn` `bad_leaf`、新種族は `sasa` `pine`）
- 英小文字＋アンダースコア。接頭辞（提案）: `chr_` キャラ / `env_` 背景 / `vfx_` / `ui_` / `tex_` / `mat_`
- `Resources/` には置かない（CLAUDE.md §4）。参照は SerializeField で渡す
- 差し替えるときは**同じファイル名で上書きして .meta（GUID）を残す**。参照が切れない

### 4.2 座標・原点

- 1 unit = 1 m（レースの距離・川幅はコースデータの m がそのまま Unity の座標）
- +Y が上、+Z が前（舟・キャラの進行方向。`CharacterMeshes.Boat` は +Z が進行方向、顔の曲面は体の +Z 側）
- 原点: キャラは足元の中心、背景モジュールは接地面の中心（鳥居・ゴールゲートは2本の柱の真ん中の地面。`RiversideProps.Torii` の `ground` と同じ）

### 4.3 大きさの目安（今のコードから読み取った値）

| もの | ゲーム内の大きさ | 出どころ |
|---|---|---|
| 舟（当たり判定） | 幅 1.2 m × 長さ 2.4 m | `RacerView`（lane.racerWidthMeters × racerLengthMeters） |
| 舟（見た目） | 長さ約 2.4 m・幅約 1.4 m（自キャラは 1.3/1.1 倍で一回り大きい） | `CharacterMeshes.Boat`（2.2×1.3）× `FloatScale`（1.1 / 自キャラ 1.3） |
| キャラ | 体の高さ約 0.75 m、葉先まで含めて水面から約 1.8 m | `CharacterRig`（体の球・冠の位置）× 0.82 × 1.1 |
| 川幅 | 11〜13 m 前後（区間ごと） | `Data/Courses/*.json` の `width` |
| 木 | 2.4〜6 m 前後 | `NatureProps` / `RiversideProps.CherryTree` |
| 鳥居 | 柱の間 5.2 m・高さ 5.6 m | `RiverEnvironmentBuilder.BuildLandmarks` |
| のぼり / 灯籠 | 4.2 m / 約 1.9 m | `RiversideProps.Banner` / `Lantern` |
| 太鼓橋 | 川幅＋9 m の長さ・高さ 6.8 m・幅 3.2 m | `BuildLandmarks` |
| ゴールゲート | 川幅＋3.2 m の幅・高さ 5.2 m | `BuildGates`、`RiversideProps.GoalArch` |

- 世界は「葉っぱが主役の縮尺」で、木や鳥居に対してキャラが大きい。handoff のスケール目安（舟込みで約 1.0 m × 0.6 m）とは合っていない（§9）
- **DCC では handoff の目安どおりの大きさで作り、Unity の Prefab のスケールでゲーム内の大きさに合わせる**（提案）。舟の大きさは当たり判定に合わせる（大きすぎると並んだだけで重なって見える）

### 4.4 表情アトラスの取り込み（段階 A・コード変更なし）

| No | id | 表情 | 主な場面 |
|---|---|---|---|
| 00 | normal | ふつう | 待機・レース中 |
| 01 | blink | まばたき | ときどき |
| 02 | excited | わくわく | 出走前・上位 |
| 03 | determined | キリッ | 葉脈炉の始動中 |
| 04 | desperate | 必死 | OVER FLOW |
| 05 | surprised | びっくり | 岩・渦 |
| 06 | hurt | いたた | ダメージ |
| 07 | battered | ボロボロ | 傷みが重い |
| 08 | joy | にっこり | 1着・ゴール |
| 09 | sad | しょんぼり | 負け・引き上げ |
| 10 | cry | くやし泣き | 大敗・惜敗 |
| 11 | tired | ぐったり | 疲れ |
| 12 | sleepy | ねむい | ホームで休む |
| 13 | smug | どや | 追い抜いた |
| 14 | angry | むっ | 抜かれた・妨害 |
| 15 | love | うっとり | なでる |

手順:
1. `HO/03_FACE_ATLAS/<key>_atlas_v2.png` を `Assets/NagaRace/Art/Textures/Faces/face_<key>.png` に**上書き**（.meta は残す）
2. 読み込み設定は今のまま: Texture Type = Default、Max Size = 1024、Mip Map あり、Alpha Is Transparency、Wrap = Clamp
3. ゲームでレース・ホームを開き、16表情とまばたきをスクショで確認
4. 同時に `art_reference/faces/<key>_atlas.png` も v2 にしておく。**`Tools/make_ui_icons.py` を実行すると `art_reference/faces/` の中身で上書きされる**ため

仕組み: `CharacterRig` が顔の曲面（`CharacterMeshes.FacePatch`）に `Face.mat`（`NagaRace/FaceDecal`）を貼り、`MaterialPropertyBlock` で `_FaceTex`（アトラス）・`_Cell`（0〜15）・`_Tint` を渡す。`_Grid` は 4。

### 4.5 マテリアル・シェーダー

URP 17.3（Unity 6000.3）。今のマテリアルとの関係:

| マテリアル | シェーダー | 用途 | 正式素材での扱い |
|---|---|---|---|
| `Racer.mat` | URP Lit | キャラの体・手足（`_BaseColor` で色） | 正式キャラの体に流用できる（`_BaseMap` に Base Color、`_BaseColor` で種族色） |
| `Leaf.mat` | `NagaRace/VertexColorLit` | キャラの葉・舟（頂点カラー×`_BaseColor`） | **テクスチャを使えない**。正式の葉は Mask 対応の新シェーダーが必要（§4.6） |
| `Face.mat` | `NagaRace/FaceDecal` | 顔 | そのまま使う |
| `Bank.mat` | `NagaRace/VertexColorLit` | 地形・岩・草木・遠景 | 頂点カラーで塗った背景モデルはそのまま使える。テクスチャ付きなら URP Lit か新シェーダー |
| `Water.mat` | `NagaRace/RiverWater` | 川・池の水面 | 作り込みはこのシェーダーで |
| `Sky.mat` | `NagaRace/SkyGradient` | 空 | 同上 |
| `Glow.mat` | `NagaRace/SoftAdditive` | 航跡・葉脈炉の光の輪 | 同上 |
| `Splash.mat` | URP Particles/Unlit | 水しぶき | 粒の画像を差し替える |
| `Line.mat` / `Marker.mat` | URP Unlit | スタート・ゴールの線、自キャラの輪 | — |

- 色はレンダラーごとに `MaterialPropertyBlock` で `_BaseColor` を渡している（個体の色のずれ・突然変異・リタイアで暗くする）。正式マテリアルも `_BaseColor` を持つこと
- ブルームは閾値 1.15（`SceneAtmosphere`）。葉脈の光は HDR の色で 1.15 を超えると光る
- 新しいシェーダーは `Assets/NagaRace/Art/Shaders/` に `NagaRace/<名前>` で置く

### 4.6 キャラクターの差し替え手順（**コード変更が必要**）

今の `CharacterLook`（`CharacterVisualCatalog.cs`）が持つのは `key / speciesId / displayName / face / icon / skin / leaf / shape` だけで、**3D モデルを差す欄はまだない**。`CharacterRig.Build` がプリミティブとコードの形から組み立てている。差し替えには次の実装が要る（`CharacterRig` のコメント「正式モデルが来たら、このコンポーネントの中身だけを差し替える」）。

| 手順 | 内容 |
|---|---|
| 1. Prefab を作る | FBX を Prefab にする。子に Body / Leaf / 手足 / FaceAnchor（顔の曲面つき）。Collider は付けない（今もプリミティブの Collider を消している） |
| 2. 見た目の一覧に欄を足す（実装） | `CharacterLook` にモデル Prefab の参照（SerializeField）を足す |
| 3. `CharacterRig.Build` を分岐（実装） | Prefab があれば `_pivot` の下に生成し、`_body` / `_leaf` / `_limbs` / `_face` を Prefab の子から拾う。なければ今の仮モデル。`SetExpression` / `SetLeafTint` / `SetDimmed` / まばたき・振り向きはそのまま使える |
| 4. 葉のシェーダー（実装） | Mask（葉の面 / 葉脈 / ふち）＋ `_BaseColor`（種族色＋個体の色のずれ）＋模様＋傷み5段階＋葉脈の光＋枯葉の乾き。Q-41・06 §8 |
| 5. `CharacterVisuals.asset` に登録 | Inspector で該当の key にモデル・アトラス・アイコン・skin / leaf の色を設定 |
| 6. 大きさを合わせる | §4.3。`RacerView` が `Rig` を 0.82 倍、舟ごと 1.1（自キャラ 1.3）倍にしている |
| 7. スクショ確認 | §5.1 の基準で。8体並び・自キャラの寄り・ホーム |

- アニメーション: 今は Animator を使っていない。M9 では「待機の揺れ・浮き沈み・振り向き・ぐらつき・回転・引き上げ」は今のコードの動きを使い、ボーンのしなり（葉先が遅れてついてくる）と Win / Lose / Hit などから足すのが小さく始められる（提案）
- 舟: `RacerView.Create` が `CharacterMeshes.Boat` を直接作っている。舟の Prefab に差し替えるにはここの変更が要る
- ササ・松葉は `species.json` と `CharacterVisuals.asset` にまだない。見つからない種族は一覧の先頭（アカネ）の見た目になる（`CharacterVisualCatalog.Find`）
- 将来は `visualAddress`（12 の `character/maple/default`）で Addressables から読む案（07 §14）。MVP は直接の Prefab 参照でよい（07 §1）

#### 4.6.1 実装済みの受け口（2026-10-20）

上の手順 2〜6 は実装済み。8体＋葉の舟は Blender のスクリプトで作った正式モデル（仮の正式版）が入っている。

| もの | 場所 |
|---|---|
| モデルを作るスクリプト | `Tools/blender/make_characters.py`（共通部品 `Tools/blender/naga_common.py`） |
| 出力 | `Assets/NagaRace/Art/Models/Characters/chr_<key>.fbx`（子に `Body` と `Face`）、`chr_boat.fbx` |
| 読み込み設定 | `Assets/NagaRace/Editor/ModelImportSettings.cs`（`Art/Models/` 以下: マテリアルを取り込まない・Read/Write 可） |
| 見た目の一覧への登録 | `NagaRace/Setup/Register Character Models`（`CharacterModelSetup`）。`CharacterLook._model` / `_modelScale`、一覧の `_modelMaterial` / `_boatModel` を埋める |
| シェーダー | `Art/Shaders/CharacterSoft.shader`（`Art/Materials/Character.mat`）。頂点カラー＋ uv0 のマスク（u = 葉らしさ、v = 葉脈） |
| 組み立て | `CharacterRig.BuildModel`（モデルがなければ従来の仮モデル）、舟は `RacerView.Create` |
| 確認用のスクショ | PlayMode `CharacterLineupTests`（8体を正面・斜め・後ろ・寄りで撮る） |

```
# 全キャラ＋舟を作り直す（--preview で shots/models/ に確認用レンダリング）
"C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python Tools/blender/make_characters.py -- [key ...] [--preview]
# Unity で見た目の一覧に登録（新しい key を足したときだけ必要）
Unity -batchmode -quit -projectPath . -executeMethod NagaRace.EditorTools.CharacterModelSetup.BatchApply
```

- 形の作り方: 葉 = 中心から伸びる葉形のローブの和を、ふくらみのある板にしてふちを後ろへ反らせる。体 = 葉の中心の下の正面のふくらみ。足 = 小さな丸。これらをボクセルで1つにつなぎ（ぬいぐるみのような丸いつなぎ目）、約 9,000 tris に減らし、部品ごとの色を距離でぼかして頂点カラーで塗る。冠・花などの小物はつながずに別に作って同じメッシュにまとめる
- 顔: 体の正面に沿った曲面（UV 0〜1、正面から見て左が u = 0）。表情アトラス v2 の1マスを貼る
- 個体の色のずれ（Q-41）は葉の部分にだけ `_LeafTint` で掛ける。模様は `CharacterMeshes.PatternedModel` が頂点カラーに重ねる。葉脈炉の光は `_Glow`（葉脈のマスク）、リタイアは `_BaseColor`
- 書き出しの向き: `naga_common.export_fbx` は書き出す間だけ形を Z 軸まわりに 180° 回す（Blender の正面 -Y → Unity の +Z。Unity で確認済み）
- 大きさ: `CharacterModelSetup.DefaultModelScale`（1.5）。舟に対するキャラの大きさを参考画像に合わせた値
- Tripo や外注のモデルに差し替えるときも、同じ名前（`chr_<key>.fbx`、子に `Body` / `Face`）・同じマスク（uv0）で書き出せばコードの変更は要らない

#### 4.6.2 設定画から形と色を起こす作り方（2026-11-05 更新。今の正式版）

4.6.1 の手作りの形の代わりに、設定画（`02_CHARACTER_MODEL/<key>_model_sheet.png`）の4面図から形・色・顔を起こしている。

| 順番 | コマンド | 内容 |
|---|---|---|
| 1 | `python -I Tools/prepare_projection.py [key ...] [--debug]` | 4面を切り出し、顔を消した絵（`art_reference/projection/<key>_<view>.png`）、範囲（`_mask`）、葉脈（`_vein`）、顔の層（`<key>_front_face.png`）を作る。顔の範囲は `FACE`、顔の地ごと貼るキャラ（暗い葉っぱで顔だけ光るもの）は `SOFT_FACE` |
| 2 | `blender -b --factory-startup --python Tools/blender/make_characters_hull.py -- [key ...] [--preview] [--ortho] [--anim-preview]` | 正面と横の輪郭からボクセルで形を削り出す（高さごとの断面は左右の端へ薄くなる楕円 = 顔が平たく見えない）→ なめらかにして約 5,000 tris → 4面の絵を法線の向きで混ぜて 1024 のテクスチャに焼く（A = 葉脈）→ 顔の曲面に設定画の顔をそのまま切り抜いて表情 00 に入れる → 骨と動きを入れて `chr_<key>.fbx` に書き出す |
| 3 | `python -I Tools/make_face_expressions.py [key ...]` | 表情 01〜15 を、00 の目・口・ほっぺ（設定画のもの）を使って作る。目を開ける表情は設定画の目にまぶたを重ね、閉じ目・><・うずまき・ハートは目の位置・大きさ・色に合わせて描く。花などの飾りはどの表情にも残す。確認用 `shots/models/expr_<key>.png` |
| 4 | Unity `NagaRace.EditorTools.CharacterModelSetup.BatchApply` | モデル・テクスチャ・動き（Animator Controller）を見た目の一覧に登録 |
| 5 | PlayMode `CharacterLineupTests` | 8体の並び・寄り・動き（歩き・よろこび・いたた）のスクショ |

- 骨（`Tools/blender/rig_character.py`）: Root / Body / LeafTip / Foot_L / Foot_R / FaceAnchor。動き: Idle（ループ）・Walk（ループ。クリボーのように体を左右にゆらして短い足でトコトコ）・Happy（縮んで跳ねる）・Hurt（つぶれて震える）
- `CharacterRig.SetExpression` で「いたた・ボロボロ」なら Hurt、「にっこり」なら Happy を再生する。Walk はまだどの画面でも使っていない
- 設定画との一致の確認: `python -I Tools/compare_design.py`（輪郭の重なり IoU と並べた画像）

### 4.7 背景の差し替え手順（**コード変更が必要**）

今の背景はすべて `MeshBuilder` で頂点カラーのメッシュを組み立て、220 m ごとに1つのメッシュにまとめている。モデルを置く受け口はまだない。

| 手順 | 内容 |
|---|---|
| 1. Prefab を作る | モジュールごと。原点は接地面の中心 |
| 2. 背景の一覧を作る（実装・提案） | 鳥居・橋・岩などの Prefab を並べた定義データ（ScriptableObject）を新設する。プレイヤーの状態は持たない |
| 3. 置き場所はそのまま使う | `RiverEnvironmentBuilder.BuildLandmarks`（鳥居・灯籠・のぼり・柵・橋・蓮）、`BuildRiverRocks`（流れの地図の岩）、`BuildShoreAndVegetation`（岸の石・葦・木・茂み・花）、`BuildGates`（ゴール）の各呼び出しで、`RiversideProps.Xxx(...)` の代わりに同じ位置・向き・大きさで Prefab を置く |
| 4. 描画を軽く | 同じモデルが多いもの（木・岩・草）は GPU インスタンシングか静的バッチ（提案） |
| 5. スクショ確認 | レースのカメラで、スタート・橋・勝負所・ゴールの4か所（提案） |

- 置き場所・数・乱数は今のまま（コース id から決まる Seed。同じコースなら同じ景色）。勝敗には影響しない
- 水中の岩は流れの地図（`flow.rocks`）の位置・幅から置かれている。見た目と内部の流れを一致させるため、岩のモデルは**置かれた大きさに合わせて伸び縮みしても破綻しない形**にする
- ホームは `HomeScenery.Build`（池・地形・小物）を同じ方法で差し替える

### 4.8 UI の差し替え手順

| もの | 今 | 差し替え方 |
|---|---|---|
| 角丸・円・輪・葉・星・炎・時計 | `UiSprites` がコードで描いたスプライト（`Rounded` `RoundedSmall` `Circle` `Ring` `SoftCircle` `Leaf` `LeafFace` `Star` `Flame` `Clock`） | PNG を Sprite で読み込み、9スライスは Sprite Editor で Border を設定。`UiSprites` のプロパティが返すスプライトを差し替える（実装: SerializeField で受け取る定義データを足すなど） |
| 全身アイコン | `CharacterLook.Icon` | `icon_<key>.png` を上書き（Sprite・Single・Max 256・Mip なし。今の設定のまま） |
| 天気・危険度・格・コイシ・傷みなど | 文字 | 新しいアイコン。該当の画面（`RaceHud`・`FurnaceHud`・`MainUi` など）で Image に差す実装が要る |
| フォント | `Font`（uGUI の Text）。`AppBootstrap` / `RacePresenter` の SerializeField、`ProjectBootstrap` の `FontPath` | 正式フォントが決まったら `Art/Fonts/` に置き、参照を差し替える。ライセンス（商用・埋め込み）を確認 |

---

## 5. 品質チェックリスト

### 5.1 提出時の確認（handoff §10）

| # | 確認 | どこで見る（提案） |
|---|---|---|
| 1 | シルエットだけで誰か分かるか | 黒塗りの画像を並べる |
| 2 | 小さく表示してもかわいいか | 順位表のアイコン、ミニマップ |
| 3 | 8体並んでも見分けられるか | レースのスタート直後のスクショ |
| 4 | 表情アトラスが自然に貼れるか | 16表情をすべて表示 |
| 5 | 水に浮いた時に不自然でないか | レース中の真横・斜め前 |
| 6 | 横から見ても薄すぎないか | 真横のスクショ |
| 7 | 「ゆるい」けれど安っぽく見えないか | リザルトの寄り |
| 8 | Unity へ持ち込みやすいか | §5.2 |

追加（docs から）:
- 傷みの5段階が、8体並んだレース中のカメラ距離でひと目で分かる（06 §8.0 受け入れ条件）
- 演出が強くても自キャラの位置を見失わない（03 §7）
- 水面の流心・よどみ・渦の見た目と、内部の流れが一致している（06 §13）

### 5.2 取り込みの確認

- [ ] tris 数が目安内（キャラ 3,000〜6,000、寄り 8,000 まで）
- [ ] 原点・向き（+Y 上・+Z 前）・スケール（1 unit = 1 m）
- [ ] 顔が体に焼き込まれていない。顔の曲面の UV が 0〜1
- [ ] マテリアル名・テクスチャ名が規約どおり（§4.1）
- [ ] テクスチャは 512〜1024（アトラスは 2048 で納品・1024 で読み込み）
- [ ] Collider・カメラ・ライトが FBX に入っていない
- [ ] 商用利用の権利確認（生成サービスの規約・市販アセットのライセンス・外注の契約。06 §10）

### 5.3 やってはいけないこと（handoff §9・Tripo ブリーフ NG・06 §1）

- 人型の胴体・長い手足・鎧・武器・筋肉表現
- メカ感を強くする、リアルな皮膚・毛・歯
- リアルな葉脈を過剰に描く、鋭すぎる棘
- 目をアニメの人間キャラのように複雑にする
- 悪葉っぱをホラーにする
- 水を写実 CG にしすぎる、和風装飾を全部に載せる
- 勝手なアクセサリー追加
- 状態ごとに別メッシュを作る（傷み・枯葉・寿命は Mask で）
- 耐久・寿命・調子・疲労・伸びしろを数値やゲージで描く（Q-10・Q-22）
- 「葉の力」ゲージ（Q-15 で廃止）、LAP 表示（周回なし）を作る
- 地図・航空写真をなぞってコースや背景を作る（12「川」）
- 実在の名馬・競馬場・レース名をそのまま描く（Q-26）
- `Resources/` に置く

---

## 6. 外注・生成AIに渡すテンプレート

### 6.1 キャラクター設定画（画像生成AI）

日本語:
```
ゲーム「ながレース」のキャラクター設定画。<種族>の葉っぱそのものが体のマスコット。
ゆるい・まるい・ぷにっとした印象。小さな丸い手足（遠目では目立たない）。人型の胴体なし。
<色・特徴>。顔は描かない（のっぺらぼう）。
正面・左・右・背面の4面図を横一列に、同じ大きさ・足元の高さをそろえて。
白背景、影は薄く、ラベルや文字なし。装飾を足さない。絵本とゲームの中間の柔らかい3Dトイ風。
```

English:
```
Character turnaround sheet for a cute nature-mascot racing game. The character IS a <maple leaf>;
no humanoid torso, tiny round stubby hands and feet. Soft, round, squishy, vinyl-toy look.
<colors / features>. Blank face (no eyes, no mouth).
Front, left, right and back views in one row, same scale, feet aligned on the same baseline.
Plain white background, very light shadow, no text, no labels, no extra accessories.
```

`<色・特徴>` の例（handoff §3）:

| 種族 | 色・特徴 |
|---|---|
| モミジ | 赤〜橙。ギザギザで横広の葉。首まわりに小さな緑の葉 |
| イチョウ | 黄。扇形、中央の切れ込み、先は丸く厚み |
| ハス | 緑。丸い葉傘のような大きな葉、波打つふち |
| サクラ | 淡いピンク。5枚の花びら、頭に小さな花芯 |
| ドングリ | 茶。ずんぐり、帽子（殻斗）の質感 |
| 悪葉っぱ | 赤黒 / 黒紫。やや尖るが丸みを残す。いたずら好き（怖くしない） |
| ササ | 緑。細長い舟形（笹舟） |
| 松葉 | 深緑。細い2本の針が根元でつながる形、古い葉の傷、落ち着き |

### 6.2 背景モジュール（画像生成AI）

```
ゲーム「ながレース」の背景小物「<鳥居>」の設定画。日本の川辺・村・山がモチーフ。
絵本のような柔らかいデフォルメ、少し丸い形。単一のオブジェクトだけ。
正面・側面・背面・上面の4面、白背景、接地面がはっきり分かる。文字なし。
```
```
Game environment prop: <a red torii gate> for a cozy Japanese riverside racing game.
Soft storybook stylization, rounded shapes, single object only.
Front, side, back and top views, plain white background, clear ground contact, no text.
```

### 6.3 Tripo（画像→3D）

- 入力: 顔なしの front / left / back / right（マルチビュー）
- 確認: シルエット、底面、薄すぎないか、勝手な付け足しがないか
- 書き出し: FBX または GLB。**Unity には今 glTF の読み込みパッケージが入っていない**ので、Blender で整えてから FBX にする

### 6.4 3D モデラーへの発注文（例）

```
件名: 「ながレース」キャラクター3Dモデル制作のお願い（<種族>）

■ 用途
Unity 6（URP）のスマホ・PC 向けゲーム。8体が同時に川を流れるレースで使います。

■ 資料
- 設定画（顔なし4面図）: <ファイル>
- 見た目の方針: latest_character_style_reference.png / DESIGN_HANDOFF.md / TRIPO_MODELING_BRIEF.md
- （Tripo の生成モデルがあれば）ベースモデル: <ファイル>

■ 仕様
- 3,000〜6,000 tris（寄りのカット用は 8,000 まで）。LOD 1段（40〜60% 削減）
- 原点は足元の中心。+Y 上、+Z が顔の正面。スケール 1 = 1m（大きさ <目安>）
- 顔は作らない。FaceAnchor の子に、顔の位置の表面に沿った曲面（UV 0〜1）を別オブジェクトで
- 共通リグ: Root / Body(LeafCenter) / LeafTip 系 / Arm_L・R / Leg_L・R / FaceAnchor
- テクスチャ 512〜1024: Base Color（白黒に近い陰影と葉脈の凹凸のみ。色は付けない）、
  Mask（R=葉の面 / G=葉脈 / B=ふち）、Normal は必要なら
- 水に浮かべても底面が破綻しないこと
- アニメーション: <必要なクリップ>（06 §9 から選ぶ）

■ NG
人型の胴体・長い手足・鎧・武器、リアルな皮膚や歯、過剰な葉脈の凹凸、鋭い棘、勝手なアクセサリー

■ 納品物
.blend、.fbx、テクスチャ PNG、リグ、アニメーションクリップ、マテリアル設定のメモ、
商用利用の権利の確認書

■ 確認の基準
シルエットで誰か分かる / 小さくてもかわいい / 8体並べて見分けられる / 表情テクスチャが自然に貼れる /
水に浮いて自然 / 横から薄すぎない / ゆるいが安っぽくない
```

### 6.5 表情アトラス・UI の発注文（要点）

- 表情: 「2048×2048・透過 PNG・4×4・1マス 512。並びは 00 ふつう〜15 うっとり（§4.4 の表）。各マスで顔の中心と大きさをそろえる。`HO/03_FACE_ATLAS/README.md` の方針」
- UI: 「1920×1080 基準。透過 PNG・2倍解像度。パネルとボタンは 9スライスで伸ばせる形（角の丸みと余白を明記）。文字は入れない。染める前提のアイコンは白〜グレーで。参考 `race_ui_design.png`。ただし『葉の力』ゲージ・LAP・耐久の % は作らない」

---

## 7. 今後の進め方

| 順 | 作業 | 入れる場所 | スクショ確認 |
|---|---|---|---|
| 1 | 表情アトラス v2 を8体分取り込む | §4.4 | ホーム（なでる＝うっとり）、レース（キリッ・必死・びっくり）、リザルト（にっこり・しょんぼり） |
| 2 | UI アイコン（天気・危険度・格・コイシ・傷み5段階） | §4.8 | 週の予定、出走登録、レース HUD |
| 3 | 水面・しぶき・葉脈炉の光の作り込み | `RiverWater.shader`・`RaceVfxController`・`RacerView` | 流心・よどみ・渦・岩の脇が見分けられるか、炉の始動と OVER FLOW |
| 4 | 正式キャラ1体目（モミジ）＋舟＋差し替えの実装（§4.6） | `CharacterRig`・`CharacterVisuals.asset` | 8体並び（他は仮のまま）、寄り、真横 |
| 5 | イチョウ・ハス・悪葉っぱ1体 | 同上 | 4体の見分け、傷み5段階 |
| 6 | 小川1本の背景モジュール（岩・木・桜・葦・蓮・鳥居・橋・ゴール）＋差し替えの実装（§4.7） | `RiverEnvironmentBuilder` | スタート・橋・勝負所・ゴール |
| 7 | 語り手1体（2D） | ホーム・はじまり・引き上げ | 葉っぱより目立ちすぎないか |
| 8 | M9 の判定（ゲームの最終イメージを判断できるか） | — | 一通りのプレイ |
| 9 | 段階 C へ（サクラ・ササ → 松葉・ドングリ、語り手の残り、ホーム・親木園・苗、残りの川） | — | 各段階で同じ確認 |

- 各段階で `CLAUDE.md` §13 の報告（変更ファイル・確認手順・残課題）を出す
- 新しい素材を足す前に「育てた葉っぱに愛着を持ち、次のレースを見たくなることに寄与するか」を確かめる（CLAUDE.md §11）

---

## 8. 関連ファイル

| 種類 | パス |
|---|---|
| 見た目の一覧 | `Assets/NagaRace/Scripts/Presentation/Characters/CharacterVisualCatalog.cs`、`Assets/NagaRace/Art/Characters/CharacterVisuals.asset` |
| 仮キャラ | `Characters/CharacterRig.cs`、`Characters/CharacterMeshes.cs`、`Characters/FaceExpression.cs` |
| レースの葉っぱ | `Presentation/Race/RacerView.cs`、`Presentation/Race/RaceVfxController.cs` |
| 背景 | `Presentation/Environment/RiverEnvironmentBuilder.cs`、`NatureProps.cs`、`RiversideProps.cs`、`HomeScenery.cs`、`MeshBuilder.cs`、`TerrainStyle.cs`、`SceneAtmosphere.cs` |
| UI | `Presentation/App/UiSprites.cs`、`Presentation/Race/RaceHud.cs`、`FurnaceHud.cs`、`MinimapView.cs`、`RaceResultView.cs` |
| マテリアル生成 | `Assets/NagaRace/Editor/ProjectBootstrap.cs`（`NagaRace/Setup/Create Materials`。既にあるマテリアルは作り直さない） |
| ツール | `Tools/make_tripo_views.py`、`Tools/make_face_atlas.py`、`Tools/make_ui_icons.py` |
| データ | `Assets/NagaRace/Data/Species/species.json`、`Assets/NagaRace/Data/Courses/*.json` |

---

## 9. 資料とコードの食い違い（要確認）

| # | 内容 | 本書での扱い |
|---|---|---|
| 1 | 表情アトラスの最新版は handoff の v2 だが、ゲームに入っているのは `make_face_atlas.py` の v1 | §4.4 の手順で v2 に差し替える |
| 2 | handoff の HUD に「葉力（葉の力ゲージ）」「LAP」「耐久度 85%」がある。docs では葉力は廃止（Q-15）、周回なし、耐久は数値で出さない（Q-10） | docs に従う |
| 3 | 大きさ: handoff のスケール目安は舟込みで約 1.0 m × 0.6 m。ゲーム内は舟 2.4 m（当たり判定 1.2 m × 2.4 m）、キャラは葉先まで約 1.8 m | DCC は handoff、Unity の Prefab で合わせる（§4.3） |
| 4 | ポリゴン数: `art_reference/tripo/README.md` は 5k〜15k、handoff と 06 §6 は 3,000〜6,000（寄り 8,000） | 06 に従う |
| 5 | 初期コース: handoff は「里のせせらぎ / 岩場の急流 / 滝・鳥居 / MOST HIGHER RIVER」、データと 12 は大都川・峠下川・古都川・港丘川・中つ都川＋MOST HIGHER RIVER。M9 の正式コースは「小川1本」 | 背景モジュールは共通で作り、M9 はどの川で見せるかを決める |
| 6 | 枯葉: handoff は独立した「上級者向けキャラ」、docs（02 §6.1）は全個体の最終形態 | docs に従い、別モデルは作らず Mask で表す |
| 7 | まつおうじ葉しょう: 見た目一覧では `speciesId: boss`・形は `Spiky`。`species.json` に `boss` はなく、docs では松葉（`pine`・松風の家系）の形 | 松葉の形で作る。データの整理は別途 |
| 8 | ササ（`sasa`）・松葉（`pine`）は 12 で MVP の種類だが、`species.json` と見た目一覧にない | 色違い代用（06 §14） |
| 9 | 名前: handoff の季節キャラの画像は「サクララ」、見た目一覧・手順書は「サクライ」 | 「サクライ」で記載 |
| 10 | 顔: CLAUDE.md §10 は「黒目中心のシンプルな顔」、handoff は「虹彩に奥行き・複数ハイライト」 | 最新版は handoff（v2）。方針の整理は要確認 |
| 11 | 03 §13 の参考 `art_reference/nagarace_screen_samples.png` は存在しない。実体は `HO/04_UI_RACE/screen_samples.png` | handoff のパスを参照 |
| 12 | handoff の `06_REQUIREMENTS/NAGARACE_MASTER_REQUIREMENTS.md` と `CLAUDE.md` は古い版（葉力など）。正本は `docs/` とルートの `CLAUDE.md` | docs を正とする |
| 13 | handoff は FBX / GLB 納品だが、Unity に glTF の読み込みパッケージが入っていない | FBX を基本にする |
| 14 | 06 §9 の MVP 必須アニメーション（15種以上）に対し、今はリグも Animator もなくコードで動かしている | M9 は最小限から（§4.6） |

using System.Collections.Generic;
using NagaRace.Application.Race;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>ランキング1行分の表示データ。</summary>
    public struct RankingRow
    {
        public string Name;
        public string Status;
        public Color Color;
        public bool IsPlayer;
        /// <summary>キャラの顔アイコン。null なら色の丸。</summary>
        public Sprite Icon;
        /// <summary>リタイア・ロスト（アイコンを灰色にする）。</summary>
        public bool IsOut;
    }

    /// <summary>
    /// レース HUD（03 §7）。art_reference のレース画面 UI 設計資料に寄せたレイアウト。
    /// - 左上: 大きな順位（黄色のグラデーション）・区間と残り距離・顔アイコンの順位列
    /// - 右上: タイム・速さ・ミニマップ
    /// - 下: 葉脈炉ボタンと葉脈の光（FurnaceHud）・実況（中央）・傷みの段階（右。Q-10 数値は出さない）
    /// - 吹き出し: 勝負所などのひとこと
    /// H-01: 自分のキャラがどれか・何位かが常に分かること。
    /// </summary>
    public sealed class RaceHud : MonoBehaviour
    {
        private static readonly Color PlayerHighlight = new Color(0.98f, 0.55f, 0.12f);
        private static readonly Color PanelColor = new Color(1f, 1f, 1f, 0.9f);
        // 後ろを流れるキャラや水しぶきが透けて文字が読みにくくならない濃さ
        private static readonly Color Glass = new Color(0.04f, 0.1f, 0.13f, 0.74f);
        private static readonly Color Dark = new Color(0.18f, 0.24f, 0.21f);
        private static readonly Color Green = new Color(0.25f, 0.68f, 0.35f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.2f);
        private static readonly Color Ink = new Color(0.32f, 0.16f, 0.04f);

        private Font _font;
        private RectTransform _safeRoot;
        /// <summary>レース中だけ出す部品の親（リザルトの間は隠す）。</summary>
        private RectTransform _playRoot;
        private RaceResultView _resultView;
        private Text _rankText;
        private Text _timeText;
        private Text _sectionText;
        private Text _playerLabel;
        private readonly List<Image> _rowHighlights = new List<Image>();
        private readonly List<Image> _rowIcons = new List<Image>();
        private readonly List<Text> _rowNumbers = new List<Text>();
        /// <summary>順位列のアイコンの下の丸（キャラの色を薄く。UI 素材がなければ null）。</summary>
        private readonly List<Image> _rowBacks = new List<Image>();
        private Image _woundLeaf;
        private readonly List<Text> _noticeTexts = new List<Text>();
        /// <summary>お知らせのできごとの色（縁取りの色。行を詰めるときに一緒に写す）。</summary>
        private readonly List<Color> _noticeColors = new List<Color>();
        private readonly List<float> _noticeTimers = new List<float>();
        private GameObject _resultPanel;
        private Button _resultButton;
        private Text _resultButtonText;
        private GameObject _riskPanel;
        private Text _riskText;
        private Image _riskImage;
        private GameObject _lostPanel;
        private Text _lostText;
        private Text _resultText;
        private RectTransform _minimapRoot;
        private Canvas _canvas;

        /// <summary>HUD 全体を出す / 隠す（景色だけのスクリーンショット用）。</summary>
        public void SetCanvasVisible(bool visible)
        {
            if (_canvas != null) _canvas.enabled = visible;
        }
        private GameObject _commentaryPanel;
        private Image _commentaryBar;
        private Text _commentaryText;
        private Image _commentaryFace;
        private Image _commentaryTag;
        private Text _commentaryTagText;
        private float _commentaryAge = -1f;
        private RectTransform _hint;
        private Text _hintText;
        private float _hintTimer;
        private Image _pullBack;
        private Image _pullGauge;
        private Text _pullText;
        private PullOutButton _pullButton;
        private GameObject _steerRoot;
        private HoldButton _steerLeft;
        private HoldButton _steerRight;
        private Image _woundRing;
        private RawImage _woundFace;
        private Image _woundBack;
        private Text _woundText;

        public MinimapView Minimap { get; private set; }

        public Canvas Canvas => _canvas;

        /// <summary>セーフエリア内の、レース中の HUD 部品の親（FurnaceHud など）。リザルトの間は隠れる。</summary>
        public RectTransform SafeRoot => _playRoot;

        /// <summary>リザルト（ゴール後）。</summary>
        public RaceResultView ResultView => _resultView;

        /// <summary>現在の順位表示（テスト・デバッグ用）。</summary>
        public string RankLabel => _rankText != null ? _rankText.text : string.Empty;

        /// <summary>現在の吹き出し（テスト・デバッグ用）。</summary>
        public string HintLabel => _hint != null && _hint.gameObject.activeSelf ? _hintText.text : string.Empty;

        public void Build(Font font, string playerName, int racerCount)
        {
            _font = font;

            // GraphicRaycaster が無いとボタンをタップ・クリックできない（キーだけが効いていた）
            var canvasObject = new GameObject("RaceHudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<AdaptiveCanvasScaler>();

            _safeRoot = UiFactory.Rect("SafeArea", canvasObject.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            _safeRoot.anchorMin = Vector2.zero;
            _safeRoot.anchorMax = Vector2.one;
            _safeRoot.offsetMin = Vector2.zero;
            _safeRoot.offsetMax = Vector2.zero;
            _safeRoot.gameObject.AddComponent<SafeAreaFitter>();
            _playRoot = UiFactory.Rect("Play", _safeRoot, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            _playRoot.anchorMin = Vector2.zero;
            _playRoot.anchorMax = Vector2.one;
            _playRoot.offsetMin = Vector2.zero;
            _playRoot.offsetMax = Vector2.zero;

            _speedLines = SpeedLinesOverlay.Create(_playRoot);
            BuildTopLeft(racerCount);
            BuildTopRight();
            BuildNotices();
            BuildWound();
            BuildPullOut();
            BuildSteer();
            BuildCommentary();
            BuildHint();
            BuildPlayerLabel(playerName);
            BuildResultPanel();
            _resultView = new RaceResultView(_safeRoot, _font);
            BuildRiskPanel();
            BuildLostPanel();
        }

        /// <summary>ゴール後のリザルト（レース中の HUD は隠す）。</summary>
        public void ShowRaceResult(string course, int playerRank, string playerName, string playerTime, IReadOnlyList<ResultRow> rows, IReadOnlyList<ResultButton> buttons,
            string placeOverride = null, string comment = null, IReadOnlyList<string> stats = null)
        {
            _playRoot.gameObject.SetActive(false);
            _resultPanel.SetActive(false);
            _resultView.Show(course, playerRank, playerName, playerTime, rows, buttons, placeOverride, comment, stats);
        }

        private Button _speedButton;
        private Text _speedButtonText;

        /// <summary>再生速度ボタンが押された。</summary>
        public event System.Action SpeedPressed;

        /// <summary>本番のレースで使う、速度ボタン（操作の案内は炉ボタンのキー表示で出す）。</summary>
        public void ShowGameControls(float speed)
        {
            if (_speedButton == null)
            {
                var anchor = new Vector2(1f, 1f);
                var image = UiFactory.Panel("SpeedButton", _playRoot, anchor, anchor, new Vector2(-28f, -420f), new Vector2(170f, 56f), Glass);
                image.gameObject.AddComponent<TapTag>().Kind = TapKind.Back;
                image.raycastTarget = true;
                _speedButton = image.gameObject.AddComponent<Button>();
                _speedButton.onClick.AddListener(() => SpeedPressed?.Invoke());
                _speedButtonText = UiFactory.Label("Label", image.transform, _font, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160f, 52f), Color.white);
            }

            _speedButtonText.text = $"<b>▶▶ x{speed:0}</b>";
        }

        /// <summary>危険度パネル・ロスト画面のクリック。</summary>
        public event System.Action PanelClicked;

        public bool IsRiskPanelVisible => _riskPanel != null && _riskPanel.activeSelf;
        public bool IsLostPanelVisible => _lostPanel != null && _lostPanel.activeSelf;

        /// <summary>出走前の危険度（H-03）。needsConfirm なら「Space / クリックで出走」を表示。</summary>
        public void ShowRisk(string label, string reasons, Color color, bool needsConfirm)
        {
            _riskPanel.SetActive(true);
            _riskImage.color = new Color(1f, 1f, 1f, 0.97f);
            _riskImage.rectTransform.sizeDelta = new Vector2(760f, needsConfirm ? 270f : 240f);
            _riskText.rectTransform.sizeDelta = new Vector2(720f, _riskImage.rectTransform.sizeDelta.y - 30f);
            _riskText.text = $"<size=28>出走前の危険度</size>\n<size=56><b><color=#{ColorUtility.ToHtmlStringRGB(color)}>{label}</color></b></size>\n<size=30>{reasons}</size>"
                + (needsConfirm ? "\n<size=26>ロストの可能性があります。タップ / Space で出走</size>" : string.Empty);
        }

        /// <summary>説明パネル（初めてのレースのチュートリアル）。クリック / Space で閉じる。</summary>
        public void ShowInfo(string text)
        {
            _riskPanel.SetActive(true);
            _riskImage.color = new Color(0.94f, 0.98f, 0.94f, 0.97f);
            _riskImage.rectTransform.sizeDelta = new Vector2(760f, 340f);
            _riskText.rectTransform.sizeDelta = new Vector2(720f, 310f);
            _riskText.text = text + "\n\n<size=24>タップ / Space で次へ</size>";
        }

        public void HideRisk()
        {
            _riskPanel.SetActive(false);
        }

        /// <summary>ロスト専用の画面（03 §9: 過度に悲惨にしない・静かな水面・戦績・スキップ可）。</summary>
        public void ShowLost(string text)
        {
            _resultPanel.SetActive(false);
            _lostPanel.SetActive(true);
            _lostText.text = text;
        }

        public void HideLost()
        {
            _lostPanel.SetActive(false);
        }

        private void BuildRiskPanel()
        {
            var center = new Vector2(0.5f, 0.5f);
            // 【2026-11-27】画面の上寄せ（出走前のカメラは実況席の2人を映すので、中央に置くと2人が隠れる）
            var top = new Vector2(0.5f, 1f);
            _riskImage = UiFactory.Panel("RiskPanel", _safeRoot, top, top, new Vector2(0f, -96f), new Vector2(760f, 250f), Color.white);
            // 【2026-11-27】和紙の板に金の縁、上に藍の帯（ホーム側のダイアログとそろえる）
            if (UiSprites.CardWafu != null)
            {
                _riskImage.sprite = UiSprites.CardWafu;
                _riskImage.pixelsPerUnitMultiplier = 1f;
            }

            var riskRim = _riskImage.gameObject.AddComponent<Outline>();
            riskRim.effectColor = UiKit.GoldLine;
            riskRim.effectDistance = new Vector2(2.5f, -2.5f);
            var riskBand = UiKit.Panel("Band", _riskImage.transform, UiKit.AiDeep, rounded: false);
            riskBand.rectTransform.anchorMin = new Vector2(0f, 1f);
            riskBand.rectTransform.anchorMax = new Vector2(1f, 1f);
            riskBand.rectTransform.pivot = new Vector2(0.5f, 1f);
            riskBand.rectTransform.offsetMin = new Vector2(14f, -30f);
            riskBand.rectTransform.offsetMax = new Vector2(-14f, -14f);
            UiKit.AddPattern(riskBand, UiSprites.Asanoha, new Color(1f, 1f, 1f, 0.14f), 0.4f);
            _riskText = UiFactory.Label("RiskText", _riskImage.transform, _font, 32, TextAnchor.MiddleCenter, center, center, new Vector2(0f, -8f), new Vector2(720f, 220f), Dark);
            _riskImage.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0.15f, 0.05f, 0.3f);
            _riskPanel = _riskImage.gameObject;
            _riskImage.raycastTarget = true;
            _riskPanel.AddComponent<Button>().onClick.AddListener(() => PanelClicked?.Invoke());
            _riskPanel.SetActive(false);
        }

        private void BuildLostPanel()
        {
            // 画面全体を静かな水面色で覆う
            var panel = UiFactory.Panel("LostPanel", _canvas.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.08f, 0.16f, 0.24f, 0.94f));
            panel.rectTransform.anchorMin = Vector2.zero;
            panel.rectTransform.anchorMax = Vector2.one;
            panel.rectTransform.offsetMin = Vector2.zero;
            panel.rectTransform.offsetMax = Vector2.zero;
            var center = new Vector2(0.5f, 0.5f);
            _lostText = UiFactory.Label("LostText", panel.transform, _font, 34, TextAnchor.MiddleCenter, center, center, Vector2.zero, new Vector2(1100f, 700f), new Color(0.9f, 0.95f, 1f));
            _lostPanel = panel.gameObject;
            panel.raycastTarget = true;
            _lostPanel.AddComponent<Button>().onClick.AddListener(() => PanelClicked?.Invoke());
            _lostPanel.SetActive(false);
        }

        public RectTransform MinimapRoot => _minimapRoot;

        public void SetMinimap(MinimapView minimap)
        {
            Minimap = minimap;
        }

        public void UpdateStatus(int playerRank, int racerCount, string sectionLabel, float remainingMeters, float speed, float elapsedSeconds)
        {
            _rankText.text = $"<size=132><b>{playerRank}</b></size><size=56>/{racerCount}</size>";
            _timeText.text = $"<b>{FormatTime(elapsedSeconds)}</b>";
            _sectionText.text = $"{sectionLabel}  <size=22>残り</size> <b>{Mathf.Max(0f, remainingMeters):0}</b><size=22>m</size>";
        }

        public void UpdateRanking(IReadOnlyList<RankingRow> rows)
        {
            for (int i = 0; i < _rowIcons.Count; i++)
            {
                bool visible = i < rows.Count;
                _rowHighlights[i].transform.parent.gameObject.SetActive(visible);
                if (!visible) continue;

                var row = rows[i];
                _rowHighlights[i].enabled = row.IsPlayer;
                if (_rowBacks[i] != null) _rowBacks[i].color = row.IsOut ? new Color(0.5f, 0.5f, 0.5f) : Color.Lerp(Color.white, row.Color, 0.35f);
                _rowNumbers[i].text = $"<b>{i + 1}</b>";
                _rowNumbers[i].color = row.IsPlayer ? Ink : Color.white;
                var icon = _rowIcons[i];
                if (row.Icon != null)
                {
                    icon.sprite = row.Icon;
                    icon.color = row.IsOut ? new Color(0.45f, 0.45f, 0.45f, 0.8f) : Color.white;
                    icon.preserveAspect = true;
                }
                else
                {
                    icon.sprite = UiSprites.Circle;
                    icon.color = row.IsOut ? Color.gray : row.Color;
                }
            }
        }

        /// <summary>【Q-16 改】画面の左右ボタンで押している寄せ（-1 左 / 0 なし / +1 右）。</summary>
        public int SteerHeld
        {
            get
            {
                if (_steerRoot == null || !_steerRoot.activeInHierarchy) return 0;
                int dir = 0;
                if (_steerLeft.IsHeld) dir -= 1;
                if (_steerRight.IsHeld) dir += 1;
                return dir;
            }
        }

        /// <summary>【Q-16 改】進路の左右ボタンを出す（「自分で」のときだけ）。</summary>
        public void SetSteerVisible(bool visible)
        {
            if (_steerRoot != null && _steerRoot.activeSelf != visible) _steerRoot.SetActive(visible);
        }

        /// <summary>引き上げボタンを押している（タッチ・クリック）。</summary>
        public bool IsPullOutHeld => _pullButton != null && _pullButton.isActiveAndEnabled && _pullButton.IsHeld;

        /// <summary>
        /// 引き上げボタンの表示（Q-31）。progress は長押しの進み（0〜1）。emphasize なら少し目立たせる（傷んでいる以下。押せと促しはしない）。
        /// </summary>
        public void UpdatePullOut(bool available, float progress, bool emphasize)
        {
            _pullBack.gameObject.SetActive(available);
            if (!available) return;
            _pullGauge.fillAmount = progress;
            float beat = emphasize ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f) : 0f;
            _pullBack.color = emphasize ? Color.Lerp(new Color(0.55f, 0.3f, 0.1f, 0.75f), new Color(0.85f, 0.45f, 0.12f, 0.85f), beat) : new Color(UiKit.AiDeep.r, UiKit.AiDeep.g, UiKit.AiDeep.b, 0.7f);
            _pullText.text = progress > 0f ? "<b>引き上げ…</b>" : "<b>引き上げる</b>\n<size=17>長押し / R</size>";
        }

        /// <summary>
        /// 自キャラの傷みの段階（Q-10: 耐久は数値で出さず、顔と段階名で伝える。境目は 70 / 40 / 20 / 10）。
        /// </summary>
        /// <param name="face">自キャラの表情テクスチャ（4×4 マス）。null なら顔なし。</param>
        public void UpdateWound(NagaRace.Domain.Race.DamageStage damageStage, Texture face, Color skin)
        {
            int stage = (int)damageStage;
            string[] names = { "元気", "かすり傷", "傷んでいる", "ぼろぼろ", "限界" };
            Color[] colors =
            {
                new Color(0.4f, 0.85f, 0.45f), new Color(0.8f, 0.85f, 0.3f), new Color(1f, 0.62f, 0.2f), new Color(0.95f, 0.3f, 0.2f), new Color(0.6f, 0.1f, 0.15f),
            };
            // 段階ごとの顔（ふつう → ぐったり → ボロボロ）
            int[] cells = { 0, 0, 11, 7, 7 };
            _woundText.text = $"<b>{names[stage]}</b>";
            _woundRing.color = colors[stage];
            _woundBack.color = skin;
            if (_woundLeaf != null)
            {
                _woundLeaf.sprite = UiSprites.Wound(stage);
                _woundLeaf.color = Color.Lerp(Color.white, colors[stage], 0.75f);
            }
            _woundFace.enabled = face != null;
            if (face != null)
            {
                _woundFace.texture = face;
                int cell = cells[stage];
                _woundFace.uvRect = new Rect((cell % 4) / 4f, (3 - cell / 4) / 4f, 0.25f, 0.25f);
            }

            bool danger = stage >= 3 && Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.5f;
            _woundRing.transform.localScale = Vector3.one * (danger ? 1.08f : 1f);
        }

        /// <summary>現在の実況（テスト・デバッグ用）。</summary>
        public string CommentaryLabel => _commentaryText != null ? _commentaryText.text : string.Empty;

        /// <summary>実況欄に1行出す。前の行は上に小さく残す。aboutPlayer なら左の帯をオレンジにする。lineId で話し手の表情を選ぶ。</summary>
        public void ShowCommentary(string text, bool aboutPlayer, CommentarySpeaker speaker = CommentarySpeaker.Announcer, string lineId = null)
        {
            _commentaryText.text = text;
            _commentaryBar.color = aboutPlayer ? PlayerHighlight : Green;
            var color = CommentatorPortraits.ColorOf(speaker);
            _commentaryTag.color = color;
            _commentaryTagText.text = $"<b>{CommentaryCast.RoleOf(speaker)}  {CommentaryCast.NameOf(speaker)}</b>";
            _commentaryFace.sprite = CommentatorPortraits.Of(speaker, lineId);
            // 解説は少し落ち着いた色の文字にして、実況と見分ける
            _commentaryText.color = speaker == CommentarySpeaker.Analyst ? new Color(0.88f, 1f, 0.86f) : Color.white;
            _commentaryPanel.SetActive(true);
            _commentaryAge = 0f;
        }

        public void ClearCommentary()
        {
            _commentaryText.text = string.Empty;
            _commentaryPanel.SetActive(false);
            _commentaryAge = -1f;
        }

        public void ClearNotices()
        {
            for (int i = 0; i < _noticeTexts.Count; i++)
            {
                _noticeTexts[i].text = string.Empty;
                _noticeTimers[i] = 0f;
            }

            _hint.gameObject.SetActive(false);
            _hintTimer = 0f;
        }

        /// <summary>今出ている通知が大事なもの（接触・岩・炉など）か。軽い通知はこれを上書きしない。</summary>
        private bool _noticeMajor;

        /// <summary>
        /// 画面上部中央に短い通知を1行だけ出す（流れに乗った・接触 など）。
        /// minor（流れに乗った・進路など、よく起きる軽いできごと）は、大事な通知が出ている間は出さない。
        /// 文字を積み重ねると画面がうるさくなるので、常に1行。
        /// </summary>
        private SpeedLinesOverlay _speedLines;

        /// <summary>【2026-11-27】画面のふちの集中線（自キャラが加速したとき）。</summary>
        public void FlashSpeedLines(float seconds, Color color)
        {
            if (_speedLines != null) _speedLines.Flash(seconds, color);
        }

        public void ShowNotice(string text, Color color, bool minor = false)
        {
            if (minor && _noticeMajor && _noticeTimers[0] > 0.6f) return;
            _noticeMajor = !minor;
            string label = $"<b>{text}</b>";
            // 同じ文が出ているうちは積まずに出し直す（「流心に乗った！」が縦に並んで読みにくくなるため）
            for (int i = 0; i < _noticeTexts.Count; i++)
            {
                if (_noticeTimers[i] <= 0f || (_noticeTexts[i].text != label && _noticeTexts[i].text != text)) continue;
                if (i == 0)
                {
                    _noticeTimers[0] = 2.2f;
                    SetNoticeColor(0, color);
                    return;
                }

                // 下の行から外して先頭へ（下の行は詰める）
                for (int k = i; k < _noticeTexts.Count - 1; k++)
                {
                    CopyText(_noticeTexts[k], _noticeTexts[k + 1]);
                    SetNoticeColor(k, _noticeColors[k + 1]);
                    _noticeTimers[k] = _noticeTimers[k + 1];
                }

                _noticeTexts[_noticeTexts.Count - 1].text = string.Empty;
                _noticeTimers[_noticeTexts.Count - 1] = 0f;
                break;
            }

            // 古いものから押し出す
            for (int i = _noticeTexts.Count - 1; i > 0; i--)
            {
                CopyText(_noticeTexts[i], _noticeTexts[i - 1]);
                SetNoticeColor(i, _noticeColors[i - 1]);
                _noticeTimers[i] = _noticeTimers[i - 1];
            }

            _noticeTexts[0].text = label;
            // 押し出された行は早めに消す（新しい行が主役）
            for (int i = 1; i < _noticeTexts.Count; i++) _noticeTimers[i] = Mathf.Min(_noticeTimers[i], 1.2f);
            SetNoticeColor(0, color);
            _noticeTimers[0] = 2.2f;
        }

        /// <summary>
        /// お知らせの色（できごとの色）。文字は白のまま、色は太い縁取りに付ける（白い太字＋色の縁取り＋紺の外縁。ロゴと同じ読み方）。
        /// 明るい色（水色・黄色など）は縁取りが白に負けないよう少し濃くする。
        /// </summary>
        private void SetNoticeColor(int index, Color color)
        {
            _noticeColors[index] = color;
            var text = _noticeTexts[index];
            var outlines = text.GetComponents<Outline>();
            if (outlines.Length < 3)
            {
                text.color = color;
                return;
            }

            Color.RGBToHSV(color, out float h, out float sat, out float v);
            var rim = Color.HSVToRGB(h, Mathf.Clamp01(sat * 1.15f + 0.1f), Mathf.Min(v, 0.78f));
            rim.a = 1f;
            text.color = new Color(1f, 1f, 1f, color.a);
            outlines[0].effectColor = rim;
            outlines[1].effectColor = rim;
        }

        private static void CopyText(Text to, Text from)
        {
            if (to is NagaText naga) naga.CopyFrom(from);
            else to.text = from.text;
        }

        /// <summary>右下の吹き出しで、ひとこと（「ここで加速だ！」など）。</summary>
        public void ShowHint(string text, float seconds = 2.6f)
        {
            _hintText.text = $"<b>{text}</b>";
            // 長いひとことは空白で2行に分ける（1行のままだと画面の右端からはみ出す）
            if (_hintText.preferredWidth > HintMaxTextWidth && text.Contains(" "))
            {
                int split = text.IndexOf(' ');
                _hintText.text = $"<b>{text.Substring(0, split)}\n{text.Substring(split + 1)}</b>";
            }

            // 吹き出しを文の大きさに合わせる（右端はそろえたまま左へ伸びる）
            float width = Mathf.Min(_hintText.preferredWidth, HintMaxTextWidth);
            _hintText.rectTransform.sizeDelta = new Vector2(width, 64f);
            float height = Mathf.Max(64f, _hintText.preferredHeight);
            _hintText.rectTransform.sizeDelta = new Vector2(width, height);
            _hint.sizeDelta = new Vector2(Mathf.Max(300f, width + 40f), height + 8f);
            _hint.gameObject.SetActive(true);
            _hintTimer = seconds;
        }

        /// <summary>吹き出しの文の幅の上限（これを超えたら折り返す）。</summary>
        private const float HintMaxTextWidth = 520f;
        /// <summary>吹き出しの右端と画面の右端の間（今のテキスト量が入る 300 幅の吹き出しで、従来と同じ位置）。</summary>
        private const float HintRightMargin = 20f;

        /// <summary>自キャラの頭上ラベル。screenPosition はスクリーン座標（z &lt; 0 なら非表示）。</summary>
        public void UpdatePlayerLabel(Vector3 screenPosition)
        {
            // リザルト・出走前のパネルの間は出さない（パネルに重なるため）
            bool visible = screenPosition.z > 0f && !_resultView.IsVisible && !IsRiskPanelVisible && !IsLostPanelVisible;
            _playerLabel.gameObject.SetActive(visible);
            if (!visible) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)_canvas.transform, screenPosition, null, out var local);
            var rect = (RectTransform)_playerLabel.transform;
            var position = local + new Vector2(0f, 34f);
            // 上の通知（1行）と下の炉・実況の帯にはかぶせない
            float halfHeight = ((RectTransform)_canvas.transform).rect.height / 2f;
            position.y = Mathf.Clamp(position.y, -halfHeight + PlayerLabelBottomMargin, halfHeight - PlayerLabelTopMargin);
            rect.anchoredPosition = position;
        }

        public void ShowResult(IReadOnlyList<string> lines, string buttonLabel = null, System.Action onButton = null)
        {
            _resultPanel.SetActive(true);
            _resultText.text = string.Join("\n", lines);
            if (buttonLabel == null) return;

            if (_resultButton == null)
            {
                var image = UiFactory.Panel("ResultButton", _resultPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(320f, 76f), Green);
                image.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0.15f, 0.05f, 0.3f);
                image.gameObject.AddComponent<TapTag>().Kind = TapKind.Decide;
                image.raycastTarget = true;
                _resultButton = image.gameObject.AddComponent<Button>();
                _resultButtonText = UiFactory.Label("Label", image.transform, _font, 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 70f), Color.white);
            }

            _resultButtonText.text = buttonLabel;
            _resultButton.onClick.RemoveAllListeners();
            _resultButton.onClick.AddListener(() => onButton?.Invoke());
        }

        public void HideResult()
        {
            _resultPanel.SetActive(false);
            _resultView.Hide();
            _playRoot.gameObject.SetActive(true);
        }

        private void Update()
        {
            _resultView?.Tick(Time.unscaledDeltaTime);
            // 新しい実況は少し下からふわっと出す
            if (_commentaryAge >= 0f)
            {
                _commentaryAge += Time.deltaTime;
                float t = Mathf.Clamp01(_commentaryAge / 0.25f);
                float e = 1f - (1f - t) * (1f - t);
                var c = _commentaryText.color;
                c.a = e;
                _commentaryText.color = c;
                _commentaryText.rectTransform.anchoredPosition = new Vector2(130f, -46f - 14f * (1f - e));
                // 顔は話し始めにぴょこっと弾む
                _commentaryFace.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(t * Mathf.PI) * 0.12f);
                if (t >= 1f) _commentaryAge = -1f;
            }

            for (int i = 0; i < _noticeTexts.Count; i++)
            {
                if (_noticeTimers[i] <= 0f) continue;
                _noticeTimers[i] -= Time.deltaTime;
                var c = _noticeTexts[i].color;
                c.a = Mathf.Clamp01(_noticeTimers[i] / 0.5f);
                _noticeTexts[i].color = c;
                // 出た直後に少し大きく弾む
                float pop = Mathf.Clamp01((2.2f - _noticeTimers[i]) / 0.18f);
                _noticeTexts[i].transform.localScale = Vector3.one * (i == 0 ? Mathf.Lerp(1.25f, 1f, pop) : 1f);
            }

            if (_hintTimer > 0f)
            {
                _hintTimer -= Time.deltaTime;
                float appear = Mathf.Clamp01((2.6f - _hintTimer) / 0.2f);
                float bob = Mathf.Sin(Time.unscaledTime * 5f) * 4f;
                _hint.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, 1f - (1f - appear) * (1f - appear));
                _hint.anchoredPosition = new Vector2(-HintRightMargin, 262f + bob);
                if (_hintTimer <= 0f) _hint.gameObject.SetActive(false);
            }
        }

        private void BuildTopLeft(int racerCount)
        {
            var anchor = new Vector2(0f, 1f);
            // 大きな順位（黄色のグラデーションに濃い縁取り）
            _rankText = UiFactory.Label("Rank", _playRoot, _font, 56, TextAnchor.UpperLeft, anchor, anchor, new Vector2(30f, -4f), new Vector2(320f, 150f), Color.white);
            // 縁取りと影は下で付け直す（グラデーションを先に掛けるため。Outline は Shadow の派生）
            foreach (var effect in _rankText.GetComponents<Shadow>()) Object.DestroyImmediate(effect);
            _rankText.gameObject.AddComponent<UiGradient>().Set(new Color(1f, 0.97f, 0.55f), new Color(1f, 0.62f, 0.08f));
            var outline = _rankText.gameObject.AddComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(3.5f, -3.5f);
            var outline2 = _rankText.gameObject.AddComponent<Outline>();
            outline2.effectColor = Ink;
            outline2.effectDistance = new Vector2(-3f, 3f);
            var drop = _rankText.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.35f);
            drop.effectDistance = new Vector2(4f, -7f);

            // 区間と残り距離（LAP の代わり）
            var pill = UiFactory.Panel("SectionPill", _playRoot, anchor, anchor, new Vector2(30f, -150f), new Vector2(330f, 46f), Glass);
            _sectionText = UiFactory.Label("Section", pill.transform, _font, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 46f), Color.white);
            Object.Destroy(_sectionText.GetComponent<Outline>());

            // 顔アイコンの順位列
            const float rowHeight = 60f;
            var column = UiFactory.Panel("RankColumn", _playRoot, anchor, anchor, new Vector2(30f, -208f), new Vector2(112f, racerCount * rowHeight + 14f), Glass);
            for (int i = 0; i < racerCount; i++)
            {
                var row = UiFactory.Rect($"Row{i}", column.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -7f - i * rowHeight), new Vector2(112f, rowHeight));
                var highlight = UiFactory.Panel("Highlight", row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, rowHeight - 4f), Gold);
                highlight.enabled = false;
                var number = UiFactory.Label("Number", row, _font, 30, TextAnchor.MiddleCenter, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(34f, rowHeight), Color.white);
                Image back = null;
                if (UiSprites.RankSlotBack != null)
                {
                    back = UiFactory.Rect("Back", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(56f, 56f)).gameObject.AddComponent<Image>();
                    back.sprite = UiSprites.RankSlotBack;
                    back.raycastTarget = false;
                }

                var iconRect = UiFactory.Rect("Icon", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(58f, 58f));
                var icon = iconRect.gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                icon.sprite = UiSprites.Circle;
                if (UiSprites.RankSlot != null)
                {
                    // 白い縁＋紺の縁取りの丸（race_ui_design.png の順位列）
                    var slot = UiFactory.Rect("Slot", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(60f, 60f)).gameObject.AddComponent<Image>();
                    slot.sprite = UiSprites.RankSlot;
                    slot.raycastTarget = false;
                    iconRect.sizeDelta = new Vector2(54f, 54f);
                    iconRect.anchoredPosition = new Vector2(45f, 1f);
                }

                _rowBacks.Add(back);
                _rowHighlights.Add(highlight);
                _rowNumbers.Add(number);
                _rowIcons.Add(icon);
            }
        }

        private void BuildTopRight()
        {
            var anchor = new Vector2(1f, 1f);
            // タイム（時計つきの濃い帯）
            var timer = UiFactory.Panel("Timer", _playRoot, anchor, anchor, new Vector2(-28f, -24f), new Vector2(300f, 66f), Glass);
            var clock = UiFactory.Rect("Clock", timer.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(40f, 40f)).gameObject.AddComponent<Image>();
            clock.sprite = UiSprites.Clock;
            clock.raycastTarget = false;
            _timeText = UiFactory.Label("Time", timer.transform, _font, 36, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(220f, 60f), Color.white);
            Object.Destroy(_timeText.GetComponent<Outline>());
            // 速さ（km/h）は判断に使わない数字なので出さない（画面の文字を減らす）

            // ミニマップ（景色が透ける薄い板）
            var panel = UiFactory.Panel("MinimapPanel", _playRoot, anchor, anchor, new Vector2(-28f, -104f), new Vector2(420f, 260f), new Color(0.04f, 0.12f, 0.16f, 0.32f));
            if (UiSprites.MinimapFrame != null)
            {
                // ガラスに白い二重の縁（race_ui_design.png ④）
                var rim = panel.transform.Find("GlassRim");
                if (rim != null) Object.DestroyImmediate(rim.gameObject);
                panel.sprite = UiSprites.MinimapFrame;
                panel.color = Color.white;
                panel.pixelsPerUnitMultiplier = 2.2f;
            }

            _minimapRoot = panel.rectTransform;
        }

        private void BuildNotices()
        {
            var anchor = new Vector2(0.5f, 1f);
            // 1行だけ（積み重ねない）
            for (int i = 0; i < 1; i++)
            {
                var notice = UiFactory.Label($"Notice{i}", _playRoot, _font, i == 0 ? 50 : 28, TextAnchor.MiddleCenter, anchor, new Vector2(0.5f, 0.5f), new Vector2(0f, i == 0 ? -64f : -76f - i * 44f), new Vector2(900f, i == 0 ? 64f : 42f), Color.white);
                StyleNotice(notice, i == 0 ? 1f : 0.6f);

                notice.text = string.Empty;
                _noticeTexts.Add(notice);
                _noticeColors.Add(Color.white);
                _noticeTimers.Add(0f);
            }
        }

        /// <summary>
        /// お知らせの文字: 色の文字に太い白縁、その外に紺の縁取りと影（race_ui_design.png の吹き出し・ロゴの縁取り）。
        /// 縁取りは効果を重ねて作る（白の縁 → それごと紺で縁取る）。
        /// </summary>
        private static void StyleNotice(Text text, float weight)
        {
            foreach (var effect in text.GetComponents<Shadow>()) Object.DestroyImmediate(effect);
            var rim = new Color(0.12f, 0.45f, 0.85f, 1f);
            var ink = new Color(0.04f, 0.12f, 0.3f, 0.95f);
            // 太すぎると画数の多い字（接触・葉脈炉）の中が埋まって四角く見えるので、縁は細めに重ねる
            float w = 1.5f * weight + 0.5f;
            AddOutline(text, rim, new Vector2(w, w));
            AddOutline(text, rim, new Vector2(w * 1.25f, 0f));
            AddOutline(text, ink, new Vector2(0.8f * weight + 0.4f, 0.8f * weight + 0.4f));
            var drop = text.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0.05f, 0.15f, 0.35f);
            drop.effectDistance = new Vector2(0f, -4f * weight - 1f);
        }

        private static void AddOutline(Text text, Color color, Vector2 distance)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
            outline.useGraphicAlpha = true;
        }

        /// <summary>右下: 自キャラの顔と傷みの段階（Q-10）。</summary>
        private void BuildWound()
        {
            var anchor = new Vector2(1f, 0f);
            var panel = UiFactory.Panel("Wound", _playRoot, anchor, anchor, new Vector2(-28f, 32f), new Vector2(290f, 100f), Glass);
            var ringRect = UiFactory.Rect("Ring", panel.transform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(56f, 0f), new Vector2(96f, 96f));
            _woundRing = ringRect.gameObject.AddComponent<Image>();
            _woundRing.sprite = UiSprites.Circle;
            _woundRing.raycastTarget = false;
            var back = UiFactory.Rect("Back", ringRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f));
            _woundBack = back.gameObject.AddComponent<Image>();
            _woundBack.sprite = UiSprites.Circle;
            _woundBack.raycastTarget = false;
            var face = UiFactory.Rect("Face", back, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(88f, 88f));
            _woundFace = face.gameObject.AddComponent<RawImage>();
            _woundFace.raycastTarget = false;
            _woundFace.enabled = false;
            UiFactory.Label("Caption", panel.transform, _font, 20, TextAnchor.LowerLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(116f, 18f), new Vector2(170f, 28f), new Color(1f, 1f, 1f, 0.8f)).text = "葉っぱの様子";
            _woundText = UiFactory.Label("Stage", panel.transform, _font, 34, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(116f, -14f), new Vector2(170f, 44f), Color.white);
            Object.Destroy(_woundText.GetComponent<Outline>());
            if (UiSprites.Wound(0) != null)
            {
                // 傷みの5段階の葉（欠け・ひびが増える）。段階の色で染める
                panel.rectTransform.sizeDelta = new Vector2(340f, 100f);
                _woundLeaf = UiFactory.Rect("Leaf", panel.transform, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-36f, 0f), new Vector2(56f, 56f)).gameObject.AddComponent<Image>();
                _woundLeaf.sprite = UiSprites.Wound(0);
                _woundLeaf.raycastTarget = false;
            }
        }

        /// <summary>引き上げボタン（右下・葉っぱの様子の上。Q-31）。長押し中は左の輪が満ちていく。</summary>
        private void BuildPullOut()
        {
            var anchor = new Vector2(1f, 0f);
            _pullBack = UiFactory.Panel("PullOut", _playRoot, anchor, anchor, new Vector2(-28f, 146f), new Vector2(210f, 70f), Glass);
            _pullBack.raycastTarget = true;
            _pullButton = _pullBack.gameObject.AddComponent<PullOutButton>();
            var ringRect = UiFactory.Rect("Ring", _pullBack.transform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(38f, 0f), new Vector2(50f, 50f));
            var ring = ringRect.gameObject.AddComponent<Image>();
            ring.sprite = UiSprites.Ring;
            ring.color = new Color(1f, 1f, 1f, 0.35f);
            ring.raycastTarget = false;
            _pullGauge = UiFactory.Rect("Gauge", ringRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f)).gameObject.AddComponent<Image>();
            _pullGauge.sprite = UiSprites.Ring;
            _pullGauge.type = Image.Type.Filled;
            _pullGauge.fillMethod = Image.FillMethod.Radial360;
            _pullGauge.fillOrigin = (int)Image.Origin360.Top;
            _pullGauge.color = new Color(1f, 0.85f, 0.3f);
            _pullGauge.raycastTarget = false;
            _pullGauge.fillAmount = 0f;
            _pullText = UiFactory.Label("Label", _pullBack.transform, _font, 24, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(72f, 0f), new Vector2(136f, 64f), Color.white);
            Object.Destroy(_pullText.GetComponent<Outline>());
            _pullBack.gameObject.SetActive(false);
        }

        /// <summary>
        /// 【Q-16 改】進路の左右ボタン（右下・引き上げの上。右手の親指で寄せ、左手の親指で炉を回す）。
        /// 押している間だけ寄せ続ける。キーは ← → / A D。
        /// </summary>
        private void BuildSteer()
        {
            var anchor = new Vector2(1f, 0f);
            var root = UiFactory.Rect("Steer", _playRoot, anchor, anchor, new Vector2(-28f, 232f), new Vector2(380f, 120f));
            _steerRoot = root.gameObject;
            _steerLeft = SteerButton(root, "◀", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            _steerRight = SteerButton(root, "▶", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            var hint = UiFactory.Label("Hint", root, _font, 17, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(380f, 26f), new Color(1f, 1f, 1f, 0.85f));
            hint.text = "進路  ← → / A D";
            _steerRoot.SetActive(false);
        }

        private HoldButton SteerButton(RectTransform parent, string label, Vector2 anchor, Vector2 pivot)
        {
            var back = UiFactory.Panel(label == "◀" ? "Left" : "Right", parent, anchor, pivot, Vector2.zero, new Vector2(180f, 120f), Glass);
            back.raycastTarget = true;
            UiFactory.AddGlassRim(back);
            var text = UiFactory.Label("Label", back.transform, _font, 54, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180f, 120f), Color.white);
            text.text = label;
            text.raycastTarget = false;
            return back.gameObject.AddComponent<HoldButton>();
        }

        /// <summary>実況欄（下中央。字幕のように読む）。左に話し手の顔、上に役と名前の札。</summary>
        private void BuildCommentary()
        {
            var anchor = new Vector2(0.5f, 0f);
            var panel = UiFactory.Panel("Commentary", _playRoot, anchor, anchor, new Vector2(130f, 28f), new Vector2(720f, 136f), Glass);
            _commentaryPanel = panel.gameObject;

            var top = new Vector2(0f, 1f);
            _commentaryBar = UiFactory.Panel("Bar", panel.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(8f, 112f), Green);
            // 話し手の顔（丸）。板から少しはみ出させて目立たせる
            _commentaryFace = UiFactory.Rect("Face", panel.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 2f), new Vector2(108f, 108f)).gameObject.AddComponent<Image>();
            _commentaryFace.raycastTarget = false;
            _commentaryFace.preserveAspect = true;
            _commentaryTag = UiFactory.Panel("Tag", panel.transform, top, top, new Vector2(130f, -10f), new Vector2(170f, 30f), Green);
            _commentaryTagText = UiFactory.Label("Label", _commentaryTag.transform, _font, 19, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170f, 30f), Color.white);
            _commentaryTagText.text = "<b>実況</b>";
            // 前の行は出さない（1行を大きく読ませる。ダビスタの実況字幕のように）
            _commentaryText = UiFactory.Label("Text", panel.transform, _font, 28, TextAnchor.UpperLeft, top, top, new Vector2(130f, -46f), new Vector2(576f, 84f), Color.white);
            // 暗い板の上の白文字は縁取りなし（にじんで見えるため）
            Object.Destroy(_commentaryText.GetComponent<Outline>());
            _commentaryText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _commentaryText.verticalOverflow = VerticalWrapMode.Truncate;
            ClearCommentary();
        }

        /// <summary>吹き出し（右下・傷みの表示の上）。</summary>
        private void BuildHint()
        {
            var anchor = new Vector2(1f, 0f);
            // 右下を基準にして、文が長いときは左へ伸ばす
            var bubble = UiFactory.Panel("Hint", _playRoot, anchor, new Vector2(1f, 0f), new Vector2(-HintRightMargin, 262f), new Vector2(300f, 68f), Color.white);
            bubble.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0.1f, 0.2f, 0.3f);
            if (UiSprites.Bubble != null && UiSprites.BubbleTail != null)
            {
                // 白い吹き出しに紺の縁取り（race_ui_design.png の「ここで加速だ！」）
                bubble.sprite = UiSprites.Bubble;
                bubble.pixelsPerUnitMultiplier = 1.4f;
                var tailArt = UiFactory.Rect("Tail", bubble.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(46f, 3f), new Vector2(30f, 30f)).gameObject.AddComponent<Image>();
                tailArt.sprite = UiSprites.BubbleTail;
                tailArt.raycastTarget = false;
            }
            else
            {
                // しっぽ（45度回した小さな四角）
                var tail = UiFactory.Panel("Tail", bubble.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(40f, 2f), new Vector2(22f, 22f), Color.white);
                tail.sprite = null;
                tail.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                tail.transform.SetAsFirstSibling();
            }
            _hintText = UiFactory.Label("Text", bubble.transform, _font, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(270f, 64f), new Color(0.12f, 0.42f, 0.78f));
            _hint = bubble.rectTransform;
            _hint.localRotation = Quaternion.Euler(0f, 0f, 2f);
            _hint.gameObject.SetActive(false);
        }

        private void BuildPlayerLabel(string playerName)
        {
            _playerLabel = UiFactory.Label("PlayerLabel", _canvas.transform, _font, 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 40f), PlayerHighlight);
            var outline = _playerLabel.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(2f, -2f);
            _playerLabel.text = $"▼ <b>{playerName}</b>";
        }

        private void BuildResultPanel()
        {
            var center = new Vector2(0.5f, 0.5f);
            var panel = UiFactory.Panel("ResultPanel", _safeRoot, center, center, Vector2.zero, new Vector2(760f, 600f), new Color(1f, 1f, 1f, 0.96f));
            panel.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0.15f, 0.05f, 0.3f);
            _resultText = UiFactory.Label("ResultText", panel.transform, _font, 30, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(680f, 500f), Dark);
            _resultPanel = panel.gameObject;
            _resultPanel.SetActive(false);
        }

        /// <summary>頭上ラベルを置かない画面の上端・下端の帯（参照解像度での px）。</summary>
        private const float PlayerLabelTopMargin = 150f;
        private const float PlayerLabelBottomMargin = 290f;

        private static string FormatTime(float seconds)
        {
            int ms = Mathf.FloorToInt(seconds * 1000f);
            return $"{ms / 60000:00}:{ms / 1000 % 60:00}.{ms % 1000 / 10:00}";
        }
    }
}

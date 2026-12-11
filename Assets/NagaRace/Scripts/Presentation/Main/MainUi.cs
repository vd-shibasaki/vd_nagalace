using System;
using System.Collections.Generic;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Training;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Main
{
    /// <summary>画面の基底クラス。Build は1回、Show は表示のたびに呼ばれる。</summary>
    public abstract class UiScreen
    {
        protected UiScreen(MainUi ui)
        {
            Ui = ui;
        }

        protected MainUi Ui { get; }
        protected GameServices Services => GameServices.Instance;
        public RectTransform Root { get; private set; }
        /// <summary>切り替え演出（フェード）用。</summary>
        public CanvasGroup Group { get; private set; }
        public abstract string Title { get; }
        /// <summary>ヘッダーに「戻る」を出すか。</summary>
        public virtual bool ShowBack => true;
        /// <summary>ヘッダーを出すか（必要なときだけ出す。ホームでは隠して縦の領域を使う）。</summary>
        public virtual bool ShowHeader => true;
        /// <summary>下部メニュー（グローバルナビ）を出すか。</summary>
        public virtual bool ShowNavigation => true;
        /// <summary>白い背景を敷くか（ホームは3Dの拠点を見せるため敷かない）。</summary>
        public virtual bool ShowBackground => true;

        public void Build(RectTransform parent)
        {
            Root = UiKit.Rect(GetType().Name, parent);
            Group = Root.gameObject.AddComponent<CanvasGroup>();
            Layout();
            OnBuild(Root);
            Root.gameObject.SetActive(false);
        }

        /// <summary>ヘッダー・下部メニューの有無に合わせて表示領域を決める。</summary>
        public void Layout()
        {
            UiKit.Stretch(Root, 40, ShowHeader ? 112 : 30, 40, ShowNavigation ? MainUi.NavigationHeight + 20 : 30);
        }

        protected abstract void OnBuild(RectTransform root);

        public virtual void OnShow()
        {
        }
    }

    /// <summary>
    /// Main シーンの画面切り替え（03 §1 の SC-02〜SC-15 のうち Race 以外）。
    /// 画面の骨格: 必要なときだけ出すヘッダー / 画面本体 / 下部のグローバルナビ / 2サイズに統一したダイアログ / タップエフェクト。
    /// </summary>
    public sealed class MainUi : MonoBehaviour
    {
        public const float NavigationHeight = 120f;

        private static readonly (string label, Type screen)[] NavigationItems =
        {
            ("ホーム", typeof(HomeScreen)),
            ("育成", typeof(WeekPlanScreen)),
            ("大会", typeof(CalendarScreen)),
            ("葉っぱ", typeof(CharactersScreen)),
            ("親木園", typeof(ParentTreeScreen)),
        };

        private readonly Dictionary<Type, UiScreen> _screens = new Dictionary<Type, UiScreen>();
        private readonly Stack<UiScreen> _history = new Stack<UiScreen>();
        private readonly List<(Button button, Image icon, Text text)> _navButtons = new List<(Button, Image, Text)>();
        private Image _background;
        private Text _headerTitle;
        private Text _headerInfo;
        private Text _headerCoins;
        private Button _backButton;
        private GameObject _header;
        private GameObject _navigation;
        private GameObject _dialog;
        private RectTransform _dialogBox;
        private Text _dialogText;
        private Button _dialogOk;
        private Button _dialogCancel;
        private Action _dialogConfirm;
        private Text _toast;
        private GameObject _toastBox;
        private float _toastRemaining;
        private int _activeNav = -1;

        // 切り替え演出（画面: スライド＋フェード / ダイアログ: ポップ / トースト: せり上げ）
        private const float ScreenTransitionSeconds = 0.24f;
        private const float DialogPopSeconds = 0.2f;
        private const float SlideDistance = 90f;
        private UiScreen _entering;
        private Vector2 _enteringBase;
        private float _enteringDirection;
        private float _enteringTime = -1f;
        private CanvasGroup _dialogGroup;
        private float _dialogTime = -1f;
        private RectTransform _toastRect;
        private float _toastTime = -1f;

        public UiScreen Current { get; private set; }
        /// <summary>見出しと下のメニューを一時的に隠しているか（育成の演出中など）。画面を切り替えると戻る。</summary>
        public bool ChromeHidden { get; private set; }
        /// <summary>3D の背景（ホームの池）。育成画面はここで育成中のキャラを見せる。テストでは null のことがある。</summary>
        public HomeStage Stage { get; set; }
        public bool IsDialogOpen => _dialog != null && _dialog.activeSelf;
        public TapEffectLayer TapEffects { get; private set; }

        /// <summary>画面を登録して組み立てる。</summary>
        public void Initialize(params UiScreen[] screens)
        {
            var (_, safe) = UiKit.CreateCanvas("MainCanvas", 0, transform);
            _background = UiKit.Panel("Background", safe, Color.white, rounded: false);
            UiKit.Stretch(_background.rectTransform, -200, -200, -200, -200);
            _background.color = Color.clear;
            if (UiKit.SeeThroughBackdrop(_background.transform))
            {
                // 【2026-11-27】後ろの 3D（ホームの池）を透かす。うすい和紙のベール＋右下の藍の斜めの帯。左上だけ少し明るく
                AddGlow(_background.transform, new Vector2(0.08f, 0.95f), 1100f, new Color(1f, 0.98f, 0.9f, 0.35f));
            }
            else
            {
                _background.color = Color.white;
                // 【2026-11 テーマ】上は生成り、下は若葉色。やわらかい光の玉を重ねて奥行きを出す（のっぺりした一色にしない）
                _background.gameObject.AddComponent<UiGradient>().Set(new Color(0.97f, 0.95f, 0.9f, 1f), new Color(0.84f, 0.92f, 0.85f, 1f));
                AddGlow(_background.transform, new Vector2(0.08f, 0.95f), 1100f, new Color(1f, 0.98f, 0.9f, 0.75f));
                AddGlow(_background.transform, new Vector2(0.95f, 0.6f), 900f, new Color(0.9f, 1f, 0.92f, 0.55f));
                AddGlow(_background.transform, new Vector2(0.45f, 0.05f), 1000f, new Color(1f, 0.95f, 0.8f, 0.35f));
            }

            foreach (var screen in screens)
            {
                screen.Build(safe);
                _screens[screen.GetType()] = screen;
            }

            BuildHeader(safe);
            BuildNavigation(safe);
            BuildToast(safe);
            BuildDialog(safe);
            TapEffects = TapEffectLayer.Create(transform);
        }

        /// <summary>背景のやわらかい光の玉。</summary>
        private static void AddGlow(Transform parent, Vector2 anchor, float size, Color color)
        {
            var glow = UiKit.Rect("Glow", parent).gameObject.AddComponent<Image>();
            glow.sprite = UiSprites.SoftCircle;
            glow.color = color;
            glow.raycastTarget = false;
            glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = anchor;
            glow.rectTransform.sizeDelta = new Vector2(size, size);
        }

        public T Get<T>() where T : UiScreen => (T)_screens[typeof(T)];

        public void Show<T>(bool remember = true) where T : UiScreen
        {
            var next = Get<T>();
            if (Current != null)
            {
                Current.Root.gameObject.SetActive(false);
                if (remember && Current != next) _history.Push(Current);
            }

            Activate(next, Current == null ? 0f : 1f);
        }

        /// <summary>履歴を消して表示する（ホーム・タイトル・リザルト）。</summary>
        public void ShowRoot<T>() where T : UiScreen
        {
            _history.Clear();
            if (Current != null) Current.Root.gameObject.SetActive(false);
            Current = null;
            Show<T>(remember: false);
        }

        /// <summary>グローバルナビからの移動。履歴は「ホーム → 移動先」にする（戻るで必ずホームへ戻れる）。</summary>
        public void Navigate(Type screen)
        {
            _history.Clear();
            if (Current != null) Current.Root.gameObject.SetActive(false);
            var home = _screens[typeof(HomeScreen)];
            if (screen != typeof(HomeScreen)) _history.Push(home);
            // 下部メニューの並び順に合わせて、右のタブへは右から、左のタブへは左から入る
            int from = NavigationIndex(Current);
            int to = NavigationIndex(_screens[screen]);
            Activate(_screens[screen], from < 0 || to < 0 || from == to ? 0f : Mathf.Sign(to - from));
        }

        public void Back()
        {
            if (_history.Count == 0) return;
            Current.Root.gameObject.SetActive(false);
            Activate(_history.Pop(), -1f);
        }

        private void Activate(UiScreen screen, float direction = 0f)
        {
            // 前の画面の演出が途中なら終わらせる
            FinishScreenTransition();
            Current = screen;
            Current.Layout();
            Current.Root.gameObject.SetActive(true);
            BeginScreenTransition(Current, direction);
            ChromeHidden = false;
            ApplyChrome();
            _background.gameObject.SetActive(Current.ShowBackground);
            _backButton.gameObject.SetActive(Current.ShowBack && _history.Count > 0);
            UpdateNavigation();
            Current.OnShow();
            RefreshHeader();
        }

        /// <summary>見出しと下のメニューを一時的に隠す / 戻す（演出の間だけ画面いっぱいを使う）。</summary>
        public void SetChromeHidden(bool hidden)
        {
            ChromeHidden = hidden;
            ApplyChrome();
        }

        private void ApplyChrome()
        {
            bool ready = GameServices.Instance?.Session != null && Current != null;
            _header.SetActive(ready && !ChromeHidden && Current.ShowHeader);
            _navigation.SetActive(ready && !ChromeHidden && Current.ShowNavigation);
        }

        public void RefreshHeader()
        {
            _headerTitle.text = Current != null ? (UiKit.BrushFont != null ? Current.Title : $"<b>{Current.Title}</b>") : string.Empty;
            var services = GameServices.Instance;
            if (services?.Session == null)
            {
                _headerInfo.text = string.Empty;
                _headerCoins.text = string.Empty;
                return;
            }

            // 暗いガラスのピルの上では、文中の色（オレンジ・茶）が沈むので明るい金色に置き換える
            _headerInfo.text = System.Text.RegularExpressions.Regex.Replace(DateLine(services, includeCoins: false), "<color=[^>]+>", "<color=#ffe08a>");
            _headerCoins.text = $"<b>{services.Session.Coins:N0}</b> コイシ";
        }

        /// <summary>日付・天気・レースまでの日数（ヘッダーとホームで共通）。includeCoins: 末尾に所持金を付ける。</summary>
        public static string DateLine(GameServices services, bool includeCoins = true)
        {
            var b = services.Balance;
            var date = services.Session.Date(b);
            var weather = services.Session.TodayConditions(b);
            int nextRace = services.RaceDay.NextRaceDay(services.Session) - services.Session.Day;
            string race = nextRace == 0 ? $"<color={UiKit.HexHighlight}><b>今日はレースの日</b></color>" : $"レースまで <b>{nextRace}日</b>";
            string line = $"{date.Label}　{WeatherForecast.WeatherLabel(weather.Weather)}・水量{WeatherForecast.WaterLabel(weather.WaterLevel)}　{race}";
            return includeCoins ? $"{line}　<color=#8a6d1f>{services.Session.Coins:N0}コイシ</color>" : line;
        }

        /// <summary>確認ダイアログ（03 §4: 危険度が高い場合のみ確認）。</summary>
        public void Confirm(string message, Action onOk, string okLabel = "実行する", bool danger = false)
        {
            OpenDialog(message, onOk, okLabel, danger ? UiKit.Danger : UiKit.Accent, cancel: true);
        }

        /// <summary>OK だけのお知らせ。</summary>
        public void Notify(string message, Action onClose = null)
        {
            OpenDialog(message, onClose, "OK", UiKit.Accent, cancel: false);
        }

        /// <summary>テスト用: 開いているダイアログを OK で閉じる。</summary>
        public void PressDialogOk()
        {
            _dialog.SetActive(false);
            var action = _dialogConfirm;
            _dialogConfirm = null;
            action?.Invoke();
        }

        public void Toast(string message)
        {
            _toast.text = message;
            _toastFrame = Time.frameCount;
            _toastRemaining = 2.5f;
            _toastBox.SetActive(true);
            _toastTime = 0f;
        }

        /// <summary>切り替え演出をすぐに終わらせる（テスト・スクリーンショット用）。</summary>
        public void SkipTransitions()
        {
            FinishScreenTransition();
            UpdateTransitions(10f);
        }

        /// <summary>出ているトーストを消す（同じ画面の中で表示が大きく切り替わるとき用）。</summary>
        public void HideToast()
        {
            if (_toastBox == null || !_toastBox.activeSelf) return;
            _toastBox.SetActive(false);
            _toastRemaining = 0f;
        }

        /// <summary>トーストの上端（画面上端から。見出しの帯の下）。</summary>
        private const float ToastTop = 104f;
        /// <summary>トーストを出したフレーム（同じフレームで画面を移るときは消さない）。</summary>
        private int _toastFrame = -1;

        /// <summary>direction: 1 = 右から入る（進む）、-1 = 左から入る（戻る）、0 = その場でフェード。</summary>
        private void BeginScreenTransition(UiScreen screen, float direction)
        {
            // 前の画面のお知らせは次の画面へ持ち越さない（ボタンに重なって残るため）
            if (_toastFrame != Time.frameCount) HideToast();

            _entering = screen;
            _enteringBase = screen.Root.anchoredPosition;
            _enteringDirection = direction;
            _enteringTime = 0f;
            ApplyScreenTransition(0f);
        }

        private void FinishScreenTransition()
        {
            if (_entering == null) return;
            ApplyScreenTransition(1f);
            _entering = null;
            _enteringTime = -1f;
        }

        private void ApplyScreenTransition(float t)
        {
            float e = EaseOutCubic(t);
            _entering.Group.alpha = Mathf.Lerp(0.15f, 1f, e);
            // 方向なし（ホーム・タイトル）は少し下から浮かび上がる
            var offset = _enteringDirection != 0f
                ? new Vector2(_enteringDirection * SlideDistance * (1f - e), 0f)
                : new Vector2(0f, -SlideDistance * 0.4f * (1f - e));
            _entering.Root.anchoredPosition = _enteringBase + offset;
        }

        private void UpdateTransitions(float dt)
        {
            if (_entering != null && _enteringTime >= 0f)
            {
                _enteringTime += dt;
                if (_enteringTime >= ScreenTransitionSeconds) FinishScreenTransition();
                else ApplyScreenTransition(_enteringTime / ScreenTransitionSeconds);
            }

            if (_dialogTime >= 0f)
            {
                _dialogTime += dt;
                float t = Mathf.Clamp01(_dialogTime / DialogPopSeconds);
                _dialogGroup.alpha = EaseOutCubic(t);
                _dialogBox.localScale = Vector3.one * Mathf.LerpUnclamped(0.86f, 1f, EaseOutBack(t));
                if (t >= 1f) _dialogTime = -1f;
            }

            if (_toastTime >= 0f && _toastBox.activeSelf)
            {
                _toastTime += dt;
                float t = Mathf.Clamp01(_toastTime / DialogPopSeconds);
                _toastRect.anchoredPosition = new Vector2(0, -ToastTop + 40f * (1f - EaseOutCubic(t)));
                if (t >= 1f) _toastTime = -1f;
            }
        }

        private static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private void Update()
        {
            UpdateTransitions(Time.unscaledDeltaTime);
            if (_toastRemaining > 0)
            {
                _toastRemaining -= Time.unscaledDeltaTime;
                if (_toastRemaining <= 0) _toastBox.SetActive(false);
            }

            // アクティブなナビのアイコンを常にゆらす（現在地が一目でわかる）
            if (_activeNav >= 0 && _activeNav < _navButtons.Count)
            {
                float t = Time.unscaledTime;
                var icon = _navButtons[_activeNav].icon.rectTransform;
                icon.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(t * 5f));
                icon.localRotation = Quaternion.Euler(0, 0, 8f * Mathf.Sin(t * 2.5f));
            }
        }

        private void OpenDialog(string message, Action onOk, string okLabel, Color okColor, bool cancel)
        {
            _dialogText.text = message;
            _dialogConfirm = onOk;
            UiKit.SetButtonLabel(_dialogOk, okLabel);
            UiKit.SetButtonColor(_dialogOk, okColor);
            _dialogCancel.gameObject.SetActive(cancel);

            // 縦サイズは2種類だけ（ボタン位置を安定させる）
            // タグを除いた文字数と改行数で、おおよその行数を見積もる
            string plain = System.Text.RegularExpressions.Regex.Replace(message, "<[^>]+>", string.Empty);
            int lines = 0;
            foreach (var line in plain.Split('\n')) lines += 1 + line.Length / 30;
            _dialogBox.sizeDelta = lines <= 4 ? new Vector2(940, 440) : new Vector2(1120, 720);
            if (!_dialog.activeSelf) _dialogTime = 0f;
            _dialog.SetActive(true);
            if (_dialogTime == 0f)
            {
                _dialogGroup.alpha = 0f;
                _dialogBox.localScale = Vector3.one * 0.86f;
            }
        }

        private void UpdateNavigation()
        {
            _activeNav = NavigationIndex(Current);
            for (int i = 0; i < _navButtons.Count; i++)
            {
                var (button, icon, text) = _navButtons[i];
                bool active = i == _activeNav;
                // 【2026-11 テーマ】今いる画面は生成りのカプセルが浮き上がり、ほかはドックに溶け込む白い文字
                var image = button.GetComponent<Image>();
                image.color = active ? new Color(1f, 0.99f, 0.95f, 1f) : new Color(1f, 1f, 1f, 0f);
                foreach (var shadow in button.GetComponents<Shadow>()) shadow.enabled = active;
                text.color = active ? UiKit.AiDeep : new Color(1f, 1f, 1f, 0.82f);
                icon.color = active ? UiKit.Warning : new Color(1f, 1f, 1f, 0.9f);
                icon.rectTransform.localScale = Vector3.one;
                icon.rectTransform.localRotation = Quaternion.identity;
            }
        }

        private static int NavigationIndex(UiScreen screen)
        {
            switch (screen)
            {
                case HomeScreen _:
                case SettingsScreen _:
                    return 0;
                case TrainingScreen _:
                case WeekPlanScreen _:
                    return 1;
                case CalendarScreen _:
                case EntryScreen _:
                case ResultScreen _:
                    return 2;
                case CharactersScreen _:
                case CharacterDetailScreen _:
                    return 3;
                case ParentTreeScreen _:
                    return 4;
                default:
                    return -1;
            }
        }

        private void BuildHeader(RectTransform safe)
        {
            // 【2026-11 テーマ】帯は敷かない。左に丸い「戻る」と森の緑のリボン見出し、右に日付とコイシのガラスのピル
            var rect = UiKit.Rect("Header", safe);
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.sizeDelta = new Vector2(0, 96);
            _header = rect.gameObject;

            var left = UiKit.HStack("Left", rect, 14, 72);
            left.anchorMin = new Vector2(0, 0.5f);
            left.anchorMax = new Vector2(0, 0.5f);
            left.pivot = new Vector2(0, 0.5f);
            left.anchoredPosition = new Vector2(30, -4);
            left.sizeDelta = new Vector2(900, 72);
            left.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;

            _backButton = UiKit.Button(left, "‹", Back, UiKit.Muted, 72, 72, 46);
            // 丸いボタンにする
            var backImage = _backButton.GetComponent<Image>();
            backImage.sprite = UiSprites.Capsule;
            backImage.pixelsPerUnitMultiplier = 126f / 72f;

            // 【2026-11-27】深い藍の札に麻の葉と金の縁（すける画面の上でも、見出しがはっきり読める）
            var ribbon = UiKit.Panel("Ribbon", left, UiKit.AiDeep);
            ribbon.sprite = UiSprites.Capsule;
            ribbon.pixelsPerUnitMultiplier = 126f / 68f;
            // UiGradient は頂点の色に掛け算するので、明るさの倍率（白基準）で渡す
            ribbon.gameObject.AddComponent<UiGradient>().Set(new Color(1.5f, 1.5f, 1.5f, 1f), new Color(1f, 1f, 1f, 1f));
            var ribbonRim = ribbon.gameObject.AddComponent<Outline>();
            ribbonRim.effectColor = UiKit.GoldLine;
            ribbonRim.effectDistance = new Vector2(2.5f, -2.5f);
            UiKit.AddShadow(ribbon.gameObject, 8f, 0.2f);
            UiKit.AddPattern(ribbon, UiSprites.Asanoha, new Color(1f, 1f, 1f, 0.12f), 0.5f);
            var ribbonLayout = ribbon.gameObject.AddComponent<HorizontalLayoutGroup>();
            ribbonLayout.padding = new RectOffset(26, 36, 4, 8);
            ribbonLayout.spacing = 14;
            ribbonLayout.childAlignment = TextAnchor.MiddleLeft;
            ribbonLayout.childControlWidth = true;
            ribbonLayout.childControlHeight = true;
            ribbonLayout.childForceExpandWidth = false;
            ribbonLayout.childForceExpandHeight = false;
            var ribbonElement = ribbon.gameObject.AddComponent<LayoutElement>();
            ribbonElement.preferredHeight = 68;
            ribbonElement.minHeight = 68;
            var leaf = UiKit.Rect("Leaf", ribbon.transform).gameObject.AddComponent<Image>();
            leaf.sprite = UiSprites.NavLeaf;
            leaf.color = UiKit.Gold;
            leaf.preserveAspect = true;
            leaf.raycastTarget = false;
            var leafLayout = leaf.gameObject.AddComponent<LayoutElement>();
            leafLayout.preferredWidth = 34;
            leafLayout.preferredHeight = 34;
            // 【2026-11-26 和風】画面の見出しは筆文字
            _headerTitle = UiKit.BrushText("Title", ribbon.transform, string.Empty, 42, TextAnchor.MiddleLeft, Color.white);
            _headerTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            var titleShadow = _headerTitle.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0.12f, 0.06f, 0.45f);
            titleShadow.effectDistance = new Vector2(0f, -2f);

            var right = UiKit.HStack("Right", rect, 12, 56);
            right.anchorMin = new Vector2(1, 0.5f);
            right.anchorMax = new Vector2(1, 0.5f);
            right.pivot = new Vector2(1, 0.5f);
            right.anchoredPosition = new Vector2(-30, -4);
            right.sizeDelta = new Vector2(1100, 56);
            var rightLayout = right.GetComponent<HorizontalLayoutGroup>();
            rightLayout.childAlignment = TextAnchor.MiddleRight;
            rightLayout.childForceExpandHeight = false;
            _headerInfo = UiKit.Pill(right, string.Empty, null, out _, 25, 56);
            _headerCoins = UiKit.Pill(right, string.Empty, UiSprites.Koishi, out _, 25, 56);
            // 明るい背景の上ではすりガラスがくすむので、深い藍で塗る（見出しの札とそろえる）
            foreach (var pill in new[] { _headerInfo, _headerCoins })
            {
                var image = pill.transform.parent.GetComponent<Image>();
                image.color = new Color(UiKit.AiDeep.r, UiKit.AiDeep.g, UiKit.AiDeep.b, 0.9f);
                image.gameObject.AddComponent<UiGradient>().Set(new Color(1.35f, 1.35f, 1.35f, 1f), Color.white);
            }
            _headerCoins.color = new Color(1f, 0.92f, 0.62f);
            _header.SetActive(false);
        }

        private void BuildNavigation(RectTransform safe)
        {
            // 【2026-11 テーマ】画面の下に浮いたドック（森の緑のすりガラス）。今いる画面は生成りのカプセルが浮き上がる
            var holder = UiKit.Rect("Navigation", safe);
            holder.anchorMin = new Vector2(0, 0);
            holder.anchorMax = new Vector2(1, 0);
            holder.pivot = new Vector2(0.5f, 0);
            holder.sizeDelta = new Vector2(0, NavigationHeight);
            _navigation = holder.gameObject;

            // 【2026-11-27】深い藍のドックに麻の葉と金の縁
            var dock = UiKit.Panel("Dock", holder, new Color(UiKit.AiDeep.r, UiKit.AiDeep.g, UiKit.AiDeep.b, 0.93f));
            dock.sprite = UiSprites.Smooth;
            dock.pixelsPerUnitMultiplier = 1.15f;
            dock.gameObject.AddComponent<UiGradient>().Set(new Color(1.35f, 1.35f, 1.35f, 1f), new Color(0.8f, 0.8f, 0.8f, 1f));
            var rim = dock.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(UiKit.GoldLine.r, UiKit.GoldLine.g, UiKit.GoldLine.b, 0.85f);
            rim.effectDistance = new Vector2(2f, -2f);
            UiKit.AddShadow(dock.gameObject, 10f, 0.22f);
            UiKit.Stretch(dock.rectTransform, 40, 10, 40, 12);
            UiKit.AddPattern(dock, UiSprites.Asanoha, new Color(1f, 1f, 1f, 0.08f), 0.6f);

            var row = UiKit.HStack("Items", dock.transform, 10, NavigationHeight - 40);
            UiKit.Stretch(row, 14, 8, 14, 10);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.childForceExpandWidth = true;
            layout.childAlignment = TextAnchor.MiddleCenter;

            Sprite[] icons = { UiSprites.House, UiSprites.Sprout, UiSprites.Trophy, UiSprites.NavLeaf, UiSprites.Tree };
            for (int i = 0; i < NavigationItems.Length; i++)
            {
                var (label, screen) = NavigationItems[i];
                var target = screen;
                var item = UiKit.Panel($"Nav {label}", row, Color.white);
                item.sprite = UiSprites.Capsule;
                item.pixelsPerUnitMultiplier = 126f / (NavigationHeight - 40);
                item.raycastTarget = true;
                var lip = item.gameObject.AddComponent<Shadow>();
                lip.effectColor = new Color(0.85f, 0.65f, 0.2f, 1f);
                lip.effectDistance = new Vector2(0f, -4f);
                var button = item.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => Navigate(target));
                item.gameObject.AddComponent<ButtonPress>();
                item.gameObject.AddComponent<TapTag>().Kind = TapKind.Icon;
                var element = item.gameObject.AddComponent<LayoutElement>();
                element.preferredWidth = 300;
                element.preferredHeight = NavigationHeight - 40;

                var icon = UiKit.Rect("Icon", item.transform).gameObject.AddComponent<Image>();
                icon.sprite = icons[i];
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var iconRect = icon.rectTransform;
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                iconRect.sizeDelta = new Vector2(46, 46);
                iconRect.anchoredPosition = new Vector2(-62, 0);
                var text = UiKit.Text("Text", item.transform, $"<b>{label}</b>", 28, TextAnchor.MiddleCenter, Color.white);
                UiKit.Stretch(text.rectTransform, 60, 0, 10, 2);
                _navButtons.Add((button, icon, text));
            }

            _navigation.SetActive(false);
        }

        private void BuildDialog(RectTransform safe)
        {
            var shade = UiKit.Panel("Dialog", safe, new Color(0.04f, 0.12f, 0.08f, 0.55f), rounded: false);
            shade.raycastTarget = true;
            UiKit.Stretch(shade.rectTransform, -200, -200, -200, -200);
            _dialog = shade.gameObject;
            _dialogGroup = _dialog.AddComponent<CanvasGroup>();

            // 【2026-11 テーマ】生成りのシート + 上の縁に葉っぱのしおり
            var box = UiKit.Panel("Box", shade.transform, UiKit.Card);
            box.sprite = UiSprites.Smooth;
            box.pixelsPerUnitMultiplier = 1.1f;
            // 【2026-11-27】和紙の板に金の縁（カードとそろえる）
            if (UiSprites.CardWafu != null)
            {
                box.sprite = UiSprites.CardWafu;
                box.color = Color.white;
                box.pixelsPerUnitMultiplier = 1.0f;
            }

            var border = box.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(UiKit.GoldLine.r, UiKit.GoldLine.g, UiKit.GoldLine.b, 0.95f);
            border.effectDistance = new Vector2(2.5f, -2.5f);
            var lip = box.gameObject.AddComponent<Shadow>();
            lip.effectColor = new Color(0.62f, 0.55f, 0.38f, 0.5f);
            lip.effectDistance = new Vector2(0f, -7f);
            UiKit.AddShadow(box.gameObject, 22f, 0.22f);
            _dialogBox = box.rectTransform;
            _dialogBox.sizeDelta = new Vector2(940, 440);

            // 上の縁に藍の帯（麻の葉）
            var band = UiKit.Panel("Band", box.transform, UiKit.AiDeep, rounded: false);
            band.rectTransform.anchorMin = new Vector2(0f, 1f);
            band.rectTransform.anchorMax = new Vector2(1f, 1f);
            band.rectTransform.pivot = new Vector2(0.5f, 1f);
            band.rectTransform.offsetMin = new Vector2(14f, -30f);
            band.rectTransform.offsetMax = new Vector2(-14f, -14f);
            UiKit.AddPattern(band, UiSprites.Asanoha, new Color(1f, 1f, 1f, 0.14f), 0.4f);

            var badge = UiKit.Panel("Badge", box.transform, UiKit.AiDeep);
            badge.sprite = UiSprites.Circle;
            var badgeRect = badge.rectTransform;
            badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0.5f, 1f);
            badgeRect.sizeDelta = new Vector2(84, 84);
            badgeRect.anchoredPosition = new Vector2(0, 0);
            var badgeRim = badge.gameObject.AddComponent<Outline>();
            badgeRim.effectColor = UiKit.GoldLine;
            badgeRim.effectDistance = new Vector2(4f, -4f);
            var badgeIcon = UiKit.Rect("Icon", badge.transform).gameObject.AddComponent<Image>();
            badgeIcon.sprite = UiSprites.NavLeaf;
            badgeIcon.color = UiKit.Gold;
            badgeIcon.preserveAspect = true;
            badgeIcon.raycastTarget = false;
            UiKit.Stretch(badgeIcon.rectTransform, 20, 20, 20, 20);

            _dialogText = UiKit.Text("Message", box.transform, string.Empty, 32, TextAnchor.MiddleCenter);
            UiKit.Stretch(_dialogText.rectTransform, 56, 60, 56, 140);

            var buttons = UiKit.HStack("Buttons", box.transform, 30, 84);
            buttons.anchorMin = new Vector2(0.5f, 0);
            buttons.anchorMax = new Vector2(0.5f, 0);
            buttons.pivot = new Vector2(0.5f, 0);
            buttons.anchoredPosition = new Vector2(0, 40);
            buttons.sizeDelta = new Vector2(640, 84);
            buttons.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            _dialogCancel = UiKit.Button(buttons, "やめる", () => _dialog.SetActive(false), UiKit.Muted, 290, 84);
            _dialogOk = UiKit.Button(buttons, "実行する", PressDialogOk, UiKit.Accent, 290, 84);
            _dialog.SetActive(false);
        }

        private void BuildToast(RectTransform safe)
        {
            // 【2026-11 テーマ】森の緑のすりガラスのカプセル + 左に金の点
            var box = UiKit.Panel("Toast", safe, new Color(0.07f, 0.2f, 0.14f, 0.92f));
            box.sprite = UiSprites.Capsule;
            box.pixelsPerUnitMultiplier = 126f / 76f;
            UiKit.AddShadow(box.gameObject, 8f, 0.2f);
            var rect = box.rectTransform;
            _toastRect = rect;
            // 画面上部（見出しの下）に出す。下に出すと各画面の決定ボタンに重なる
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0, -ToastTop);
            rect.sizeDelta = new Vector2(1300, 76);
            var dot = UiKit.Rect("Dot", rect).gameObject.AddComponent<Image>();
            dot.sprite = UiSprites.Circle;
            dot.color = UiKit.Gold;
            dot.raycastTarget = false;
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            dot.rectTransform.sizeDelta = new Vector2(16, 16);
            dot.rectTransform.anchoredPosition = new Vector2(40, 0);
            _toast = UiKit.Text("Text", rect, string.Empty, 30, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(_toast.rectTransform, 60, 0, 40, 0);
            _toastBox = box.gameObject;
            _toastBox.SetActive(false);
        }

        /// <summary>選択中の個体（いなければ先頭の現役）。</summary>
        public CharacterState SelectedCharacter
        {
            get
            {
                var s = GameServices.Instance;
                if (s?.Session == null) return null;
                var c = s.Settings.SelectedCharacterId != null ? s.Session.Roster.Find(s.Settings.SelectedCharacterId) : null;
                if (c != null && c.IsActive) return c;
                return s.Session.Roster.Active.Count > 0 ? s.Session.Roster.Active[0] : null;
            }
        }
    }
}

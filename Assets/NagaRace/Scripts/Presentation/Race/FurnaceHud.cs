using System;
using System.Collections.Generic;
using NagaRace.Domain.Race;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// 葉脈炉ボタン（左下の丸いボタン。脈打つ）と、炉の予算ゲージ「葉脈の光」（区切り付き）・OVER FLOW 表示（03 §7 下部【Q-15】）。
    /// H-02: 炉の状態は色と短い文字だけで 0.5 秒以内に判別できるようにする。
    /// 演出は画面中央を塞がない（03 §7「葉脈炉起動」）。
    /// </summary>
    public sealed class FurnaceHud : MonoBehaviour
    {
        private const int Segments = 5;
        private static readonly Color ReadyColor = new Color(0.93f, 0.3f, 0.16f);
        private static readonly Color DisabledColor = new Color(0.55f, 0.58f, 0.6f);
        private static readonly Color IgnitionColor = new Color(1f, 0.78f, 0.2f);
        private static readonly Color SafeColor = new Color(1f, 0.58f, 0.12f);
        private static readonly Color RiskColor = new Color(0.95f, 0.12f, 0.1f);
        private static readonly Color CooldownColor = new Color(0.36f, 0.55f, 0.66f);
        private static readonly Color BrokenColor = new Color(0.32f, 0.12f, 0.1f);
        // 後ろを流れるキャラや水しぶきが透けて文字が読みにくくならない濃さ
        private static readonly Color Glass = new Color(0.04f, 0.1f, 0.13f, 0.74f);

        private RectTransform _buttonRoot;
        /// <summary>脈打つ部分（丸と炎）。文字の帯は拡大縮小しない（にじまないように）。</summary>
        private RectTransform _pulse;
        private Image _buttonImage;
        private Image _glow;
        private Image _cooldownFill;
        private Image _flame;
        private Text _buttonText;
        private Text _countdownText;
        private Text _overflowText;
        private Text _autoBadge;
        private Text _gaugeLabel;
        private readonly List<Image> _segmentFills = new List<Image>();
        private float _cooldownMax;

        public event Action FurnacePressed;

        /// <summary>現在のボタン表示（テスト用）。</summary>
        public string ButtonLabel => _buttonText != null ? _buttonText.text : string.Empty;
        public Color ButtonColor => _buttonImage != null ? _buttonImage.color : Color.clear;

        public void Build(Transform safeRoot, Font font)
        {
            var corner = Vector2.zero;
            var center = new Vector2(0.5f, 0.5f);

            // ---- 葉脈炉ボタン ----
            _buttonRoot = UiFactory.Rect("FurnaceButton", safeRoot, corner, corner, new Vector2(40f, 40f), new Vector2(190f, 190f));
            _pulse = UiFactory.Rect("Pulse", _buttonRoot, center, center, Vector2.zero, new Vector2(190f, 190f));
            _glow = Circle("Glow", _pulse, 290f, new Color(1f, 0.6f, 0.2f, 0.5f), UiSprites.SoftCircle);
            bool art = UiSprites.FurnaceRing != null && UiSprites.FurnaceCore != null;
            if (art)
            {
                // 金属の輪（ボルト付き）＋つやのある赤い玉＋炎の葉の印（race_ui_design.png ⑥）
                _buttonImage = Circle("Face", _pulse, 204f, DisabledColor, UiSprites.FurnaceCore);
                _cooldownFill = Circle("Cooldown", _pulse, 150f, new Color(0f, 0.08f, 0.15f, 0.55f), UiSprites.Circle);
                Circle("Ring", _pulse, 204f, Color.white, UiSprites.FurnaceRing);
                if (UiSprites.FurnaceGloss != null) Circle("Gloss", _pulse, 204f, Color.white, UiSprites.FurnaceGloss);
            }
            else
            {
                Circle("Frame", _pulse, 190f, new Color(0.45f, 0.14f, 0.06f), UiSprites.Circle);
                Circle("Rim", _pulse, 186f, new Color(1f, 0.8f, 0.32f), UiSprites.Ring);
                _buttonImage = Circle("Face", _pulse, 152f, DisabledColor, UiSprites.Circle);
                _buttonImage.gameObject.AddComponent<UiGradient>().Set(new Color(1f, 1f, 1f), new Color(0.72f, 0.72f, 0.72f));
                _cooldownFill = Circle("Cooldown", _pulse, 152f, new Color(0f, 0.08f, 0.15f, 0.55f), UiSprites.Circle);
            }

            _cooldownFill.type = Image.Type.Filled;
            _cooldownFill.fillMethod = Image.FillMethod.Radial360;
            _cooldownFill.fillOrigin = (int)Image.Origin360.Top;
            _cooldownFill.fillClockwise = false;
            _cooldownFill.fillAmount = 0f;
            if (art && UiSprites.FurnaceEmblem != null)
            {
                _flame = Circle("Flame", _pulse, 112f, Color.white, UiSprites.FurnaceEmblem);
                _flame.rectTransform.anchoredPosition = new Vector2(0f, 14f);
            }
            else
            {
                _flame = Circle("Flame", _pulse, 100f, Color.white, UiSprites.Flame);
                _flame.rectTransform.anchoredPosition = new Vector2(0f, 16f);
                _flame.gameObject.AddComponent<UiGradient>().Set(new Color(1f, 0.95f, 0.55f), new Color(1f, 0.55f, 0.1f));
            }

            var ribbon = UiFactory.Panel("Ribbon", _buttonRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 26f), new Vector2(150f, 46f), new Color(0.55f, 0.08f, 0.06f));
            if (UiSprites.FurnacePlate != null)
            {
                // 赤いリボンに金の縁の札
                ribbon.sprite = UiSprites.FurnacePlate;
                ribbon.color = Color.white;
                ribbon.pixelsPerUnitMultiplier = 1.6f;
                ribbon.rectTransform.sizeDelta = new Vector2(164f, 50f);
                ribbon.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.35f);
            }
            else
            {
                ribbon.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.8f, 0.32f);
            }

            _buttonText = UiFactory.Label("Label", ribbon.transform, font, 30, TextAnchor.MiddleCenter, center, center, new Vector2(0f, 1f), new Vector2(150f, 46f), Color.white);
            UnityEngine.Object.Destroy(_buttonText.GetComponent<Outline>());

            var key = UiFactory.Panel("Key", _buttonRoot, center, center, new Vector2(-70f, 100f), new Vector2(78f, 30f), new Color(0.08f, 0.1f, 0.12f, 0.85f));
            UiFactory.Label("KeyLabel", key.transform, font, 17, TextAnchor.MiddleCenter, center, center, Vector2.zero, new Vector2(78f, 30f), Color.white).text = "<b>Space</b>";

            _autoBadge = UiFactory.Label("Auto", _buttonRoot, font, 22, TextAnchor.LowerCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(220f, 30f), Color.white);

            var image = _buttonRoot.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = true;
            var button = _buttonRoot.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => FurnacePressed?.Invoke());

            // ---- 葉脈の光（炉の予算）。秒数は出さず、光の区切りで見せる（03 §7【Q-15】） ----
            var gauge = UiFactory.Panel("LeafGauge", safeRoot, corner, corner, new Vector2(246f, 52f), new Vector2(436f, 72f), Glass);
            _gaugeLabel = UiFactory.Label("LeafLabel", gauge.transform, font, 28, TextAnchor.LowerLeft, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(8f, 4f), new Vector2(320f, 38f), Color.white);
            var leaf = UiFactory.Rect("LeafIcon", gauge.transform, new Vector2(0f, 0.5f), center, new Vector2(40f, 0f), new Vector2(58f, 58f)).gameObject.AddComponent<Image>();
            leaf.sprite = UiSprites.NavLeaf;
            leaf.color = new Color(0.4f, 0.85f, 0.35f);
            leaf.raycastTarget = false;
            leaf.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            for (int i = 0; i < Segments; i++)
            {
                float x = 80f + i * 68f;
                var back = UiFactory.Panel($"Seg{i}", gauge.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(60f, 34f), new Color(1f, 1f, 1f, 0.16f));
                var fill = UiFactory.Rect("Fill", back.transform, center, center, Vector2.zero, new Vector2(60f, 34f)).gameObject.AddComponent<Image>();
                fill.sprite = UiSprites.RoundedSmall;
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.raycastTarget = false;
                fill.color = SegmentColor(i, false);
                _segmentFills.Add(fill);
            }

            // 予算の残り・OVER FLOW（ゲージの上）
            _countdownText = UiFactory.Label("Countdown", safeRoot, font, 42, TextAnchor.LowerLeft, corner, corner, new Vector2(252f, 166f), new Vector2(420f, 60f), Color.white);
            _overflowText = UiFactory.Label("Overflow", safeRoot, font, 54, TextAnchor.LowerLeft, corner, corner, new Vector2(252f, 214f), new Vector2(460f, 64f), RiskColor);
            var outline = _overflowText.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(2.5f, -2.5f);
            _overflowText.text = "<b>OVER FLOW</b>";
        }

        /// <param name="pulsePeak">炉ボタンの脈の頂点（今押すとぴったり始動）。</param>
        /// <param name="cooldownIfReleased">今止めたときの冷却秒数（稼働中だけ使う。04 §8.1）。</param>
        public void Refresh(RacerState racer, bool canActivate, bool pulsePeak, double cooldownIfReleased = -1)
        {
            float ratio = racer.FurnaceBudgetSeconds > 0 ? Mathf.Clamp01((float)(racer.BudgetRemainingSeconds / racer.FurnaceBudgetSeconds)) : 0f;
            for (int i = 0; i < _segmentFills.Count; i++)
            {
                _segmentFills[i].fillAmount = Mathf.Clamp01(ratio * Segments - i);
                _segmentFills[i].color = SegmentColor(i, racer.IsHotStart);
            }

            _gaugeLabel.text = racer.IsHotStart ? "<b>葉脈の光</b> <size=22>（熱い）</size>" : "<b>葉脈の光</b>";
            _autoBadge.text = racer.AutoControl ? "<b>おまかせ中</b>" : string.Empty;

            bool flash = Mathf.Repeat(Time.unscaledTime * 6f, 1f) < 0.5f;
            _overflowText.gameObject.SetActive(racer.FurnacePhase == FurnacePhase.ActiveRisk && flash);
            _countdownText.text = string.Empty;

            // 脈: 押せるときはゆっくり膨らみ、頂点（ぴったり始動）で強く光る
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f);
            float glow = 0f;
            float scale = 1f;
            bool cooling = racer.FurnacePhase == FurnacePhase.Cooldown;
            if (cooling) _cooldownMax = Mathf.Max(_cooldownMax, (float)racer.FurnaceCooldownRemaining);
            else _cooldownMax = 0f;
            _cooldownFill.fillAmount = cooling && _cooldownMax > 0f ? Mathf.Clamp01((float)racer.FurnaceCooldownRemaining / _cooldownMax) : 0f;

            switch (racer.FurnacePhase)
            {
                case FurnacePhase.Ready:
                    if (!canActivate) SetButton("待機", DisabledColor);
                    else if (racer.BudgetRemainingSeconds <= 0)
                    {
                        SetButton("始動 <size=18>光なし</size>", RiskColor * 0.8f);
                        glow = 0.25f;
                    }
                    else
                    {
                        SetButton("始動", pulsePeak ? Color.Lerp(ReadyColor, Color.white, 0.4f) : ReadyColor);
                        glow = pulsePeak ? 1f : 0.25f + 0.35f * beat;
                        scale = pulsePeak ? 1.08f : 1f + 0.03f * beat;
                    }

                    break;
                case FurnacePhase.Ignition:
                    SetButton("点火…", IgnitionColor);
                    glow = 0.8f;
                    break;
                case FurnacePhase.ActiveSafe:
                    SetButton("解除", SafeColor);
                    glow = 0.7f + 0.2f * beat;
                    if (racer.PerfectIgnition && racer.FurnaceActiveSeconds < 0.6)
                    {
                        _countdownText.text = "<b>ぴったり！</b>";
                        _countdownText.color = new Color(1f, 0.95f, 0.5f);
                    }
                    else
                    {
                        ShowCooldownHint(cooldownIfReleased);
                    }

                    break;
                case FurnacePhase.ActiveRisk:
                    SetButton("解除！", flash ? RiskColor : RiskColor * 0.7f);
                    glow = flash ? 1f : 0.6f;
                    scale = flash ? 1.06f : 1f;
                    ShowCooldownHint(cooldownIfReleased);
                    break;
                case FurnacePhase.Cooldown:
                    SetButton($"冷却 {racer.FurnaceCooldownRemaining:0.0}", CooldownColor);
                    break;
                case FurnacePhase.Broken:
                    SetButton("故障", BrokenColor);
                    break;
            }

            var glowColor = racer.FurnacePhase == FurnacePhase.ActiveRisk ? new Color(1f, 0.2f, 0.1f) : new Color(1f, 0.7f, 0.25f);
            glowColor.a = glow * 0.75f;
            _glow.color = glowColor;
            _flame.color = racer.FurnacePhase == FurnacePhase.Cooldown || racer.FurnacePhase == FurnacePhase.Broken || !canActivate && racer.FurnacePhase == FurnacePhase.Ready
                ? new Color(0.75f, 0.75f, 0.75f, 0.7f)
                : Color.white;
            _pulse.localScale = Vector3.one * scale;
        }

        /// <summary>稼働中: 今止めたときの冷却秒数を出す（小出しに使うと冷却が短い: 04 §8.1）。</summary>
        private void ShowCooldownHint(double seconds)
        {
            if (seconds < 0) return;
            _countdownText.text = $"<size=22>止めると冷却 {seconds:0.0}秒</size>";
            _countdownText.color = seconds >= 5.0 ? new Color(1f, 0.6f, 0.45f) : new Color(0.75f, 0.95f, 1f);
        }

        private void SetButton(string label, Color color)
        {
            _buttonText.text = label;
            _buttonImage.color = color;
        }

        /// <summary>区切りの色（左の緑 → 右の水色。熱いスタートはオレンジ）。</summary>
        private static Color SegmentColor(int index, bool hot)
        {
            float t = index / (float)(Segments - 1);
            return hot
                ? Color.Lerp(new Color(1f, 0.75f, 0.25f), new Color(1f, 0.4f, 0.2f), t)
                : Color.Lerp(new Color(0.4f, 0.88f, 0.35f), new Color(0.3f, 0.8f, 0.98f), t);
        }

        private static Image Circle(string name, Transform parent, float size, Color color, Sprite sprite)
        {
            var center = new Vector2(0.5f, 0.5f);
            var image = UiFactory.Rect(name, parent, center, center, Vector2.zero, new Vector2(size, size)).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}

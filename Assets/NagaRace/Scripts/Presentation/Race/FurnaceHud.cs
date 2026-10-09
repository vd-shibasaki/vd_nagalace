using System;
using NagaRace.Domain.Race;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// 炉の予算ゲージ（葉脈の光）・葉脈炉ボタン（脈）・OVER FLOW 表示（03 §7 下部【Q-15】）。
    /// H-02: 炉の状態は色と短い文字だけで 0.5 秒以内に判別できるようにする。
    /// 演出は画面中央を塞がない（03 §7「葉脈炉起動」）。
    /// </summary>
    public sealed class FurnaceHud : MonoBehaviour
    {
        private static readonly Color GaugeColor = new Color(0.3f, 0.75f, 0.4f);
        private static readonly Color ReadyColor = new Color(0.25f, 0.68f, 0.35f);
        private static readonly Color DisabledColor = new Color(0.62f, 0.67f, 0.65f);
        private static readonly Color Dark = new Color(0.18f, 0.24f, 0.21f);
        private static readonly Color IgnitionColor = new Color(1f, 0.85f, 0.25f);
        private static readonly Color SafeColor = new Color(1f, 0.6f, 0.15f);
        private static readonly Color RiskColor = new Color(0.95f, 0.15f, 0.12f);
        private static readonly Color CooldownColor = new Color(0.45f, 0.6f, 0.55f);
        private static readonly Color BrokenColor = new Color(0.35f, 0.12f, 0.1f);

        private Image _durabilityFill;
        private Text _durabilityText;
        private Image _gaugeFill;
        private Text _gaugeText;
        private Image _buttonImage;
        private Text _buttonText;
        private Text _countdownText;
        private Text _overflowText;
        private Text _autoBadge;
        private float _gaugeWidth;

        public event Action FurnacePressed;

        /// <summary>現在のボタン表示（テスト用）。</summary>
        public string ButtonLabel => _buttonText != null ? _buttonText.text : string.Empty;
        public Color ButtonColor => _buttonImage != null ? _buttonImage.color : Color.clear;

        public void Build(Transform safeRoot, Font font)
        {
            var bottom = new Vector2(0.5f, 0f);

            // 炉の予算（葉脈の光）。秒数は出さず、光の量で見せる（03 §7【Q-15】）
            _gaugeWidth = 520f;
            var gaugeBack = UiFactory.Panel("LeafGauge", safeRoot, bottom, bottom, new Vector2(-150f, 40f), new Vector2(_gaugeWidth, 30f), new Color(1f, 1f, 1f, 0.9f));
            gaugeBack.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0.15f, 0.05f, 0.25f);
            _gaugeFill = UiFactory.Panel("Fill", gaugeBack.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 30f), GaugeColor);
            _gaugeText = UiFactory.Label("LeafLabel", gaugeBack.transform, font, 26, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 4f), new Vector2(300f, 34f), Color.white);

            // 耐久（03 §7 下部）
            var durabilityBack = UiFactory.Panel("Durability", safeRoot, bottom, bottom, new Vector2(-150f, 8f), new Vector2(_gaugeWidth, 14f), new Color(1f, 1f, 1f, 0.9f));
            _durabilityFill = UiFactory.Panel("Fill", durabilityBack.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(_gaugeWidth, 14f), new Color(0.95f, 0.4f, 0.4f));
            _durabilityText = UiFactory.Label("DurabilityLabel", durabilityBack.transform, font, 18, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(200f, 20f), Dark);

            // 葉脈炉ボタン（タップ / クリック）
            _buttonImage = UiFactory.Panel("FurnaceButton", safeRoot, bottom, bottom, new Vector2(240f, 24f), new Vector2(240f, 110f), DisabledColor);
            _buttonImage.raycastTarget = true;
            var button = _buttonImage.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => FurnacePressed?.Invoke());
            _buttonText = UiFactory.Label("Label", _buttonImage.transform, font, 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 100f), Color.white);
            _autoBadge = UiFactory.Label("Auto", _buttonImage.transform, font, 20, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(230f, 26f), new Color(1f, 1f, 1f, 0.85f));

            // 臨界カウント（ボタンの上）
            _countdownText = UiFactory.Label("Countdown", safeRoot, font, 42, TextAnchor.LowerCenter, bottom, bottom, new Vector2(240f, 140f), new Vector2(360f, 60f), Color.white);
            _overflowText = UiFactory.Label("Overflow", safeRoot, font, 48, TextAnchor.LowerCenter, bottom, bottom, new Vector2(240f, 196f), new Vector2(420f, 60f), RiskColor);
            _overflowText.text = "<b>OVER FLOW</b>";
        }

        /// <param name="pulsePeak">炉ボタンの脈の頂点（今押すとぴったり始動）。</param>
        public void Refresh(RacerState racer, bool canActivate, bool pulsePeak)
        {
            float ratio = racer.FurnaceBudgetSeconds > 0 ? Mathf.Clamp01((float)(racer.BudgetRemainingSeconds / racer.FurnaceBudgetSeconds)) : 0f;
            _gaugeFill.rectTransform.sizeDelta = new Vector2(_gaugeWidth * ratio, 30f);
            _gaugeFill.color = racer.IsHotStart ? new Color(0.95f, 0.45f, 0.25f) : GaugeColor;
            _gaugeText.text = racer.IsHotStart ? "葉脈の光 <b>（熱い）</b>" : "葉脈の光";
            float durabilityRatio = Mathf.Clamp01((float)(racer.CurrentDurability / racer.Entrant.MaxDurability));
            _durabilityFill.rectTransform.sizeDelta = new Vector2(_gaugeWidth * durabilityRatio, 14f);
            _durabilityFill.color = durabilityRatio < 0.2f ? new Color(1f, 0.15f, 0.1f) : (durabilityRatio < 0.4f ? new Color(1f, 0.6f, 0.2f) : new Color(0.95f, 0.45f, 0.45f));
            _durabilityText.text = $"耐久 {racer.CurrentDurability:0}/{racer.Entrant.MaxDurability}";
            _autoBadge.text = racer.AutoControl ? "おまかせ中" : string.Empty;

            bool flash = Mathf.Repeat(Time.unscaledTime * 6f, 1f) < 0.5f;
            _overflowText.gameObject.SetActive(racer.FurnacePhase == FurnacePhase.ActiveRisk && flash);
            _countdownText.text = string.Empty;

            switch (racer.FurnacePhase)
            {
                case FurnacePhase.Ready:
                    if (!canActivate) SetButton("待機", DisabledColor);
                    else if (racer.BudgetRemainingSeconds <= 0) SetButton("始動\n<size=22>光なし</size>", RiskColor * 0.8f);
                    else SetButton("葉脈炉\n<b>始動</b>", pulsePeak ? Color.Lerp(ReadyColor, Color.white, 0.45f) : ReadyColor);
                    break;
                case FurnacePhase.Ignition:
                    SetButton("点火…", IgnitionColor);
                    break;
                case FurnacePhase.ActiveSafe:
                    SetButton("<b>解除</b>", SafeColor);
                    if (racer.PerfectIgnition && racer.FurnaceActiveSeconds < 0.6)
                    {
                        _countdownText.text = "<b>ぴったり！</b>";
                        _countdownText.color = new Color(1f, 0.95f, 0.5f);
                    }
                    break;
                case FurnacePhase.ActiveRisk:
                    SetButton("<b>解除！</b>", flash ? RiskColor : RiskColor * 0.7f);
                    break;
                case FurnacePhase.Cooldown:
                    SetButton($"冷却\n{racer.FurnaceCooldownRemaining:0.0}秒", CooldownColor);
                    break;
                case FurnacePhase.Broken:
                    SetButton("故障", BrokenColor);
                    break;
            }
        }

        private void SetButton(string label, Color color)
        {
            _buttonText.text = label;
            _buttonImage.color = color;
        }
    }
}

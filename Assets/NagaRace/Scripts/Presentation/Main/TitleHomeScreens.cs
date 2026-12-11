using System;
using NagaRace.Domain.Characters;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Main
{
    /// <summary>SC-02 Title。</summary>
    public sealed class TitleScreen : UiScreen
    {
        private Button _continue;

        public TitleScreen(MainUi ui) : base(ui)
        {
        }

        public override string Title => "タイトル";
        public override bool ShowBack => false;
        public override bool ShowHeader => false;
        public override bool ShowNavigation => false;

        /// <summary>タイトルは無地の背景を出さず、川辺の拠点（3D）と葉っぱたちを見せる（art_reference のホーム画面）。</summary>
        public override bool ShowBackground => false;

        protected override void OnBuild(RectTransform root)
        {
            // 文字を読みやすくする上下のかげり（景色は見せたまま）
            var top = UiKit.Panel("TopShade", root, Color.white, rounded: false);
            top.rectTransform.anchorMin = new Vector2(0f, 0.55f);
            top.rectTransform.anchorMax = new Vector2(1f, 1f);
            top.rectTransform.offsetMin = new Vector2(-60f, 0f);
            top.rectTransform.offsetMax = new Vector2(60f, 40f);
            top.gameObject.AddComponent<UiGradient>().Set(new Color(0.85f, 0.95f, 1f, 0.55f), new Color(0.85f, 0.95f, 1f, 0f));
            var bottom = UiKit.Panel("BottomShade", root, Color.white, rounded: false);
            bottom.rectTransform.anchorMin = new Vector2(0f, 0f);
            bottom.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            bottom.rectTransform.offsetMin = new Vector2(-60f, -40f);
            bottom.rectTransform.offsetMax = new Vector2(60f, 0f);
            bottom.gameObject.AddComponent<UiGradient>().Set(new Color(0.02f, 0.12f, 0.08f, 0f), new Color(0.02f, 0.12f, 0.08f, 0.5f));

            // ロゴ: 白い太字に青の太い縁と影（art_reference のロゴ）。左上に主人公の葉っぱ
            var logoRoot = UiKit.Rect("Logo", root);
            logoRoot.anchorMin = logoRoot.anchorMax = new Vector2(0.5f, 1f);
            logoRoot.pivot = new Vector2(0.5f, 1f);
            logoRoot.anchoredPosition = new Vector2(0f, -24f);
            // 葉っぱたち（3D）が並ぶ池の上にかからないよう、ロゴのまとまりは低めに
            logoRoot.sizeDelta = new Vector2(1100f, 330f);
            var ink = new Color(0.1f, 0.36f, 0.72f);
            if (UiSprites.Logo != null)
            {
                // ロゴの絵（青い文字に白の太縁と紺の縁取り、葉っぱの濁点、水しぶき。Tools/make_ui_art.py）
                var image = UiKit.Rect("Title", logoRoot).gameObject.AddComponent<Image>();
                image.sprite = UiSprites.Logo;
                image.preserveAspect = true;
                image.raycastTarget = false;
                UiKit.Stretch(image.rectTransform, -150, -40, -150, 96);
            }
            else
            {
                var logo = UiKit.Text("Title", logoRoot, "<b>ながレース</b>", 190, TextAnchor.MiddleCenter, Color.white);
                UiKit.Stretch(logo.rectTransform, 0, 0, 0, 120);
                logo.horizontalOverflow = HorizontalWrapMode.Overflow;
                logo.gameObject.AddComponent<UiGradient>().Set(Color.white, new Color(0.86f, 0.96f, 1f));
                foreach (var d in new[] { new Vector2(6f, -6f), new Vector2(-6f, 6f), new Vector2(6f, 6f), new Vector2(-6f, -6f) })
                {
                    var outline = logo.gameObject.AddComponent<Outline>();
                    outline.effectColor = ink;
                    outline.effectDistance = d;
                }

                var drop = logo.gameObject.AddComponent<Shadow>();
                drop.effectColor = new Color(0.02f, 0.12f, 0.3f, 0.45f);
                drop.effectDistance = new Vector2(6f, -14f);
            }

            if (UiSprites.Logo == null)
            {
                var hero = UiKit.LeafIcon(logoRoot, "maple", 170);
                var heroRect = hero.rectTransform;
                heroRect.anchorMin = heroRect.anchorMax = new Vector2(0f, 1f);
                heroRect.anchoredPosition = new Vector2(-30f, -40f);
                heroRect.localRotation = Quaternion.Euler(0f, 0f, 14f);
            }

            // 英字のサブタイトルと、ひとことの帯
            var english = UiKit.Text("English", logoRoot, "<b>N A G A R E   R A C E</b>", 40, TextAnchor.MiddleCenter, ink);
            english.rectTransform.anchorMin = new Vector2(0f, 0f);
            english.rectTransform.anchorMax = new Vector2(1f, 0f);
            english.rectTransform.offsetMin = new Vector2(0f, 64f);
            english.rectTransform.offsetMax = new Vector2(0f, 120f);
            // 【2026-11-27】ひとことは深い藍の札（麻の葉・金の縁・両端に朱の菱）に筆文字
            var ribbon = UiKit.Panel("Ribbon", logoRoot, UiKit.AiDeep);
            ribbon.sprite = UiSprites.Smooth;
            ribbon.pixelsPerUnitMultiplier = 5f;
            ribbon.rectTransform.anchorMin = ribbon.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            ribbon.rectTransform.sizeDelta = new Vector2(660f, 62f);
            ribbon.rectTransform.anchoredPosition = new Vector2(0f, 26f);
            ribbon.gameObject.AddComponent<UiGradient>().Set(new Color(1.45f, 1.45f, 1.45f, 1f), Color.white);
            var ribbonRim = ribbon.gameObject.AddComponent<Outline>();
            ribbonRim.effectColor = UiKit.GoldLine;
            ribbonRim.effectDistance = new Vector2(2.5f, -2.5f);
            UiKit.AddShadow(ribbon.gameObject, 6f, 0.3f);
            UiKit.AddPattern(ribbon, UiSprites.Asanoha, new Color(1f, 1f, 1f, 0.12f), 0.5f);
            foreach (float x in new[] { 0.06f, 0.94f })
            {
                var diamond = UiKit.Panel("Diamond", ribbon.transform, UiKit.GoldLine, rounded: false);
                diamond.rectTransform.anchorMin = diamond.rectTransform.anchorMax = new Vector2(x, 0.5f);
                diamond.rectTransform.sizeDelta = new Vector2(20f, 20f);
                diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var fill = UiKit.Panel("Fill", diamond.transform, UiKit.Shu, rounded: false);
                UiKit.Stretch(fill.rectTransform, 3f, 3f, 3f, 3f);
            }

            var tagline = UiKit.BrushText("Tagline", ribbon.transform, "小さな流れの、大きな物語。", 34, TextAnchor.MiddleCenter, Color.white);
            UiKit.Stretch(tagline.rectTransform, 0, 0, 0, 4);
            tagline.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0.05f, 0.45f);

            // ボタン（下の中央）
            var stack = UiKit.VStack("Buttons", root, 22);
            stack.anchorMin = stack.anchorMax = new Vector2(0.5f, 0f);
            stack.pivot = new Vector2(0.5f, 0f);
            stack.anchoredPosition = new Vector2(0f, 70f);
            stack.sizeDelta = new Vector2(560f, 230f);
            var layout = stack.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.LowerCenter;
            layout.childForceExpandWidth = false;
            UiKit.StartButton(stack, "はじめから", NewGame, 540, 104);
            // 【2026-11-27】「つづきから」は生成りのボタン（金の縁）。決定の金のボタン「はじめから」と並べて、差をはっきりさせる
            _continue = UiKit.Button(stack, "つづきから", Continue, UiKit.Muted, 540, 90, 38);
        }

        public override void OnShow()
        {
            _continue.interactable = Services.Save.HasSave;
        }

        public void NewGame()
        {
            if (Services.Save.HasSave)
            {
                Ui.Confirm("いまのセーブデータを消して、はじめから遊びますか？", StartNew, "はじめから", danger: true);
            }
            else
            {
                StartNew();
            }
        }

        public void Continue()
        {
            var result = Services.Continue();
            if (!result.Success)
            {
                Ui.Notify($"セーブデータを読めませんでした。\n{result.Error}");
                return;
            }

            if (result.Error != null) Ui.Toast("バックアップから復元しました");
            Services.Log("continue", ("characters", Services.Session.Roster.Active.Count));
            Ui.ShowRoot<HomeScreen>();
        }

        private void StartNew()
        {
            Services.StartNewGame((ulong)DateTime.UtcNow.Ticks);
            Services.Log("new_game");
            // 歓迎のあとでホームの説明を出す（ダイアログは1つずつ）
            Ui.Notify("川辺の拠点に、3枚の若葉がやってきた。\n\n育てて、流して、最高峰 MOST HIGHER RIVER を目指そう。", () => Tutorial.ShowOnce(Ui, "home"));
            Ui.ShowRoot<HomeScreen>();
        }
    }
}

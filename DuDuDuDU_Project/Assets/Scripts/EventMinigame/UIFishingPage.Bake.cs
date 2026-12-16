using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Mission;
using OJ.UI;

namespace OJ.EventMinigame
{
    /// <summary>
    /// 낚시 화면 굽기. <b>좌표는 아트 PSD(<c>Art/0PSD/낚시.psd</c>)의 것을 그대로 옮겼다</b> —
    /// <see cref="At"/> 가 PSD 좌상단 좌표(1080x1920)를 화면 가운데 기준으로 바꾼다. 가운데 정렬 요소는 x 를 540 으로 맞췄다.
    /// 그림 배율도 시안 그대로다(배경 4배, 낚싯대 8배, 찌 4배, 판정 글자 2배, 버튼 4배, 물고기 7배·도감 2배 —
    /// 도감은 메모에 2.5배라 적혔지만 PSD 레이어가 2배이고, 2.5배면 상어·청새치가 칸을 넘는다).
    /// </summary>
    public sealed partial class UIFishingPage
    {
        private const string Art = "EventMinigame/Fishing/";

        private static readonly string[] FishArt =
        {
            "Fish_01_Clownfish", "Fish_02_Yellow_tang", "Fish_03_Chub_mackerel",
            "Fish_04_Spiny_pufferfish", "Fish_05_Greenling", "Fish_06_Horse_mackerel",
            "Fish_7_Blue_tang", "Fish_8_Flounder", "Fish_9_Moray_eel",
            "Fish_10_Blue_marlin", "Fish_11_Lionfish", "Fish_12_Shark",
        };

        /// <summary>도감 칸의 등급별 슬롯 그림: 일반(회보라) / 희귀(파랑) / 영웅(보라) / 전설(빨강).</summary>
        private static readonly string[] CodexSlots =
        {
            "ItemSlot/Itme_Slot_0", "ItemSlot/Itme_Slot_2", "ItemSlot/Itme_Slot_3", "ItemSlot/Itme_Slot_4",
        };

        private static Vector2 At(float x, float y)
        {
            return UIMissionUIFactory.Pos(x, y);
        }

        private static Color Hex(int rgb)
        {
            return UIMissionUIFactory.Hex(rgb);
        }

        private static Image Picture(Transform parent, string name, string path, Vector2 size, Vector2 position)
        {
            return UIMissionUIFactory.Picture(parent, name, path, size, position);
        }

        private static TMP_Text Text(Transform parent, string name, string text, float size, Color color,
            Vector2 boxSize, Vector2 position, TMP_FontAsset font)
        {
            TMP_Text label = UIMissionUIFactory.CreateText(name, parent, text, size, TextAlignmentOptions.Center, color, font);
            UIMissionUIFactory.SetRect(label.rectTransform, boxSize, position);
            return label;
        }

        private static Sprite[] Load(params string[] names)
        {
            var sprites = new Sprite[names.Length];
            for (int i = 0; i < names.Length; i++)
                sprites[i] = UIMissionUIFactory.LoadSprite(Art + names[i]);
            return sprites;
        }

        /// <summary>그림을 누르는 버튼. 꺼지면 어둡게 눌린다. 투명 여백은 <paramref name="padding"/> 만큼 누름에서 뺀다.</summary>
        private static Button PictureButton(Image image, float padding, bool dimWhenDisabled)
        {
            Button button = UIMissionUIFactory.SpriteButton(image);
            image.raycastPadding = new Vector4(padding, padding, padding, padding);

            if (dimWhenDisabled)
            {
                ColorBlock colors = button.colors;
                colors.disabledColor = UIEventMinigameFactory.DisabledTint;
                button.colors = colors;
            }

            return button;
        }

        public static UIFishingPage Create(Transform parent, TMP_FontAsset font)
        {
            GameObject root = UIMissionUIFactory.CreateRect("UIFishingPage", parent);
            UIMissionUIFactory.Stretch(root.GetComponent<RectTransform>());

            var page = root.AddComponent<UIFishingPage>();
            page.BakeOpenStyle(DialogOpenStyle.Popup);

            GameObject view = UIMissionUIFactory.CreateRect("View", root.transform);
            UIMissionUIFactory.Stretch(view.GetComponent<RectTransform>());
            page.dialogView = view;
            Transform p = view.transform;

            BakeScene(page, p, font);
            BakeHud(page, p, font);
            BakeGauge(page, p, font);
            BakeControls(page, p, font);
            BakeResult(page, p, font);

            // 보상 판은 장면 위로 오게 마지막 쪽에, 도감과 놀이 방법은 그 위에 얹는다.
            BakeRewards(page, p, font);
            BakeCodex(page, p, font);
            BakeHelp(page, p, font);

            return page;
        }

        // ── 장면: 배경 · 물결 · 줄 · 낚싯대 · 찌 ────────────────────────

        private static void BakeScene(UIFishingPage page, Transform p, TMP_FontAsset font)
        {
            // 화면이 1080x1920 보다 넓거나 길 때 그림 밖이 뚫리지 않게 물 색을 깐다. 뒤 화면 클릭도 여기서 막는다.
            Image water = UIMissionUIFactory.CreateImage("Water", p, Hex(0x092149));
            UIMissionUIFactory.Stretch(water.rectTransform);

            Picture(p, "Background", Art + "Fish_Bg", new Vector2(1120f, 2116f), new Vector2(-9f, 200f));

            // 아래: 그림자 + 닫기 X 가 놓이는 어두운 띠. 긴 화면에서도 끊기지 않게 아래로 길게 뺀다.
            Image shadow = Picture(p, "Shadow", Art + "Fish_Shadow", new Vector2(1400f, 372f), At(540f, 1693f));
            shadow.color = new Color(1f, 1f, 1f, 0.6f);

            Image bar = UIMissionUIFactory.CreateImage("BottomBar", p, Hex(0x1d1c30));
            bar.raycastTarget = false;
            UIMissionUIFactory.SetRect(bar.rectTransform, new Vector2(1400f, 900f), new Vector2(0f, At(0f, 1758f).y - 450f));

            Image barLine = UIMissionUIFactory.CreateImage("BottomLine", p, Hex(0x46465f));
            barLine.raycastTarget = false;
            UIMissionUIFactory.SetRect(barLine.rectTransform, new Vector2(1400f, 5f), At(540f, 1758f));

            page.waveSprites = Load("Fishing_Water_0", "Fishing_Water_1", "Fishing_Water_2", "Fishing_Water_3");
            page.splashSprites = Load("Fishing_Water_Start_0", "Fishing_Water_Start_1", "Fishing_Water_Start_2", "Fishing_Water_Start_3");
            page.baitSprites = Load("FishingBait", "FishingBait_0", "FishingBait_1", "FishingBait_2", "FishingBait_3");
            page.rodSprites = Load("fishingRod_0", "fishingRod_1");

            page.waveImage = Picture(p, "Wave", Art + "Fishing_Water_0", new Vector2(512f, 512f), BobberRest);
            page.waveImage.gameObject.SetActive(false);

            Image lineImage = UIMissionUIFactory.CreateImage("Line", p, Color.white);
            lineImage.raycastTarget = false;
            RectTransform lineRect = lineImage.rectTransform;
            lineRect.pivot = new Vector2(0.5f, 0f);
            lineRect.sizeDelta = new Vector2(3f, 400f);
            page.line = lineRect;

            page.rod = Picture(p, "Rod", Art + "fishingRod_0", Vector2.one * (128f * RodScale), RodPivot);
            page.rod.rectTransform.pivot = RodPivotPixel / 128f;
            page.rod.rectTransform.anchoredPosition = RodPivot;

            page.bobber = Picture(p, "Bobber", Art + "FishingBait_0", new Vector2(512f, 512f), BobberRest);

            page.splashImage = Picture(p, "Splash", Art + "Fishing_Water_Start_0", new Vector2(512f, 512f), BobberRest);
            page.splashImage.gameObject.SetActive(false);

            // 저장된 프리팹에서도 줄이 낚싯대 끝에서 찌까지 보이게 한 번 놓는다.
            Vector2 tip = RodPivot + TipRest;
            Vector2 delta = BobberRest + new Vector2(0f, BobberTop) - tip;
            lineRect.anchoredPosition = tip;
            lineRect.sizeDelta = new Vector2(3f, delta.magnitude);
            lineRect.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(-delta.x, delta.y) * Mathf.Rad2Deg);
        }

        // ── 위: 제목 · 정보 줄 · 상태 ──────────────────────────────────

        private static void BakeHud(UIFishingPage page, Transform p, TMP_FontAsset font)
        {
            // 시안의 제목 판: 흰 육각 띠 5배에 빨강을 곱한다(보이는 크기 520x110).
            UIEventMinigameFactory.Box(p, "TitlePlate", "Clear/Reward_Ui_TextBar", 5f,
                new Vector2(520f, 110f), At(540f, 112f), Hex(0xdf1243));
            page.SetTitle(Text(p, "Title", "낚시 대회", 40f, Color.white, new Vector2(400f, 56f), At(540f, 112f), font));

            // 오른쪽 위 "?": 그림 32 중 26 이 보이므로 96 으로 놓아야 시안의 78 이 된다.
            Image help = Picture(p, "HelpButton", "ItemSlot/Icon_Information", new Vector2(96f, 96f), At(1022f, 114f));
            page.helpButton = PictureButton(help, -12f, false);

            page.rodText = Text(p, "RodInfo", string.Empty, 30f, Color.white, new Vector2(1000f, 44f), At(540f, 206f), font);
            page.SetTimer(Text(p, "Timer", string.Empty, 26f, UIEventMinigameFactory.MutedText, new Vector2(900f, 40f), At(540f, 250f), font));
            // 뒤쪽 구간의 보상 이름은 길다 — 폭을 넘으면 글자가 줄어든다.
            page.nextRewardText = UIMissionUIFactory.CreateFittedText("NextReward", p, string.Empty, 24f, 16f,
                TextAlignmentOptions.Center, UIEventMinigameFactory.MutedText, font);
            UIMissionUIFactory.SetRect(page.nextRewardText.rectTransform, new Vector2(1000f, 38f), At(540f, 292f));
            page.luckText = Text(p, "LuckInfo", string.Empty, 24f, UIEventMinigameFactory.GoldText,
                new Vector2(900f, 38f), At(540f, 334f), font);

            TMP_Text status = Text(p, "Status", string.Empty, 36f, Color.white, new Vector2(900f, 130f), At(540f, 640f), font);
            status.textWrappingMode = TextWrappingModes.Normal;
            page.SetStatus(status);

            page.burstSprites = Load("Font_Cool", "Font_Great", "Font_Perfect");
            page.burstImage = Picture(p, "Burst", Art + "Font_Cool", new Vector2(512f, 512f), At(540f, 1090f));
            page.burstImage.gameObject.SetActive(false);
        }

        // ── 타이밍 게이지와 입질 알림(버튼 위) ────────────────────────

        private static void BakeGauge(UIFishingPage page, Transform p, TMP_FontAsset font)
        {
            Vector2 center = At(540f, 1221f);

            GameObject gauge = UIMissionUIFactory.CreateRect("Gauge", p);
            UIMissionUIFactory.SetRect(gauge.GetComponent<RectTransform>(), new Vector2(380f, 74f), center);
            page.gaugeRoot = gauge;

            Transform track = BakeGaugeFrame(gauge.transform);

            page.goodZone = Zone(track, "GoodZone", Hex(0x78fe04), GaugeWidth * FishingRules.GoodHalfWidth * 2f);
            page.perfectZone = Zone(track, "PerfectZone", Hex(0xff6c00), GaugeWidth * FishingRules.PerfectHalfWidth * 2f);
            page.marker = Picture(gauge.transform, "Marker", Art + "Gauge_Point", new Vector2(48f, 48f), new Vector2(0f, 24f)).rectTransform;
            gauge.SetActive(false);

            GameObject bite = UIMissionUIFactory.CreateRect("Bite", p);
            UIMissionUIFactory.Stretch(bite.GetComponent<RectTransform>());
            page.biteRoot = bite;

            Text(bite.transform, "Prompt", "버튼을 눌러 낚싯대를 당기세요!", 36f, Color.white,
                new Vector2(900f, 52f), At(540f, 1125f), font);

            GameObject biteGauge = UIMissionUIFactory.CreateRect("BiteBar", bite.transform);
            UIMissionUIFactory.SetRect(biteGauge.GetComponent<RectTransform>(), new Vector2(380f, 74f), center);

            // 남은 시간: 왼쪽에 붙어서 줄어든다.
            RectTransform fill = Zone(BakeGaugeFrame(biteGauge.transform), "Fill", Hex(0xffc600), GaugeWidth);
            fill.anchorMin = new Vector2(0f, 0.5f);
            fill.anchorMax = new Vector2(0f, 0.5f);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = Vector2.zero;
            page.biteFill = fill;
            bite.SetActive(false);
        }

        private static Transform BakeGaugeFrame(Transform parent)
        {
            Image frame = UIMissionUIFactory.Sliced(parent, "Frame", Art + "Fish_Gauge", 1f,
                new Vector2(380f, 74f), Vector2.zero, Color.white);

            Image track = UIMissionUIFactory.CreateImage("Track", frame.transform, Hex(0x45465f));
            track.raycastTarget = false;
            UIMissionUIFactory.SetRect(track.rectTransform, new Vector2(GaugeWidth, 48f), Vector2.zero);
            return track.transform;
        }

        private static RectTransform Zone(Transform track, string name, Color color, float width)
        {
            Image zone = UIMissionUIFactory.CreateImage(name, track, color);
            zone.raycastTarget = false;
            UIMissionUIFactory.SetRect(zone.rectTransform, new Vector2(width, 48f), Vector2.zero);
            return zone.rectTransform;
        }

        // ── 조작: 큰 버튼 · 배율 · 보유 낚싯대 · 도감(왼쪽) · 보상(오른쪽) · 닫기 ──

        private static void BakeControls(UIFishingPage page, Transform p, TMP_FontAsset font)
        {
            page.buttonSprites = Load("Fish_Btn_0", "Fish_Btn_1");

            // 그림 512 중 보이는 원은 312 — 바깥 100 은 누름에서 뺀다.
            Image cast = Picture(p, "CastButton", Art + "Fish_Btn_0", new Vector2(512f, 512f), At(540f, 1546f));
            page.castButton = PictureButton(cast, 100f, true);

            Image badge = Picture(p, "MultiplierButton", Art + "Fish_Number", new Vector2(96f, 96f), At(650f, 1437f));
            page.multiplierButton = PictureButton(badge, -16f, false);
            page.multiplierLabel = Text(badge.transform, "Label", "x1", 35f, Color.white, new Vector2(96f, 46f), Vector2.zero, font);

            Image chip = UIEventMinigameFactory.Box(p, "CurrencyChip", Art + "RoundTexBox", 4f,
                new Vector2(295f, 80f), At(540f, 1692f), Hex(0x1d1c30));
            Picture(chip.transform, "Icon", "Gem/Gem_FishingRod",new Vector2(64f, 64f), new Vector2(-58f, 0f));
            TMP_Text held = UIMissionUIFactory.CreateFittedText(
                "Currency", chip.transform, "0", 35f, 20f, TextAlignmentOptions.Center, Color.white, font);
            UIMissionUIFactory.SetRect(held.rectTransform, new Vector2(150f, 48f), new Vector2(28f, 0f));
            page.SetCurrency(held);

            page.codexButton = SideButton(p, "CodexButton", "도감", At(142f, 1645f), font);
            Picture(page.codexButton.transform, "Icon", Art + "Icon_FishBook", new Vector2(288f, 288f), new Vector2(7f, 51f));

            Button reward = SideButton(p, "RewardButton", "보상", At(938f, 1645f), font);
            Picture(reward.transform, "Icon", "Main/Icon_Reward_Chest_0", new Vector2(220f, 220f), new Vector2(0f, 56f));
            page.SetRewardButton(reward);

            Image close = Picture(p, "CloseButton", Art + "Fish_Close", new Vector2(123f, 122f), At(540f, 1847f));
            page.AddExitButton(UIMissionUIFactory.SpriteButton(close));
        }

        /// <summary>좌우 아래의 회청색 버튼(보이는 크기 222x174). 그림은 위에, 글자는 아래쪽에 얹는다.</summary>
        private static Button SideButton(Transform p, string name, string label, Vector2 center, TMP_FontAsset font)
        {
            // 킷 버튼 그림 여백(좌우 4, 위 6, 아래 2)을 3배로 더한다.
            Button button = UIEventMinigameFactory.KitButton(p, name, label, EventButtonKind.Secondary,
                new Vector2(246f, 198f), center + new Vector2(0f, 6f), 35f, font);

            var text = button.GetComponentInChildren<TMP_Text>();
            UIMissionUIFactory.SetRect(text.rectTransform, new Vector2(200f, 46f), new Vector2(0f, -40f));
            return button;
        }

        // ── 결과: "획득한 아이템" ──────────────────────────────────────

        private static void BakeResult(UIFishingPage page, Transform p, TMP_FontAsset font)
        {
            page.fishSprites = Load(FishArt);

            // 덮개 전체가 버튼이다 — 아무 데나 누르면 닫힌다.
            Image veil = UIMissionUIFactory.CreateImage("ResultSheet", p, new Color(0f, 0f, 0f, 0.8f));
            UIMissionUIFactory.Stretch(veil.rectTransform);
            page.resultRoot = veil.gameObject;
            page.collectButton = UIMissionUIFactory.SpriteButton(veil);
            Transform r = veil.transform;

            Text(r, "Title", "획득한 아이템", 80f, Hex(0xffc600), new Vector2(900f, 110f), At(540f, 263f), font);
            page.fishNameText = Text(r, "FishName", string.Empty, 46f, Color.white, new Vector2(900f, 64f), At(540f, 460f), font);

            page.resultGlow = Picture(r, "Glow", Art + "Event_Item_Get_Light", new Vector2(776f, 776f), At(540f, 778f));
            page.resultFish = Picture(r, "Fish", Art + FishArt[0], new Vector2(357f, 238f), At(540f, 729f));

            // 코인 그림은 64 캔버스 중 28 이 그림이라, 160 으로 놓아야 보이는 크기가 70 이다.
            page.resultCoin = Picture(r, "Coin", Art + "FishCoin", new Vector2(160f, 160f), At(482f, 969f)).rectTransform;
            page.scoreText = Text(r, "Score", "0", 50f, Color.white, new Vector2(400f, 70f), At(563f, 969f), font);
            page.multiplierPopText = Text(r, "MultiplierPop", string.Empty, 60f, UIEventMinigameFactory.GoldText,
                new Vector2(180f, 80f), At(760f, 969f), font);

            Image box = UIEventMinigameFactory.Box(r, "WeightBox", "Upgrade/Ui_Popup_BigBox", 4f,
                new Vector2(464f, 144f), At(540f, 1109f), Hex(0x322855));
            page.weightText = Text(box.transform, "Weight", string.Empty, 58f, Hex(0xff8400), new Vector2(440f, 90f), Vector2.zero, font);

            page.noteText = Text(r, "Note", string.Empty, 34f, Color.white, new Vector2(900f, 170f), At(540f, 1300f), font);
            page.noteText.textWrappingMode = TextWrappingModes.Normal;

            Text(r, "Hint", "화면을 누르면 닫혀요", 28f, UIEventMinigameFactory.MutedText,
                new Vector2(700f, 44f), At(540f, 1600f), font);

            veil.gameObject.SetActive(false);
        }

        // ── 보상 판 ───────────────────────────────────────────────────

        private static void BakeRewards(UIFishingPage page, Transform p, TMP_FontAsset font)
        {
            Transform sheet = BakePopup(p, "RewardSheet", "보상", 273f, 1366f, out Button close, font);

            UIEventMinigameFactory.Box(sheet, "ListBack", UIEventMinigameFactory.SmallBox, 4f,
                new Vector2(857f, 1186f), At(540f, 987f), Hex(0x636481));

            RectTransform content = UIMissionUIFactory.CreateScrollList(
                "List", sheet, new Vector2(UIFishingRewardRow.RowSize.x, 1150f), At(540f, 987f),
                UIFishingRewardRow.Spacing, 18);
            page.rewardContent = content;
            page.rewardRowTemplate = UIFishingRewardRow.Create(content, font);

            // 공통 몸통에는 덮개만 넘긴다 — 줄은 이 화면이 직접 그린다.
            page.SetList(sheet.gameObject, content, null);
            page.SetSheetClose(close);
            sheet.gameObject.SetActive(false);
        }

        // ── 도감 ──────────────────────────────────────────────────────

        private static void BakeCodex(UIFishingPage page, Transform p, TMP_FontAsset font)
        {
            Transform sheet = BakePopup(p, "CodexPanel", "도감", 112f, 1596f, out Button close, font);
            page.codexPanel = sheet.gameObject;
            page.codexCloseButton = close;

            UIEventMinigameFactory.Box(sheet, "Back", UIEventMinigameFactory.SmallBox, 4f,
                new Vector2(857f, 1435f), At(540f, 950f), Hex(0x636481));

            int count = FishingRules.TierCount * FishingRules.SpeciesPerTier;
            page.codexFish = new Image[count];
            page.codexNames = new TMP_Text[count];
            page.codexWeights = new TMP_Text[count];

            float[] rowY = { 417f, 771f, 1126f, 1478f };
            for (int i = 0; i < count; i++)
            {
                int tier = i / FishingRules.SpeciesPerTier;
                int column = i % FishingRules.SpeciesPerTier;

                Image cell = UIEventMinigameFactory.Box(sheet, "Cell" + i, UIEventMinigameFactory.SmallBox, 4f,
                    new Vector2(262f, 337f), At(540f + (column - 1) * 283f, rowY[tier]), Hex(0x45465f));
                Transform c = cell.transform;

                // 슬롯 그림(64 중 45)이 보이는 크기 180.
                Picture(c, "Slot", CodexSlots[tier], new Vector2(256f, 256f), new Vector2(0f, 64f));
                page.codexFish[i] = Picture(c, "Fish", Art + FishArt[i], new Vector2(128f, 90f), new Vector2(0f, 64f));
                page.codexNames[i] = Text(c, "Name", "???", 30f, Color.white, new Vector2(250f, 40f), new Vector2(0f, -55f), font);

                Image box = UIEventMinigameFactory.Box(c, "WeightBox", "Upgrade/Ui_Popup_BigBox", 4f,
                    new Vector2(215f, 67f), new Vector2(0f, -116f), Hex(0x322855));
                page.codexWeights[i] = Text(box.transform, "Weight", "-", 30f, Hex(0xff8400),
                    new Vector2(200f, 44f), Vector2.zero, font);
            }

            sheet.gameObject.SetActive(false);
        }

        // ── 놀이 방법 ─────────────────────────────────────────────────

        private static void BakeHelp(UIFishingPage page, Transform p, TMP_FontAsset font)
        {
            Transform sheet = BakePopup(p, "HelpPanel", "놀이 방법", 273f, 1366f, out Button close, font);
            page.helpPanel = sheet.gameObject;
            page.helpCloseButton = close;

            UIEventMinigameFactory.Box(sheet, "Back", UIEventMinigameFactory.SmallBox, 4f,
                new Vector2(857f, 1186f), At(540f, 987f), Hex(0x45465f));

            TMP_Text body = UIMissionUIFactory.CreateText("Body", sheet, HelpText(), 34f, TextAlignmentOptions.Center, Color.white, font);
            UIMissionUIFactory.SetRect(body.rectTransform, new Vector2(800f, 1140f), At(540f, 987f));
            body.textWrappingMode = TextWrappingModes.Normal;
            page.helpText = body;

            sheet.gameObject.SetActive(false);
        }

        /// <summary>
        /// 보상·도감·놀이 방법이 함께 쓰는 판: 어두운 덮개(80%) + 팝업 판(보이는 너비 924, PSD 의 위쪽 y 와 높이) + 제목 + 오른쪽 위 X.
        /// </summary>
        private static Transform BakePopup(Transform p, string name, string title, float top, float height,
            out Button close, TMP_FontAsset font)
        {
            Image veil = UIMissionUIFactory.CreateImage(name, p, new Color(0f, 0f, 0f, 0.8f));
            UIMissionUIFactory.Stretch(veil.rectTransform);
            Transform sheet = veil.transform;

            Image panel = UIEventMinigameFactory.Box(sheet, "Panel", "Upgrade/Ui_Popup_Bg", 4f,
                new Vector2(924f, height), At(540f, top + height * 0.5f), Color.white);
            panel.raycastTarget = true;

            Text(sheet, "Title", title, 45f, Color.white, new Vector2(500f, 64f), At(540f, top + 70f), font);

            Image x = Picture(sheet, "Close", "OffLineReward/FromPsd/FromPsd_CloseButton",
                new Vector2(112f, 111f), At(914f, top + 22f));
            close = UIMissionUIFactory.SpriteButton(x);
            return sheet;
        }
    }
}

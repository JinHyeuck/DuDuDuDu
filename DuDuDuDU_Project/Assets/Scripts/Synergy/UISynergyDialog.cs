using System.Collections.Generic;
using System.Text;
using OJ.Core;
using OJ.Point;
using OJ.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OJ.Synergy
{
    /// <summary>
    /// 시너지 리롤 화면. 위쪽 아이콘 탭으로 계열을 고르고 아래에 <b>고른 계열 하나만</b> 크게 보여 준다
    /// (사용자 확정 2026-12-23. 예전에는 카드 네 장을 한 화면에 쌓아 글자가 26pt 아래로 줄었다).
    ///
    /// <b>Best 보정을 잘 보이게.</b> 사용자 요청이다 — "BEST 확률 x.xx% / 30%" 와 게이지를 두고,
    /// Best 수치인 줄은 금색 판 + BEST 로 표시한다.
    ///
    /// <b>프리팹은 뼈대만 굽는다.</b> 뿌리·dialogView 만 프리팹에 있고 안의 내용은 <see cref="OnLoad"/> 에서
    /// 코드로 만든다. 좌표는 1080x1920 시안의 왼쪽 위 기준이다. 더 긴 화면에서는 <see cref="FitPage"/> 가 머리는 위, 뒤로 버튼은 아래에
    /// 붙이고 그 사이를 패널이 채우게 늘린다(멤버십 화면의 Top·Bottom 과 같은 방식). 굽기는 <c>SynergyInstaller</c> 가 한다.
    /// </summary>
    public sealed class UISynergyDialog : DialogBase
    {
        private const float PageWidth = 1080f;
        private const float PageHeight = 1920f;
        private const float LineTextSize = 44f;

        private const float PanelTop = 415f;
        private const float PanelHeight = 1290f;
        /// <summary>패널 아래 남는 높이. 뒤로 버튼과 바닥 띠가 들어간다.</summary>
        private const float BottomArea = PageHeight - PanelTop - PanelHeight;
        private const float OddsTop = 180f;
        /// <summary>시안보다 이만큼 길어지면(9:21) 줄 글자가 <see cref="TallLineTextSize"/> 까지 커진다.</summary>
        private const float TallExtra = 600f;
        private const float TallLineTextSize = 48f;
        private const float BestFlashSeconds = 1.2f;

        private static readonly Color BackColor = new Color(0.094f, 0.082f, 0.141f, 1f);
        private static readonly Color PlateColor = new Color(0.42f, 0.4f, 0.52f, 1f);
        private static readonly Color ClosedPlateColor = new Color(0.22f, 0.21f, 0.27f, 1f);
        private static readonly Color BestPlateColor = new Color(0.62f, 0.46f, 0.16f, 1f);
        private static readonly Color FlashPlateColor = new Color(1f, 0.85f, 0.3f, 1f);
        private static readonly Color LockedPlateColor = new Color(1f, 0.8f, 0.25f, 1f);
        private static readonly Color BestColor = new Color(1f, 0.83f, 0.25f, 1f);
        private static readonly Color MutedText = new Color(0.71f, 0.68f, 0.8f, 1f);
        private static readonly Color ClosedIconColor = new Color(0.32f, 0.32f, 0.38f, 1f);

        /// <summary>나눠 늘리는 판 그림. 원본의 투명 여백(왼·위·오른·아래 px)만큼 바깥으로 넓혀 보이는 크기를 맞춘다.</summary>
        private readonly struct Plate
        {
            public readonly string Path;
            public readonly Vector4 Pad;

            public Plate(string path, float left, float top, float right, float bottom)
            {
                Path = path;
                Pad = new Vector4(left, top, right, bottom);
            }
        }

        private static readonly Plate DarkPlate = new Plate("InfinityMode/Infinity_Popup_Bg_Dark", 3f, 3f, 3f, 3f);
        private static readonly Plate LightPlate = new Plate("InfinityMode/Infinity_Popup_Bg_Light", 3f, 3f, 3f, 3f);
        /// <summary>밝은 회보라 판. 색을 곱해 계열 색·잠금 색을 낸다.</summary>
        private static readonly Plate TintPlate = new Plate("InfinityMode/Infinity_Popup_Number_Normal", 3f, 3f, 3f, 3f);
        private static readonly Plate YellowButton = new Plate("Ingame/Big_Btn_Yellow", 4f, 6f, 4f, 2f);
        private static readonly Plate GrayButton = new Plate("Ingame/Btn_Gray", 4f, 6f, 4f, 2f);
        private static readonly Plate BackButton = new Plate("Main/Menu_Btn", 14f, 13f, 15f, 13f);

        private sealed class TabView
        {
            public Image Plate;
            public Image Icon;
            public TMP_Text Name;
            public GameObject Lock;
        }

        private sealed class LineView
        {
            public RectTransform Rect;
            public Image Back;
            public TMP_Text Text;
            public GameObject ClosedMark;
            public GameObject LockRoot;
            public Image LockPlate;
            public Image LockIcon;
        }

        private readonly TabView[] tabs = new TabView[SynergyRules.CategoryCount];
        private readonly List<Image> presetPlates = new List<Image>();
        private readonly List<LineView> effects = new List<LineView>();
        private LineView condition;

        private SynergyCategory selected = SynergyCategory.Dice;
        private int flashLine = NoFlash;
        private float flashLeft;
        private const int NoFlash = -2;

        private RectTransform page;
        private RectTransform panelRect;
        private RectTransform presets;
        private RectTransform options;
        private RectTransform effectHeading;
        private RectTransform bestRoot;
        private RectTransform rerollRect;
        private RectTransform closedRect;
        private RectTransform oddsRect;
        private RectTransform closeRect;
        private RectTransform floorRect;
        private readonly List<Image> pattern = new List<Image>();
        private GameObject openRoot;
        private GameObject closedRoot;
        private Image headIcon;
        private TMP_Text headName;
        private TMP_Text headInfo;
        private Image closedIcon;
        private TMP_Text closedHint;
        private TMP_Text bestText;
        private RectTransform bestFill;
        private Button rerollButton;
        private Image rerollPlate;
        private TMP_Text rerollLabel;
        private GameObject costTicketIcon;
        private TMP_Text costTicketText;
        private GameObject costGoldIcon;
        private TMP_Text costGoldText;

        private TMP_Text ticketText;
        private GameObject oddsPanel;
        private TMP_Text oddsLabel;
        private TMP_Text oddsText;
        private TMP_Text toastText;
        private float toastLeft;

        // ── 가이드가 짚는 자리 ─────────────────────────────────

        /// <summary>그 계열을 펼치고 리롤 버튼을 돌려준다. 로비 가이드(<c>LobbyUnlockDirector</c>)가 가리킨다.</summary>
        public Button RerollButtonOf(SynergyCategory category)
        {
            Select(category);
            return rerollButton;
        }

        /// <summary>그 계열을 펼치고 조건·효과 줄 묶음을 돌려준다.</summary>
        public RectTransform OptionsRectOf(SynergyCategory category)
        {
            Select(category);
            return options;
        }

        // ── 수명 ───────────────────────────────────────────────

        protected override void OnLoad()
        {
            Build((RectTransform)dialogView.transform);
        }

        protected override void OnEnter()
        {
            if (SynergyManager.Instance != null)
                SynergyManager.Instance.OnChanged += Refresh;
            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged += OnPointChanged;

            FitPage();
            SetOdds(false);
            Refresh();
        }

        protected override void OnExit()
        {
            if (SynergyManager.Instance != null)
                SynergyManager.Instance.OnChanged -= Refresh;
            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged -= OnPointChanged;
        }

        private void OnPointChanged(PointType type, int value)
        {
            // 모자란 티켓은 골드로 메꾸므로 골드가 바뀌어도 비용 표기가 달라진다.
            if (type == PointType.SynergyTicket || type == PointType.Gold)
                Refresh();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (toastLeft > 0f)
            {
                toastLeft -= dt;
                toastText.gameObject.SetActive(toastLeft > 0f);
            }

            if (flashLeft > 0f)
            {
                flashLeft -= dt;
                if (flashLeft <= 0f)
                {
                    flashLine = NoFlash;
                    Refresh();
                }
            }
        }

        /// <summary>
        /// 화면에 맞춘다. 시안(9:16)보다 짧거나 좁으면 통째로 줄이고, <b>길면 위아래 끝까지 쓴다</b> —
        /// 가운데에 고정해 두면 9:21 에서 위아래가 비어 떠 보인다(2026-12-23 사용자 지적).
        /// </summary>
        private void FitPage()
        {
            Rect view = ((RectTransform)dialogView.transform).rect;
            if (view.width <= 0f || view.height <= 0f)
                return;

            SafeAreaFitter.GetInsets(GetComponentInParent<Canvas>(), out float top, out float bottom);
            float usable = view.height - top - bottom;
            float scale = Mathf.Min(1f, view.width / PageWidth, usable / PageHeight);
            float height = usable / scale;

            page.localScale = new Vector3(scale, scale, 1f);
            page.sizeDelta = new Vector2(PageWidth, height);
            page.anchoredPosition = new Vector2(0f, (bottom - top) * 0.5f);

            Arrange(height, bottom / scale, view.width / scale);
        }

        /// <summary>페이지 높이에 맞춰 세로 자리를 정한다. 시안보다 긴 만큼은 줄 높이와 사이 간격이 나눠 갖는다.</summary>
        private void Arrange(float height, float bottomInset, float viewWidth)
        {
            float extra = Mathf.Max(0f, height - PageHeight);
            float panelHeight = PanelHeight + extra;

            Place(panelRect, 30f, PanelTop, 1020f, panelHeight);
            Place((RectTransform)openRoot.transform, 0f, 0f, 1020f, panelHeight);
            Place(oddsRect, 30f, OddsTop, 1020f, height - OddsTop - BottomArea);
            Place(closeRect, 40f, height - 170f, 130f, 130f);

            // 바닥 띠는 노치 아래 화면 끝까지 깐다.
            float floorHeight = 195f + bottomInset;
            Place(floorRect, (PageWidth - viewWidth) * 0.5f, height - 195f, viewWidth, floorHeight);

            Place(presets, 0f, 197f + extra * 0.07f, 1020f, 86f);

            float conditionHeight = 120f + extra * 0.1f;
            float effectHeight = 134f + extra * 0.15f;
            float effectGap = 8f + extra * 0.04f;
            float effectTop = 54f + conditionHeight + 10f + extra * 0.05f;
            float optionsTop = 300f + extra * 0.13f;
            float optionsHeight = effectTop + 54f + effectHeight * effects.Count + effectGap * (effects.Count - 1);

            Place(options, 20f, optionsTop, 980f, optionsHeight);
            Place(condition.Rect, 10f, 54f, 960f, conditionHeight);
            Place(effectHeading, 20f, effectTop, 300f, 50f);
            for (int i = 0; i < effects.Count; i++)
                Place(effects[i].Rect, 10f, effectTop + 54f + i * (effectHeight + effectGap), 960f, effectHeight);

            // 아래 묶음은 패널 바닥에서 잰다.
            Place(rerollRect, 160f, panelHeight - 178f - extra * 0.03f, 700f, 150f);
            Place(bestRoot, 0f, panelHeight - 308f - extra * 0.08f, 1020f, 104f);
            Place(closedRect, 0f, 200f + extra * 0.4f, 1020f, 1000f);

            float textSize = Mathf.Lerp(LineTextSize, TallLineTextSize, extra / TallExtra);
            condition.Text.fontSizeMax = textSize;
            foreach (LineView line in effects)
                line.Text.fontSizeMax = textSize;
        }

        // ── 만들기 ─────────────────────────────────────────────

        private void Build(RectTransform view)
        {
            Image back = NewImage("Back", view, null, BackColor);
            back.raycastTarget = true;
            Stretch(back.rectTransform);
            BuildPattern(back.rectTransform);

            page = (RectTransform)NewRect("Page", view).transform;
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(0.5f, 0.5f);
            page.sizeDelta = new Vector2(PageWidth, PageHeight);

            // 별의 축제·로비와 같은 바닥 띠.
            Image floor = NewImage("Floor", page, Art("Main/Main_Bottom_Bg"), Color.white);
            floor.type = Image.Type.Sliced;
            floor.pixelsPerUnitMultiplier = 1f / 3f;
            floorRect = floor.rectTransform;

            BuildHeader(page);
            for (int c = 0; c < SynergyRules.CategoryCount; c++)
                tabs[c] = BuildTab((SynergyCategory)c, page, 40f + c * 252f);

            BuildPanel(page);
            BuildOdds(page);

            RectTransform close = NewPlate("Close", page, BackButton, 4f, 40f, 1750f, 130f, 130f, Color.white, out Image closePlate);
            closeRect = close;
            NewIcon("Icon", close, Art("Main/Icon_Back"), 65f, 58f, 96f);
            Button closeButton = AddButton(close, closePlate);
            AddExitButton(closeButton);
            closeButton.onClick.AddListener(Exit);

            toastText = NewText("Toast", page, string.Empty, 56f, BestColor, TextAlignmentOptions.Center);
            Place(toastText.rectTransform, 40f, 860f, 1000f, 200f);
            toastText.gameObject.SetActive(false);
        }

        /// <summary>고른 계열의 아이콘을 엇갈리게 옅게 깐다. 단색 배경은 긴 화면에서 비어 보인다.</summary>
        private void BuildPattern(RectTransform back)
        {
            const float stepX = 270f;
            const float stepY = 210f;
            for (int row = -7; row <= 7; row++)
            {
                for (int col = -3; col <= 3; col++)
                {
                    Image icon = NewImage("Pattern", back, null, Color.clear);
                    icon.preserveAspect = true;
                    RectTransform rect = icon.rectTransform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                    rect.anchoredPosition = new Vector2((col + (row & 1) * 0.5f) * stepX, row * stepY);
                    rect.localRotation = Quaternion.Euler(0f, 0f, -12f);
                    pattern.Add(icon);
                }
            }
        }

        private void RefreshPattern(Color accent)
        {
            accent.a = 0.1f;
            float size = SynergyArt.RectSize(selected, 104f);
            foreach (Image icon in pattern)
            {
                icon.sprite = SynergyArt.Icon(selected);
                icon.color = accent;
                icon.rectTransform.sizeDelta = new Vector2(size, size);
            }
        }

        private void BuildHeader(RectTransform root)
        {
            TMP_Text title = NewText("Title", root, "시너지", 64f, Color.white, TextAlignmentOptions.Left);
            Place(title.rectTransform, 50f, 50f, 280f, 90f);

            // 개발 빌드의 DEV 배지가 오른쪽 끝을 덮으므로 확률표는 한 칸 안쪽에 둔다.
            RectTransform ticket = NewPlate("Tickets", root, DarkPlate, 3f, 330f, 50f, 300f, 90f, Color.white, out _);
            OJ.Bag.ItemInfoTap.Attach(
                NewIcon("Icon", ticket, PointRewardUtility.GetPointIcon(PointType.SynergyTicket), 52f, 45f, 110f), PointType.SynergyTicket);
            ticketText = NewText("Text", ticket, "0", LineTextSize, Color.white, TextAlignmentOptions.Right);
            Place(ticketText.rectTransform, 100f, 0f, 175f, 90f);
            ShrinkToFit(ticketText, 28f);

            RectTransform odds = NewPlate("Odds", root, LightPlate, 3f, 650f, 50f, 200f, 90f, Color.white, out Image oddsPlate);
            oddsLabel = NewText("Label", odds, "확률표", 38f, Color.white, TextAlignmentOptions.Center);
            Stretch(oddsLabel.rectTransform);
            AddButton(odds, oddsPlate).onClick.AddListener(() => SetOdds(!oddsPanel.activeSelf));
        }

        private TabView BuildTab(SynergyCategory category, RectTransform root, float x)
        {
            var tab = new TabView();
            RectTransform rect = NewPlate("Tab_" + category, root, TintPlate, 4f, x, 188f, 244f, 212f, PlateColor, out tab.Plate);
            tab.Icon = NewIcon("Icon", rect, SynergyArt.Icon(category), 122f, 82f, SynergyArt.RectSize(category, 104f));
            tab.Name = NewText("Name", rect, SynergyText.CategoryName(category), LineTextSize, Color.white, TextAlignmentOptions.Center);
            Place(tab.Name.rectTransform, 0f, 142f, 244f, 54f);
            // 파일 이름이 뒤바뀌어 있다 — Icon_Unlock 이 닫힌 자물쇠 그림이다.
            tab.Lock = NewIcon("Lock", rect, Art("Upgrade/Icon_Unlock"), 202f, 44f, 54f).gameObject;
            AddButton(rect, tab.Plate).onClick.AddListener(() => Select(category));
            return tab;
        }

        private void BuildPanel(RectTransform root)
        {
            RectTransform panel = NewPlate("Panel", root, DarkPlate, 4f, 30f, PanelTop, 1020f, PanelHeight, Color.white, out _);
            panelRect = panel;

            headIcon = NewIcon("Icon", panel, null, 105f, 105f, 0f);
            headName = NewText("Name", panel, string.Empty, 56f, Color.white, TextAlignmentOptions.Left);
            Place(headName.rectTransform, 195f, 38f, 780f, 74f);
            headInfo = NewText("Info", panel, string.Empty, 36f, MutedText, TextAlignmentOptions.Left);
            Place(headInfo.rectTransform, 195f, 112f, 780f, 52f);

            RectTransform open = NewGroup("Open", panel, 0f, 0f, 1020f, 1290f);
            openRoot = open.gameObject;

            // 프리셋 1~4. 누르면 그 프리셋을 보고 <b>장착한다</b> — 전투는 장착 프리셋을 쓴다.
            presets = NewGroup("Presets", open, 0f, 197f, 1020f, 86f);
            TMP_Text presetLabel = NewText("PresetLabel", presets, "프리셋", 38f, MutedText, TextAlignmentOptions.Left);
            Place(presetLabel.rectTransform, 40f, 0f, 130f, 86f);
            for (int i = 0; i < SynergyRules.PresetCount; i++)
            {
                int index = i;
                RectTransform preset = NewPlate("Preset" + (i + 1), presets, TintPlate, 3f, 175f + i * 145f, 0f, 133f, 86f, PlateColor, out Image plate);
                TMP_Text number = NewText("Label", preset, (i + 1).ToString(), LineTextSize, Color.white, TextAlignmentOptions.Center);
                Stretch(number.rectTransform);
                AddButton(preset, plate).onClick.AddListener(() => SynergyManager.Instance?.SetEquipped(selected, index));
                presetPlates.Add(plate);
            }

            TMP_Text equipHint = NewText("EquipHint", presets, "장착 중", 36f, BestColor, TextAlignmentOptions.Right);
            Place(equipHint.rectTransform, 780f, 0f, 200f, 86f);

            options = NewGroup("Options", open, 20f, 300f, 980f, 664f);
            Heading(options, "조건", 0f);
            condition = BuildLine(options, -1, 54f, 120f);
            effectHeading = Heading(options, "효과", 184f);
            for (int i = 0; i < SynergyRules.EffectLineCount; i++)
                effects.Add(BuildLine(options, i, 238f + i * 142f, 134f));

            bestRoot = NewGroup("BestRoot", open, 0f, 982f, 1020f, 104f);
            TMP_Text bestLabel = NewText("Best", bestRoot, "BEST 확률", 42f, BestColor, TextAlignmentOptions.Left);
            Place(bestLabel.rectTransform, 40f, 0f, 400f, 56f);
            bestText = NewText("BestValue", bestRoot, string.Empty, 42f, Color.white, TextAlignmentOptions.Right);
            Place(bestText.rectTransform, 440f, 0f, 540f, 56f);

            Image frame = NewImage("BestFrame", bestRoot, null, Color.black);
            Place(frame.rectTransform, 36f, 64f, 948f, 40f);
            Image track = NewImage("BestTrack", frame.rectTransform, null, new Color(0.19f, 0.17f, 0.26f, 1f));
            Place(track.rectTransform, 6f, 6f, 936f, 28f);
            // Filled 이미지는 스프라이트가 없으면 채움 비율을 무시하고 꽉 찬다 — 오른쪽 앵커로 길이를 낸다.
            bestFill = NewImage("BestFill", track.rectTransform, null, BestColor).rectTransform;
            Stretch(bestFill);

            BuildReroll(open);

            RectTransform closed = NewGroup("Closed", panel, 0f, 200f, 1020f, 1000f);
            closedRoot = closed.gameObject;
            closedRect = closed;
            closedIcon = NewIcon("Icon", closed, null, 510f, 260f, 0f);
            NewIcon("Lock", closed, Art("Upgrade/Icon_Unlock"), 640f, 360f, 128f);
            TMP_Text closedTitle = NewText("Title", closed, "아직 열리지 않았어요", 52f, Color.white, TextAlignmentOptions.Center);
            Place(closedTitle.rectTransform, 40f, 480f, 940f, 80f);
            closedHint = NewText("Hint", closed, string.Empty, LineTextSize, BestColor, TextAlignmentOptions.Center);
            Place(closedHint.rectTransform, 40f, 570f, 940f, 70f);
            ShrinkToFit(closedHint, 32f);
        }

        private void BuildReroll(RectTransform root)
        {
            RectTransform rect = NewPlate("Reroll", root, YellowButton, 4f, 160f, 1112f, 700f, 150f, Color.white, out rerollPlate);
            rerollRect = rect;
            rerollButton = AddButton(rect, rerollPlate);
            rerollButton.onClick.AddListener(OnReroll);

            // 글자와 재화를 한 줄로 가운데 모은다 — 골드로 메꿀 때는 뒤에 골드가 붙는다.
            RectTransform row = NewGroup("Row", rect, 20f, 0f, 660f, 134f);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 10f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            rerollLabel = NewText("Label", row, "리롤", 60f, Color.white, TextAlignmentOptions.Center);
            costTicketIcon = NewCostIcon("TicketIcon", row, PointType.SynergyTicket);
            costTicketText = NewText("Ticket", row, string.Empty, 56f, Color.white, TextAlignmentOptions.Center);
            costGoldIcon = NewCostIcon("GoldIcon", row, PointType.Gold);
            costGoldText = NewText("Gold", row, string.Empty, 56f, Color.white, TextAlignmentOptions.Center);
        }

        private static GameObject NewCostIcon(string name, RectTransform row, PointType type)
        {
            // 재화 그림은 사방 여백이 1/5 쯤이다. 칸은 좁게 잡고 그림은 넘치게 둔다.
            GameObject cell = NewRect(name, row);
            var size = cell.AddComponent<LayoutElement>();
            size.preferredWidth = size.preferredHeight = 88f;
            Image icon = NewImage("Image", cell.transform, PointRewardUtility.GetPointIcon(type), Color.white);
            icon.preserveAspect = true;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            icon.rectTransform.sizeDelta = new Vector2(134f, 134f);
            return cell;
        }

        private LineView BuildLine(RectTransform root, int line, float y, float height)
        {
            var view = new LineView();
            RectTransform rect = NewPlate(line < 0 ? "Condition" : "Effect" + line, root, TintPlate, 3f, 10f, y, 960f, height, PlateColor, out view.Back);
            view.Rect = rect;

            view.Text = NewText("Text", rect, string.Empty, LineTextSize, Color.white, TextAlignmentOptions.Left);
            view.Text.textWrappingMode = TextWrappingModes.Normal;
            ShrinkToFit(view.Text, 32f);

            view.ClosedMark = NewIcon("Closed", rect, Art("Upgrade/Icon_Unlock"), 70f, height * 0.5f, 60f).gameObject;
            CenterVertically(view.ClosedMark.transform);
            view.ClosedMark.GetComponent<Image>().color = new Color(0.6f, 0.6f, 0.65f, 1f);

            RectTransform lockRect = NewPlate("Lock", rect, TintPlate, 3f, 846f, (height - 96f) * 0.5f, 100f, 96f, PlateColor, out view.LockPlate);
            CenterVertically(lockRect);
            view.LockRoot = lockRect.gameObject;
            view.LockIcon = NewIcon("Icon", lockRect, null, 50f, 48f, 60f);
            AddButton(lockRect, view.LockPlate).onClick.AddListener(() => OnToggleLock(line));
            return view;
        }

        private static RectTransform Heading(RectTransform root, string text, float y)
        {
            TMP_Text label = NewText("Heading", root, text, 40f, BestColor, TextAlignmentOptions.Left);
            Place(label.rectTransform, 20f, y, 300f, 50f);
            return label.rectTransform;
        }

        private void BuildOdds(RectTransform root)
        {
            RectTransform back = NewPlate("OddsPanel", root, DarkPlate, 4f, 30f, 180f, 1020f, 1525f, Color.white, out Image plate);
            plate.raycastTarget = true;
            oddsPanel = back.gameObject;
            oddsRect = back;

            RectTransform viewport = NewGroup("Viewport", back, 40f, 36f, 940f, 1453f);
            Stretch(viewport);
            viewport.offsetMin = new Vector2(40f, 36f);
            viewport.offsetMax = new Vector2(-40f, -36f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);

            TMP_Text text = NewText("Text", viewport, string.Empty, 38f, Color.white, TextAlignmentOptions.TopLeft);
            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = new Vector2(0f, 1f);
            textRect.anchorMax = new Vector2(1f, 1f);
            textRect.pivot = new Vector2(0.5f, 1f);
            textRect.anchoredPosition = Vector2.zero;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = BuildOddsText();
            oddsText = text;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = textRect;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            oddsPanel.SetActive(false);
        }

        private void SetOdds(bool show)
        {
            oddsPanel.SetActive(show);
            oddsLabel.text = show ? "닫기" : "확률표";
            if (!show)
                return;

            // 높이는 <b>켜진 뒤에</b> 잰다. 꺼진 채로 재면 TMP 가 아직 깨어나지 않아 실제의 1/10 쯤이 나오고,
            // 내용이 뷰포트보다 작은 것이 되어 스크롤이 안 된다(2026-12-23 실제로 348 / 3247 이었다).
            RectTransform content = oddsText.rectTransform;
            content.sizeDelta = new Vector2(0f, oddsText.GetPreferredValues(oddsText.text, content.rect.width, 0f).y + 40f);
            content.anchoredPosition = Vector2.zero;
        }

        /// <summary>확률표. 굴림과 같은 표(<see cref="SynergyCatalog"/>)를 읽는다 — 표기와 실제가 어긋날 수 없다.</summary>
        private static string BuildOddsText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<size=52><color=#FFD440>BEST 보정</color></size>");
            sb.Append("리롤에 쓴 티켓 1장마다 BEST 확률이 ")
                .Append(SynergyRules.FormatBp(SynergyRules.BestChancePerTicketBp)).Append(" 오르고, 최대 ")
                .Append(SynergyRules.FormatBp(SynergyRules.BestChanceCapBp)).Append("(티켓 ")
                .Append(SynergyRules.TicketsToCap).AppendLine("장)에서 멈춥니다.");
            sb.AppendLine("BEST 가 나오면 이번에 굴린 줄 중 1줄이 최고 수치가 되고, 확률은 0% 로 돌아갑니다.");
            sb.AppendLine("계열마다 따로 쌓이고, 같은 계열의 프리셋끼리는 공유합니다. 잠근 줄은 굴리지 않습니다.");
            sb.AppendLine();
            sb.AppendLine("<size=52><color=#FFD440>리롤 비용</color></size>");
            sb.Append("기본 ").Append(SynergyRules.BaseRerollCost).Append("장 + 잠근 효과 1줄마다 ")
                .Append(SynergyRules.LockedEffectCostStep).Append("장, 조건을 잠그면 ")
                .Append(SynergyRules.LockedConditionCostMultiplier).AppendLine("배.");
            sb.Append("티켓이 모자라면 모자란 티켓 1장마다 골드 ").Append(SynergyRules.GoldPerTicket)
                .AppendLine("으로 메꿀 수 있고, 결과는 같습니다.");
            sb.AppendLine();

            for (int c = 0; c < SynergyRules.CategoryCount; c++)
            {
                var category = (SynergyCategory)c;
                List<SynergyOption> conditions = SynergyCatalog.Pool(category, true);
                List<SynergyOption> effects = SynergyCatalog.Pool(category, false);

                sb.Append("<size=52><color=#").Append(ColorUtility.ToHtmlStringRGB(UISynergyHud.CategoryColor(category)))
                    .Append('>').Append(SynergyText.CategoryName(category)).AppendLine(" 시너지</color></size>");
                sb.Append("<color=#A09CB3>조건 (각 ").Append(Percent(conditions.Count)).AppendLine(")</color>");
                foreach (SynergyOption option in conditions)
                    sb.Append("  ").AppendLine(SynergyText.DescribeRange(option));

                sb.Append("<color=#A09CB3>효과 (줄마다 각 ").Append(Percent(effects.Count)).AppendLine(")</color>");
                foreach (SynergyOption option in effects)
                    sb.Append("  ").AppendLine(SynergyText.DescribeRange(option));

                sb.AppendLine();
            }

            sb.Append("<color=#A09CB3>수치는 범위 안에서 고르게 나옵니다. 왼쪽이 가장 낮은 값, 오른쪽이 BEST 입니다.</color>");
            return sb.ToString();
        }

        private static string Percent(int count)
        {
            if (count <= 0)
                return "0%";

            return SynergyRules.FormatBp(10000 / count);
        }

        // ── 갱신 ───────────────────────────────────────────────

        private void Select(SynergyCategory category)
        {
            if (selected != category)
            {
                selected = category;
                flashLine = NoFlash;
                flashLeft = 0f;
            }

            Refresh();
        }

        private void Refresh()
        {
            SynergyManager manager = SynergyManager.Instance;
            if (manager == null || page == null)
                return;

            int tickets = PointManager.Instance != null ? PointManager.Instance.Get(PointType.SynergyTicket) : 0;
            int gold = PointManager.Instance != null ? PointManager.Instance.Get(PointType.Gold) : 0;
            ticketText.text = tickets.ToString("N0");

            for (int c = 0; c < tabs.Length; c++)
                RefreshTab(tabs[c], (SynergyCategory)c, manager.IsOpen((SynergyCategory)c));

            Color accent = UISynergyHud.CategoryColor(selected);
            bool open = manager.IsOpen(selected);
            RefreshPattern(accent);
            SetIcon(headIcon, selected, 124f, open);
            headName.text = SynergyText.CategoryName(selected) + " 시너지";
            headName.color = accent;
            headInfo.text = SynergyText.CategoryInfo(selected);

            openRoot.SetActive(open);
            closedRoot.SetActive(!open);
            if (open)
            {
                RefreshOpen(manager, accent, tickets, gold);
                return;
            }

            SetIcon(closedIcon, selected, 220f, false);
            closedHint.text = manager.UnlockHint(selected);
        }

        private void RefreshTab(TabView tab, SynergyCategory category, bool open)
        {
            bool on = category == selected;
            tab.Plate.color = on ? UISynergyHud.CategoryColor(category) : PlateColor;
            tab.Icon.color = open ? Color.white : ClosedIconColor;
            tab.Name.color = open || on ? Color.white : MutedText;
            tab.Lock.SetActive(!open);
        }

        private void RefreshOpen(SynergyManager manager, Color accent, int tickets, int gold)
        {
            int openLines = manager.OpenEffectLines;
            int equipped = manager.GetEquippedIndex(selected);
            for (int i = 0; i < presetPlates.Count; i++)
                presetPlates[i].color = i == equipped ? accent : PlateColor;

            SynergyPreset preset = manager.GetPreset(selected, equipped);
            FillLine(condition, preset.Condition, true, flashLine == -1);
            for (int i = 0; i < effects.Count; i++)
            {
                if (i < openLines)
                    FillLine(effects[i], preset.Effects[i], false, flashLine == i);
                else
                    FillClosedLine(effects[i], SynergyRules.EffectLineUnlockStage(i));
            }

            int bp = SynergyRules.BestChanceBp(manager.GetBestSpent(selected));
            bestText.text = SynergyRules.FormatBp(bp) + " / " + SynergyRules.FormatBp(SynergyRules.BestChanceCapBp);
            bestFill.anchorMax = new Vector2(bp / (float)SynergyRules.BestChanceCapBp, 1f);

            RefreshReroll(SynergyRules.CanReroll(preset, openLines), SynergyRules.RerollCost(preset, openLines), tickets, gold);
        }

        private void RefreshReroll(bool canRoll, int cost, int tickets, int gold)
        {
            bool affordable = SynergyRules.TryPay(cost, tickets, gold, out int ticketsUsed, out int goldUsed);

            // 못 내면 티켓 기준으로 보여 준다.
            if (!affordable)
                ticketsUsed = cost;

            Plate plate = canRoll && affordable ? YellowButton : GrayButton;
            rerollPlate.sprite = Art(plate.Path);
            rerollLabel.text = canRoll ? "리롤" : "모두 잠겨 있어요";

            bool showTickets = canRoll && ticketsUsed > 0;
            costTicketIcon.SetActive(showTickets);
            costTicketText.gameObject.SetActive(showTickets);
            costTicketText.text = ticketsUsed.ToString("N0");

            bool showGold = canRoll && goldUsed > 0;
            costGoldIcon.SetActive(showGold);
            costGoldText.gameObject.SetActive(showGold);
            costGoldText.text = goldUsed.ToString("N0");
        }

        private static void FillLine(LineView view, SynergyLine line, bool isCondition, bool flash)
        {
            bool best = !line.IsEmpty && SynergyRules.IsBest(line, isCondition);
            view.Back.color = flash ? FlashPlateColor : best ? BestPlateColor : PlateColor;
            view.ClosedMark.SetActive(false);
            view.LockRoot.SetActive(!line.IsEmpty);
            SetTextArea(view.Text, 40f, 130f);

            string text = SynergyText.Describe(line, isCondition);
            if (string.IsNullOrEmpty(text))
            {
                view.Text.color = MutedText;
                view.Text.text = "리롤하면 옵션이 붙습니다";
                return;
            }

            view.Text.color = Color.white;
            view.Text.text = SynergyText.Emphasize(text) + (best ? " <color=" + SynergyText.EmphasisColor + ">BEST</color>" : string.Empty);
            view.LockPlate.color = line.Locked ? LockedPlateColor : PlateColor;
            view.LockIcon.sprite = Art(line.Locked ? "Upgrade/Icon_Unlock" : "Upgrade/Icon_lock");
        }

        private static void FillClosedLine(LineView view, int stage)
        {
            view.Back.color = ClosedPlateColor;
            view.ClosedMark.SetActive(true);
            view.LockRoot.SetActive(false);
            SetTextArea(view.Text, 125f, 40f);
            view.Text.color = MutedText;
            view.Text.text = "스테이지 " + stage + " 클리어 시 개방";
        }

        private static void SetTextArea(TMP_Text text, float left, float right)
        {
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(left, 6f);
            text.rectTransform.offsetMax = new Vector2(-right, -6f);
        }

        private static void SetIcon(Image image, SynergyCategory category, float visible, bool open)
        {
            image.sprite = SynergyArt.Icon(category);
            image.color = open ? Color.white : ClosedIconColor;
            float size = SynergyArt.RectSize(category, visible);
            image.rectTransform.sizeDelta = new Vector2(size, size);
        }

        // ── 조작 ───────────────────────────────────────────────

        private void OnToggleLock(int line)
        {
            SynergyManager manager = SynergyManager.Instance;
            if (manager == null)
                return;

            manager.ToggleLock(selected, manager.GetEquippedIndex(selected), line);
        }

        private void OnReroll()
        {
            SynergyManager manager = SynergyManager.Instance;
            if (manager == null)
                return;

            int index = manager.GetEquippedIndex(selected);
            if (!manager.CanReroll(selected, index))
            {
                ShowToast("굴릴 줄이 없습니다. 잠금을 풀어 주세요.");
                return;
            }

            int cost = manager.GetRerollCost(selected, index);
            int tickets = PointManager.Instance != null ? PointManager.Instance.Get(PointType.SynergyTicket) : 0;
            int gold = PointManager.Instance != null ? PointManager.Instance.Get(PointType.Gold) : 0;
            if (!SynergyRules.TryPay(cost, tickets, gold, out _, out _))
            {
                ShowToast("시너지 티켓이 부족합니다.\n<size=38>핀볼에서 얻거나, 모자란 만큼 골드로 낼 수 있어요.</size>");
                return;
            }

            SynergyRerollResult result = manager.Reroll(selected, index);
            if (result.BestHit)
            {
                flashLine = result.BestLine;
                flashLeft = BestFlashSeconds;
                ShowToast("BEST!");
            }

            Refresh();
        }

        private void ShowToast(string message)
        {
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            toastText.transform.SetAsLastSibling();
            toastLeft = 1.4f;
        }

        // ── 모양 ───────────────────────────────────────────────

        private static Sprite Art(string path) => Resources.Load<Sprite>("Art/" + path);

        private static GameObject NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static RectTransform NewGroup(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = (RectTransform)NewRect(name, parent).transform;
            Place(rect, x, y, width, height);
            return rect;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            Image image = NewRect(name, parent).AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>보이는 크기가 <paramref name="width"/> x <paramref name="height"/> 인 판. 그림은 <paramref name="scale"/> 배로 그린다.</summary>
        private static RectTransform NewPlate(string name, Transform parent, Plate plate, float scale,
            float x, float y, float width, float height, Color color, out Image image)
        {
            RectTransform rect = NewGroup(name, parent, x, y, width, height);
            image = NewImage("Plate", rect, Art(plate.Path), color);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / scale;
            Stretch(image.rectTransform);
            image.rectTransform.offsetMin = new Vector2(-plate.Pad.x, -plate.Pad.w) * scale;
            image.rectTransform.offsetMax = new Vector2(plate.Pad.z, plate.Pad.y) * scale;
            return rect;
        }

        /// <summary>정사각 그림을 (<paramref name="cx"/>, <paramref name="cy"/>) 중심에 놓는다.</summary>
        private static Image NewIcon(string name, Transform parent, Sprite sprite, float cx, float cy, float size)
        {
            Image image = NewImage(name, parent, sprite, Color.white);
            image.preserveAspect = true;
            Place(image.rectTransform, cx - size * 0.5f, cy - size * 0.5f, size, size);
            return image;
        }

        /// <summary>글꼴은 TMP 기본값 — 이 프로젝트에서는 BM HANNA 다(<c>DevCheatUI</c> 주석).</summary>
        private static TMP_Text NewText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            TextMeshProUGUI label = NewRect(name, parent).AddComponent<TextMeshProUGUI>();

            // 글꼴을 직접 넣는다. 꺼진 dialogView 아래에서 만들면 TMP 가 OnEnable 전이라 글꼴이 비어 있고,
            // 그 상태로 GetPreferredValues 를 부르면 NRE 가 난다.
            label.font = TMP_Settings.defaultFontAsset;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static void ShrinkToFit(TMP_Text text, float minSize)
        {
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = minSize;
            text.enableAutoSizing = true;
        }

        private static Button AddButton(RectTransform rect, Image plate)
        {
            plate.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            return button;
        }

        /// <summary>부모 왼쪽 위에서의 거리로 놓는다. 회전·확대 기준은 가운데다.</summary>
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x + width * 0.5f, -y - height * 0.5f);
        }

        /// <summary>가로 자리는 두고 세로만 부모 가운데에 맞춘다. 부모 높이가 바뀌어도 가운데에 남는다.</summary>
        private static void CenterVertically(Transform target)
        {
            var rect = (RectTransform)target;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 0f);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}

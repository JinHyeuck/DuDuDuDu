using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Core;
using OJ.DI;
using OJ.Lobby;
using OJ.Point;
using OJ.UI;

namespace OJ.Dice
{
    /// <summary>
    /// 카피 선택상자. 선택권(<see cref="PointType.SelectTicket"/>)을 레어·킹 다이스 중 하나의 카피로 바꾼다(1장 = 카피 1장).
    ///
    /// 줄마다 <b>다음 승급 요구 레벨까지의 게이지</b>를 그린다(2026-12-01 사용자 요청, 레퍼런스 흐름).
    /// 꽉 차는 값은 <see cref="DiceCopyGaugeRules"/> 가 정한다 — "이만큼 모으면 승급할 수 있다"가 한눈에 보여야 고르기 쉽다.
    /// 고른 줄은 지금 가진 몫 뒤에 <b>받을 몫을 옅게</b> 덧그린다.
    ///
    /// 받으면 창을 닫고 다이스 탭으로 보낸다. 거기서 레벨업할 수 있는 카드가 바탕색으로 빛나고, 누르면 바로 오른다.
    ///
    /// 틀(창·제목·수량·버튼)은 <see cref="Create"/> 로 굽고(<c>DiceCopySelectPrefabBaker</c>), 다이스 줄은 처음 열 때 코드로 만든다.
    /// </summary>
    public sealed class UIDiceCopySelectDialog : DialogBase
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text ticketText;

        [Tooltip("다이스 줄 바탕. UIReskinInstaller 가 물린다. 비면 단색 사각형이다.")]
        [SerializeField] private Sprite rowSprite;
        [SerializeField] private RectTransform listRoot;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private Button maxButton;
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TMP_Text confirmLabel;

        private static readonly DiceType[] Choices =
        {
            DiceType.Tornado, DiceType.Stun, DiceType.ArmorBreak, DiceType.Wind, DiceType.Time,
            DiceType.KingNormal, DiceType.KingFire, DiceType.KingIce, DiceType.KingThunder, DiceType.KingPoison,
        };

        private const float RowHeight = 112f;
        private const float RowGap = 6f;
        private const float RowWidth = 900f;
        private const float GaugeWidth = 420f;

        private static readonly Color RowColor = new Color(0.82f, 0.82f, 0.95f, 1f);
        private static readonly Color RowSelectedColor = new Color(1f, 0.86f, 0.35f, 1f);
        private static readonly Color GaugeBackColor = new Color(0f, 0f, 0f, 1f);
        private static readonly Color GaugeOwnedColor = new Color(0.36f, 0.86f, 0.46f, 1f);
        private static readonly Color GaugePreviewColor = new Color(0.36f, 0.86f, 0.46f, 0.42f);
        private static readonly Color MutedColor = new Color(0.78f, 0.84f, 0.94f, 1f);

        private sealed class Row
        {
            public DiceType Dice;
            public Image Back;
            public Image Icon;
            public TMP_Text Name;
            public TMP_Text Sub;
            public RectTransform OwnedFill;
            public RectTransform PreviewFill;
            public Image PreviewImage;
            public TMP_Text Count;
        }

        private readonly List<Row> rows = new List<Row>();
        private int selected = -1;
        private int amount;

        protected override void OnLoad()
        {
            UseBackBtn = true;

            if (minusButton != null) minusButton.onClick.AddListener(() => SetAmount(amount - 1));
            if (plusButton != null) plusButton.onClick.AddListener(() => SetAmount(amount + 1));
            if (maxButton != null) maxButton.onClick.AddListener(() => SetAmount(Tickets()));
            if (cancelButton != null) cancelButton.onClick.AddListener(Exit);
            if (confirmButton != null) confirmButton.onClick.AddListener(OnClickConfirm);

            BuildRows();
        }

        /// <summary>선택권으로 연다. 가진 선택권이 없어도 열린다(게이지는 볼 수 있고 받기만 막힌다).</summary>
        public void Open()
        {
            selected = -1;
            amount = Tickets() > 0 ? 1 : 0;
            Enter();
            Refresh();
        }

        protected override void OnEnter()
        {
            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged += OnPointChanged;
        }

        protected override void OnExit()
        {
            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged -= OnPointChanged;
        }

        private void Update()
        {
            // 받을 몫이 숨 쉬듯 깜빡여야 "이만큼 더 찬다"로 읽힌다.
            if (selected < 0 || selected >= rows.Count)
                return;

            Image preview = rows[selected].PreviewImage;
            if (preview == null)
                return;

            Color c = GaugePreviewColor;
            c.a = 0.3f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));
            preview.color = c;
        }

        private void OnPointChanged(PointType type, int value)
        {
            Refresh();
        }

        private static int Tickets()
        {
            return PointManager.Instance != null ? PointManager.Instance.Get(PointType.SelectTicket) : 0;
        }

        private void SetAmount(int value)
        {
            amount = Mathf.Clamp(value, Tickets() > 0 ? 1 : 0, Tickets());
            Refresh();
        }

        private void Select(int index)
        {
            selected = index;
            if (amount <= 0 && Tickets() > 0)
                amount = 1;
            Refresh();
        }

        private void Refresh()
        {
            int tickets = Tickets();
            amount = Mathf.Clamp(amount, tickets > 0 ? 1 : 0, tickets);

            if (ticketText != null)
                ticketText.SetText("보유한 다이스 선택권 {0}장  (1장 = 고른 다이스 1개)", tickets);

            if (amountText != null)
                amountText.SetText("{0}", amount);

            for (int i = 0; i < rows.Count; i++)
                RefreshRow(rows[i], i == selected ? amount : 0, i == selected);

            bool can = selected >= 0 && amount > 0;
            if (confirmButton != null)
                confirmButton.interactable = can;

            if (confirmLabel != null)
                confirmLabel.SetText(selected < 0 ? "다이스를 골라요" : "받기");

            if (minusButton != null) minusButton.interactable = amount > 1;
            if (plusButton != null) plusButton.interactable = amount < tickets;
            if (maxButton != null) maxButton.interactable = amount < tickets;
        }

        private static void RefreshRow(Row row, int adding, bool isSelected)
        {
            DiceType dice = row.Dice;
            int level = DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(dice) : 1;
            int tier = PromotionManager.Instance != null ? PromotionManager.Instance.GetTier(dice) : 0;
            int maxTier = PromotionRules.MaxTier(PromotionManager.IsBasic(dice));
            int target = DiceCopyGaugeRules.NextPromotionLevel(level, tier, maxTier, Define.MaxDiceLevel);
            int need = DiceCopyGaugeRules.CopiesToLevel(level, target);
            int owned = PointManager.Instance != null ? PointManager.Instance.Get(PointManager.ToScrollType(dice)) : 0;
            bool isOwned = DiceOwnershipManager.Instance == null || DiceOwnershipManager.Instance.IsOwned(dice);
            bool promotionLeft = false;
            for (int t = tier + 1; t <= maxTier; t++)
                promotionLeft |= PromotionRules.RequiredDiceLevel(t) == target;

            DiceCopyGaugeRules.Fill(owned, adding, need, out float ownedFill, out float addedFill);

            if (row.Back != null)
                row.Back.color = isSelected ? RowSelectedColor : RowColor;

            if (row.Icon != null)
                row.Icon.sprite = DiceMetaDataProvider.GetIcon(dice);

            if (row.Name != null)
                row.Name.SetText(PromotionText.DiceName(dice));

            if (row.Sub != null)
            {
                string levelPart = isOwned ? "Lv." + level : "미보유";
                string goal = level >= Define.MaxDiceLevel
                    ? "최대 레벨"
                    : (promotionLeft ? "Lv." + target + " 승급까지" : "Lv." + target + " 까지");
                row.Sub.SetText(levelPart + "   " + goal);
            }

            SetFill(row.OwnedFill, 0f, ownedFill);
            SetFill(row.PreviewFill, ownedFill, ownedFill + addedFill);
            if (row.PreviewImage != null && !isSelected)
                row.PreviewImage.color = GaugePreviewColor;

            if (row.Count != null)
            {
                row.Count.SetText(adding > 0
                    ? "<color=#CFFFD0>" + (owned + adding) + "</color> / " + need
                    : owned + " / " + need);
            }
        }

        private static void SetFill(RectTransform fill, float from, float to)
        {
            if (fill == null)
                return;

            fill.anchorMin = new Vector2(Mathf.Clamp01(from), 0f);
            fill.anchorMax = new Vector2(Mathf.Clamp01(to), 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            fill.gameObject.SetActive(to > from);
        }

        private void OnClickConfirm()
        {
            PointManager points = PointManager.Instance;
            if (points == null || selected < 0 || selected >= rows.Count || amount <= 0)
                return;

            DiceType dice = rows[selected].Dice;
            if (!points.TrySpend(PointType.SelectTicket, amount))
                return;

            points.Add(PointManager.ToScrollType(dice), amount);

            Exit();

            // 받은 카피를 바로 쓰게 다이스 탭으로 보낸다. 가방과 그 설명 창은 그 위에 떠 있으니 닫는다.
            GameContainer.UI?.Hide<OJ.Bag.UIItemDetailPopup>();
            GameContainer.UI?.Hide<OJ.Bag.UIItemDialog>();
            var received = new[] { new PointRewardEntry(PointManager.ToScrollType(dice), amount) };
            UIRareDiceReveal.Play(received, null, () =>
            {
                LobbyLayoutController lobby = FindFirstObjectByType<LobbyLayoutController>();
                if (lobby != null)
                    lobby.ShowTab(LobbyTab.Bullet);
            });
        }

        // ── 줄 (런타임) ─────────────────────────────────────────────────

        private void BuildRows()
        {
            if (listRoot == null || rows.Count > 0)
                return;

            TMP_FontAsset font = titleText != null ? titleText.font : null;
            float top = -RowHeight * 0.5f;

            for (int i = 0; i < Choices.Length; i++)
            {
                int index = i;
                var row = new Row { Dice = Choices[i] };

                Image back = CreateImage("Row_" + Choices[i], listRoot, RowColor);
                SetRect(back.rectTransform, new Vector2(RowWidth, RowHeight), new Vector2(0f, top - i * (RowHeight + RowGap)));
                back.rectTransform.anchorMin = back.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                back.raycastTarget = true;
                if (rowSprite != null)
                {
                    back.sprite = rowSprite;
                    back.type = Image.Type.Sliced;
                    back.pixelsPerUnitMultiplier = 1f / 3f;
                }

                Button button = back.gameObject.AddComponent<Button>();
                button.targetGraphic = back;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => Select(index));
                row.Back = back;

                row.Icon = CreateImage("Icon", back.transform, Color.white);
                row.Icon.preserveAspect = true;
                row.Icon.raycastTarget = false;
                SetRect(row.Icon.rectTransform, new Vector2(92f, 92f), new Vector2(-RowWidth * 0.5f + 62f, 0f));

                row.Name = CreateText("Name", back.transform, string.Empty, 34f, TextAlignmentOptions.MidlineLeft, Color.white, font);
                SetRect(row.Name.rectTransform, new Vector2(330f, 46f), new Vector2(-RowWidth * 0.5f + 290f, 22f));

                row.Sub = CreateText("Sub", back.transform, string.Empty, 24f, TextAlignmentOptions.MidlineLeft, MutedColor, font);
                SetRect(row.Sub.rectTransform, new Vector2(330f, 34f), new Vector2(-RowWidth * 0.5f + 290f, -24f));

                float gaugeX = RowWidth * 0.5f - GaugeWidth * 0.5f - 24f;
                Image gauge = CreateImage("Gauge", back.transform, GaugeBackColor);
                gauge.raycastTarget = false;
                SetRect(gauge.rectTransform, new Vector2(GaugeWidth, 40f), new Vector2(gaugeX, -14f));

                Image owned = CreateImage("Owned", gauge.transform, GaugeOwnedColor);
                owned.raycastTarget = false;
                row.OwnedFill = owned.rectTransform;

                row.PreviewImage = CreateImage("Preview", gauge.transform, GaugePreviewColor);
                row.PreviewImage.raycastTarget = false;
                row.PreviewFill = row.PreviewImage.rectTransform;

                row.Count = CreateText("Count", gauge.transform, string.Empty, 26f, TextAlignmentOptions.Center, Color.white, font);
                Stretch(row.Count.rectTransform);

                TMP_Text caption = CreateText("Caption", back.transform, "다음 승급까지", 22f, TextAlignmentOptions.MidlineLeft, MutedColor, font);
                SetRect(caption.rectTransform, new Vector2(GaugeWidth, 30f), new Vector2(gaugeX, 26f));

                rows.Add(row);
            }
        }

        // ── 굽기 (에디터 전용: DiceCopySelectPrefabBaker) ───────────────

        private static readonly Color OverlayColor = new Color(0.015f, 0.025f, 0.08f, 0.86f);
        private static readonly Color PanelColor = new Color(0.075f, 0.10f, 0.22f, 1f);
        private static readonly Color ConfirmColor = new Color(0.24f, 0.62f, 0.34f, 1f);
        private static readonly Color CancelColor = new Color(0.16f, 0.22f, 0.38f, 1f);
        private static readonly Color StepColor = new Color(0.20f, 0.28f, 0.50f, 1f);

        private const float PanelHeight = 1660f;

        /// <summary>에디터 굽기 전용. 창 틀만 만든다(다이스 줄은 런타임).</summary>
        public static UIDiceCopySelectDialog Create(Transform parent, TMP_FontAsset font)
        {
            GameObject root = CreateRect("UIDiceCopySelectDialog", parent);
            Stretch(root.GetComponent<RectTransform>());

            GameObject view = CreateRect("DialogView", root.transform);
            Stretch(view.GetComponent<RectTransform>());
            Image overlay = view.AddComponent<Image>();
            overlay.color = OverlayColor;
            overlay.raycastTarget = true;

            UIDiceCopySelectDialog dialog = root.AddComponent<UIDiceCopySelectDialog>();
            dialog.dialogView = view;
            dialog.UseBackBtn = true;

            Image panel = CreateImage("Panel", view.transform, PanelColor);
            SetRect(panel.rectTransform, new Vector2(960f, PanelHeight), Vector2.zero);

            float y = PanelHeight * 0.5f;

            dialog.titleText = CreateText("Title", panel.transform, "다이스 선택", 48f, TextAlignmentOptions.Center, Color.white, font);
            SetRect(dialog.titleText.rectTransform, new Vector2(860f, 70f), new Vector2(0f, y - 60f));

            dialog.ticketText = CreateText("Tickets", panel.transform, string.Empty, 28f, TextAlignmentOptions.Center, MutedColor, font);
            SetRect(dialog.ticketText.rectTransform, new Vector2(860f, 40f), new Vector2(0f, y - 118f));

            float listHeight = Choices.Length * (RowHeight + RowGap);
            GameObject list = CreateRect("List", panel.transform);
            dialog.listRoot = list.GetComponent<RectTransform>();
            SetRect(dialog.listRoot, new Vector2(RowWidth, listHeight), new Vector2(0f, y - 150f - listHeight * 0.5f));

            float stepY = y - 150f - listHeight - 70f;
            dialog.minusButton = CreateButton("Minus", panel.transform, "-", StepColor, font, out _);
            SetRect(dialog.minusButton.GetComponent<RectTransform>(), new Vector2(110f, 90f), new Vector2(-250f, stepY));

            Image amountBack = CreateImage("AmountBack", panel.transform, GaugeBackColor);
            SetRect(amountBack.rectTransform, new Vector2(200f, 90f), new Vector2(-90f, stepY));
            dialog.amountText = CreateText("Amount", amountBack.transform, "1", 42f, TextAlignmentOptions.Center, Color.white, font);
            Stretch(dialog.amountText.rectTransform);

            dialog.plusButton = CreateButton("Plus", panel.transform, "+", StepColor, font, out _);
            SetRect(dialog.plusButton.GetComponent<RectTransform>(), new Vector2(110f, 90f), new Vector2(70f, stepY));

            dialog.maxButton = CreateButton("Max", panel.transform, "최대", StepColor, font, out _);
            SetRect(dialog.maxButton.GetComponent<RectTransform>(), new Vector2(160f, 90f), new Vector2(230f, stepY));

            float buttonY = -PanelHeight * 0.5f + 90f;
            dialog.cancelButton = CreateButton("CancelButton", panel.transform, "닫기", CancelColor, font, out _);
            SetRect(dialog.cancelButton.GetComponent<RectTransform>(), new Vector2(360f, 108f), new Vector2(-196f, buttonY));

            dialog.confirmButton = CreateButton("ConfirmButton", panel.transform, "받기", ConfirmColor, font, out dialog.confirmLabel);
            SetRect(dialog.confirmButton.GetComponent<RectTransform>(), new Vector2(360f, 108f), new Vector2(196f, buttonY));
            ColorBlock colors = dialog.confirmButton.colors;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.85f);
            dialog.confirmButton.colors = colors;

            return dialog;
        }

        private static GameObject CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            Image image = CreateRect(name, parent).AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size,
            TextAlignmentOptions align, Color color, TMP_FontAsset font)
        {
            TextMeshProUGUI label = CreateRect(name, parent).AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = align;
            label.color = color;
            if (font != null)
                label.font = font;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        private static Button CreateButton(string name, Transform parent, string text, Color color,
            TMP_FontAsset font, out TMP_Text label)
        {
            Image background = CreateImage(name, parent, color);
            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;

            label = CreateText("Label", background.transform, text, 38f, TextAlignmentOptions.Center, Color.white, font);
            Stretch(label.rectTransform);
            return button;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rect, Vector2 size, Vector2 anchoredPosition)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;
        }
    }
}

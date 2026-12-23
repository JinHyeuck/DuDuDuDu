using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Dice;
using OJ.EventMinigame;
using OJ.Point;
using OJ.UI;

namespace OJ.Bag
{
    /// <summary>
    /// 재화·다이스 아이콘을 누르면 뜨는 작은 설명 창. 이름·그림·보유량·설명 아래에 <b>획득처와 소비처를 컨텐츠별 칸</b>으로
    /// 늘어놓고, 칸을 누르면 그곳으로 간다. 잠긴 컨텐츠는 언제 열리는지 적는다(<see cref="ItemShortcut"/>).
    ///
    /// <b>가방과 별개의 창이다.</b> 가방 안에 끼워 넣으면 백키가 가방째 닫혀 버린다 —
    /// 따로 두면 백키 스택에 가방 위로 쌓여서 이 창만 먼저 닫힌다.
    ///
    /// <b>프리팹은 위쪽(이름~설명)만 굽는다.</b> 획득처·소비처는 재화마다 칸 수가 달라 열 때 코드로 만들고,
    /// 그만큼 판을 키운다.
    /// </summary>
    public sealed class UIItemDetailPopup : DialogBase
    {
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private TMP_Text descriptionText;

        // 굽힌 판의 치수(LobbyPsdLayout.Detail). 창 한가운데가 0 이다.
        private const float InnerBottom = -153f;

        private const int ChipColumns = 3;
        private const float ChipWidth = 226f;
        private const float ChipHeight = 84f;
        private const float ChipGap = 12f;
        private const float HeadingHeight = 50f;
        private const float SectionGap = 16f;
        private const float UseButtonHeight = 116f;
        /// <summary>다이스 설명은 두 줄까지 적는다.</summary>
        private const float SecondLine = 40f;

        private static readonly Color HeadingColor = new Color(1f, 0.83f, 0.25f, 1f);
        private static readonly Color ChipColor = new Color(0.45f, 0.47f, 0.75f, 1f);
        private static readonly Color LockedChipColor = new Color(0.24f, 0.24f, 0.33f, 1f);
        private static readonly Color LockedText = new Color(0.66f, 0.66f, 0.76f, 1f);

        private RectTransform panel;
        private RectTransform innerBox;
        private Vector2 panelSize;
        private Vector2 innerSize;
        private Vector2 descriptionSize;
        private readonly Dictionary<RectTransform, Vector2> basePositions = new Dictionary<RectTransform, Vector2>();
        private RectTransform guide;

        protected override void OnLoad()
        {
            UseBackBtn = true;

            Transform view = dialogView.transform;
            panel = view.Find("Panel") as RectTransform;
            innerBox = view.Find("InnerBox") as RectTransform;
            if (panel == null || innerBox == null)
            {
                Debug.LogError("[재화 설명] 프리팹에 Panel·InnerBox 가 없다. 획득처·소비처를 그리지 않는다.");
                return;
            }

            panelSize = panel.sizeDelta;
            innerSize = innerBox.sizeDelta;
            descriptionSize = descriptionText.rectTransform.sizeDelta;
            descriptionText.textWrappingMode = TextWrappingModes.Normal;

            // 뒷배경(전체 화면)과 판은 가운데에 둔 채 크기만 바꾸고, 나머지는 판이 자란 만큼 위로 옮긴다.
            foreach (Transform child in view)
            {
                var rect = child as RectTransform;
                if (rect != null && rect != panel && rect.anchorMin == rect.anchorMax)
                    basePositions[rect] = rect.anchoredPosition;
            }

            guide = NewRect("Guide", view);
        }

        public void Open(PointType type)
        {
            // "열린 이벤트 재화" 표지는 오늘 열린 이벤트의 재화로 푼다. 보유량도 그쪽에 쌓인다.
            type = EventCurrencyRules.ResolveReward(type, EventMinigameClock.UtcNow);
            bool random = DiceCopyRewards.IsRandom(type);

            if (icon != null)
                icon.enabled = RandomDiceIconCycle.Attach(icon, type);

            if (nameText != null)
                nameText.text = PointRewardUtility.GetPointName(type);

            if (amountText != null)
            {
                // 무작위 다이스는 받는 순간 다른 것이 되므로 가진 수가 늘 0 이다.
                int amount = PointManager.Instance != null ? PointManager.Instance.Get(type) : 0;
                amountText.text = random ? string.Empty : "보유한 수량 : " + amount.ToString("N0");
            }

            if (descriptionText != null)
                descriptionText.text = Describe(type);

            // 선택권만 여기서 쓴다 — 쓰는 화면(카피 선택상자)으로 바로 잇는다. 다른 재화는 버튼이 없다.
            SetUseButton(type == PointType.SelectTicket);

            if (panel != null)
                Arrange(type);

            Enter();
        }

        private static string Describe(PointType type)
        {
            if (type == PointType.RandomBasicCopy)
                return "받는 순간 일반 다이스 중 하나로 정해져요.";
            if (DiceCopyRewards.IsRandom(type))
                return "받는 순간 레어 다이스 중 하나로 정해져요.";

            string text = PointRewardUtility.GetPointDescription(type);
            if (!PointRewardUtility.TryGetCopyDice(type, out DiceType dice))
                return text;

            // 다이스는 무엇을 하는 다이스인지까지 말한다. 수치는 지금 레벨 기준이다.
            int level = DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(dice) : 1;
            string trait = DiceTraitText.Short(dice, Mathf.Max(1, level), null);
            string grade = DiceCopyRewards.IsRare(type) ? "레어 다이스" : "일반 다이스";
            return string.IsNullOrEmpty(trait) ? grade + "\n" + text : grade + ", " + trait + "\n" + text;
        }

        // ── 획득처·소비처 ─────────────────────────────────────

        private void Arrange(PointType type)
        {
            for (int i = guide.childCount - 1; i >= 0; i--)
            {
                GameObject old = guide.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }

            float line = descriptionText.text.Contains("\n") ? SecondLine : 0f;
            float use = type == PointType.SelectTicket ? UseButtonHeight : 0f;

            float height = 0f;
            if (ItemGuideRules.HasGuide(type))
            {
                height = AddSection("획득처", ItemGuideRules.Sources(type), SectionGap, "지금은 얻을 수 있는 곳이 없어요");
                height = AddSection("소비처", ItemGuideRules.Uses(type), height + SectionGap, "아직 쓸 수 있는 곳이 없어요");
            }

            // 판은 가운데에 둔 채 키운다. 위쪽 내용은 자란 만큼의 절반 위로, 획득처는 안쪽 판 바로 아래로.
            float grown = line + use + height;
            panel.sizeDelta = panelSize + new Vector2(0f, grown);

            foreach (KeyValuePair<RectTransform, Vector2> pair in basePositions)
            {
                if (pair.Key != null)
                    pair.Key.anchoredPosition = pair.Value + new Vector2(0f, grown * 0.5f);
            }

            innerBox.sizeDelta = innerSize + new Vector2(0f, line);
            innerBox.anchoredPosition += new Vector2(0f, -line * 0.5f);
            descriptionText.rectTransform.sizeDelta = descriptionSize + new Vector2(0f, line);
            descriptionText.rectTransform.anchoredPosition += new Vector2(0f, -line * 0.5f);

            float bottom = InnerBottom + grown * 0.5f - line;
            if (useButton != null)
                ((RectTransform)useButton.transform).anchoredPosition = new Vector2(0f, bottom - UseButtonHeight * 0.5f - 4f);

            guide.anchoredPosition = new Vector2(0f, bottom - use);
            UIButtonPress.AttachToChildren(guide.gameObject);
        }

        /// <summary>제목과 칸들을 <paramref name="top"/>(아래로 +)부터 놓고 끝난 자리를 돌려준다.</summary>
        private float AddSection(string heading, IReadOnlyList<ItemPlace> places, float top, string empty)
        {
            const float width = ChipColumns * ChipWidth + (ChipColumns - 1) * ChipGap;

            TMP_Text title = NewText("Heading", guide, heading, 34f, HeadingColor, TextAlignmentOptions.Left);
            PlaceTop(title.rectTransform, -width * 0.5f + 100f + 6f, top, 200f, HeadingHeight);
            top += HeadingHeight;

            if (places.Count == 0)
            {
                TMP_Text none = NewText("Empty", guide, empty, 30f, LockedText, TextAlignmentOptions.Left);
                PlaceTop(none.rectTransform, 6f, top, width, HeadingHeight);
                return top + HeadingHeight;
            }

            for (int i = 0; i < places.Count; i++)
            {
                float x = -width * 0.5f + ChipWidth * 0.5f + (i % ChipColumns) * (ChipWidth + ChipGap);
                AddChip(places[i], x, top + (i / ChipColumns) * (ChipHeight + ChipGap));
            }

            int rows = (places.Count + ChipColumns - 1) / ChipColumns;
            return top + rows * ChipHeight + (rows - 1) * ChipGap;
        }

        private void AddChip(ItemPlace place, float x, float top)
        {
            ItemShortcut.State state = ItemShortcut.StateOf(place);

            RectTransform rect = NewRect("Chip_" + place, guide);
            PlaceTop(rect, x, top, ChipWidth, ChipHeight);

            // 판 그림은 사방 3px 이 비어 있다. 3배로 그리므로 9 만큼 밖으로 넓힌다.
            RectTransform plateRect = NewRect("Plate", rect);
            Stretch(plateRect, -9f);
            Image plate = plateRect.gameObject.AddComponent<Image>();
            plate.sprite = Resources.Load<Sprite>("Art/InfinityMode/Infinity_Popup_Number_Normal");
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 1f / 3f;
            plate.color = state.Open ? ChipColor : LockedChipColor;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.onClick.AddListener(() => ItemShortcut.Go(place));

            TMP_Text label = NewText("Name", rect, ItemGuideRules.Name(place), 32f, state.Open ? Color.white : LockedText,
                TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 8f);
            if (state.Open)
                return;

            label.rectTransform.offsetMin = new Vector2(8f, 36f);
            label.rectTransform.offsetMax = new Vector2(-8f, -6f);
            TMP_Text when = NewText("When", rect, state.Short, 23f, HeadingColor, TextAlignmentOptions.Center);
            Stretch(when.rectTransform, 8f);
            when.rectTransform.offsetMax = new Vector2(-8f, -46f);
            when.enableAutoSizing = true;
            when.fontSizeMin = 16f;
            when.fontSizeMax = 23f;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private TMP_Text NewText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            TextMeshProUGUI label = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = descriptionText.font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>가로는 부모 가운데 기준, 세로는 부모 자리에서 아래로 잰 거리로 놓는다.</summary>
        private static void PlaceTop(RectTransform rect, float x, float top, float width, float height)
        {
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -top - height * 0.5f);
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private Button useButton;

        /// <summary>
        /// "사용" 버튼. 프리팹을 다시 굽지 않으려고 처음 필요할 때 코드로 만든다(설명 글 바로 아래).
        /// </summary>
        private void SetUseButton(bool on)
        {
            if (useButton == null)
            {
                if (!on || descriptionText == null)
                    return;

                RectTransform desc = descriptionText.rectTransform;
                var go = new GameObject("UseButton", typeof(RectTransform), typeof(Image), typeof(Button));
                go.layer = desc.gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(desc.parent, false);
                rect.anchorMin = desc.anchorMin;
                rect.anchorMax = desc.anchorMax;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(300f, 96f);
                // 세로 자리는 Arrange 가 판 크기에 맞춰 정한다.

                var back = go.GetComponent<Image>();
                back.color = new Color(0.24f, 0.62f, 0.34f, 1f);
                useButton = go.GetComponent<Button>();
                useButton.targetGraphic = back;
                useButton.onClick.AddListener(OnClickUse);

                var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelGo.layer = go.layer;
                var labelRect = (RectTransform)labelGo.transform;
                labelRect.SetParent(rect, false);
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
                var label = labelGo.GetComponent<TextMeshProUGUI>();
                label.font = descriptionText.font;
                label.fontSize = 38f;
                label.alignment = TextAlignmentOptions.Center;
                label.color = Color.white;
                label.raycastTarget = false;
                label.text = "사용";
            }

            useButton.gameObject.SetActive(on);
            useButton.interactable = PointManager.Instance == null || PointManager.Instance.Get(PointType.SelectTicket) > 0;
        }

        private void OnClickUse()
        {
            OJ.Dice.UIDiceCopySelectDialog dialog = OJ.DI.GameContainer.UI?.Get<OJ.Dice.UIDiceCopySelectDialog>();
            if (dialog != null)
                dialog.Open();
        }
    }
}

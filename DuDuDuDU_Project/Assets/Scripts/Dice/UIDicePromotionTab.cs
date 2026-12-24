using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Core;

namespace OJ.Dice
{
    /// <summary>
    /// 다이스 화면의 "승급" 탭 내용(2026-12-01 사용자 스케치).
    ///
    /// <list type="bullet">
    /// <item><description>위 왼쪽: <b>승급 큐</b> 칸 — 지금 승급 중인 다이스와 그 아래 교체 잠금 남은 시간.</description></item>
    /// <item><description>위 오른쪽: <b>승급 진행도</b> — 이번 단계 미션(C, B, A)마다 막대.</description></item>
    /// <item><description>아래: <b>승급 대기</b> — 레벨이 차서 승급할 수 있는 다이스. 누르면 시작 확인 창(<see cref="PromotionRegisterFlow"/>).</description></item>
    /// </list>
    ///
    /// 승급에는 시간이 들지 않는다. 등록하면 미션 집계가 시작되고 다 채우면 바로 오른다(<see cref="PromotionManager"/>).
    /// 프리팹을 다시 굽지 않으려고 <see cref="UIDiceGrowthPage"/> 가 목록 칸 안에 코드로 만든다.
    /// </summary>
    public sealed class UIDicePromotionTab : MonoBehaviour
    {
        private const string BoxArt = "InfinityMode/Infinity_Popup_Bg_Light";
        private const string DarkArt = "InfinityMode/Infinity_Popup_Bg_Dark";
        private static readonly Color TitleColor = new Color32(0xFF, 0xE2, 0x3F, 0xFF);
        private static readonly Color BarColor = new Color(0.42f, 0.78f, 1f, 1f);
        private static readonly Color BarDoneColor = new Color32(0x78, 0xFE, 0x04, 0xFF);
        private static readonly Color MutedColor = new Color(0.78f, 0.84f, 0.94f, 1f);

        private const int MaxMissionRows = 3;
        private const float HeaderHeight = 430f;

        private TMP_FontAsset font;

        private Image queueIcon;
        private TMP_Text queueEmptyText;
        private TMP_Text queueTierText;
        private TMP_Text lockText;
        private TMP_Text progressTitle;
        private TMP_Text progressEmptyText;
        private readonly List<MissionRow> missionRows = new List<MissionRow>();
        private RectTransform waitingContent;
        private TMP_Text waitingEmptyText;
        private readonly List<UIDiceGrowthItem> cards = new List<UIDiceGrowthItem>();
        private UIDiceGrowthItem cardPrefab;

        private float nextLockRefresh;

        private sealed class MissionRow
        {
            public GameObject Root;
            public TMP_Text Name;
            public RectTransform Fill;
            public Image FillImage;
            public TMP_Text Count;
        }

        /// <summary>그 다이스를 대기 목록에 올리는가: 레벨이 차서 등록할 수 있거나, 다른 다이스의 교체 잠금 때문에만 막혔다.</summary>
        public static bool IsWaiting(PromotionRegisterResult result)
        {
            return result == PromotionRegisterResult.Ok || result == PromotionRegisterResult.ReplaceLocked;
        }

        /// <summary>
        /// <paramref name="itemPrefab"/>·<paramref name="referenceGrid"/> 는 다이스 탭의 카드 프리팹과 그리드다 — 대기 목록을 다이스 탭과 같은
        /// 카드·같은 칸 크기·같은 간격으로 깐다(2026-12-01 사용자: "승급창 레이아웃도 다이스 레이아웃 참고").
        /// </summary>
        public static UIDicePromotionTab Create(RectTransform parent, TMP_FontAsset font, UIDiceGrowthItem itemPrefab, GridLayoutGroup referenceGrid)
        {
            var go = new GameObject("PromotionTab", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            Stretch(rect, 18f);

            var tab = go.AddComponent<UIDicePromotionTab>();
            tab.font = font;
            tab.cardPrefab = itemPrefab;
            tab.Build(rect, referenceGrid);
            return tab;
        }

        private void OnEnable()
        {
            if (PromotionManager.Instance != null)
                PromotionManager.Instance.OnChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (PromotionManager.Instance != null)
                PromotionManager.Instance.OnChanged -= Refresh;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextLockRefresh)
                return;

            nextLockRefresh = Time.unscaledTime + 1f;
            RefreshLock();
        }

        // ── 그리기 ─────────────────────────────────────────────────────

        public void Refresh()
        {
            if (queueIcon == null)
                return;

            PromotionManager manager = PromotionManager.Instance;
            bool queued = manager != null && manager.TryGetQueue(out _);
            PromotionQueueView queue = default;
            if (queued)
                manager.TryGetQueue(out queue);

            // 큐 칸
            queueIcon.gameObject.SetActive(queued);
            queueTierText.gameObject.SetActive(queued);
            queueEmptyText.gameObject.SetActive(!queued);
            if (queued)
            {
                queueIcon.sprite = DiceMetaDataProvider.GetIcon(queue.DiceType);
                queueTierText.SetText(PromotionText.DiceName(queue.DiceType) + "\n"
                    + (queue.TargetTier - 1) + "단계 > " + queue.TargetTier + "단계");
            }

            RefreshLock();
            RefreshMissions(manager, queued, queue);
            RefreshWaiting(manager, queued ? queue.DiceType : DiceType.Max);
        }

        private void RefreshLock()
        {
            if (lockText == null)
                return;

            PromotionManager manager = PromotionManager.Instance;
            if (manager == null || !manager.HasQueue)
            {
                lockText.SetText("아래에서 다이스를 골라\n승급을 시작해요");
                return;
            }

            TimeSpan left = manager.ReplaceLockRemaining(DateTime.UtcNow);
            lockText.SetText(left > TimeSpan.Zero
                ? "<color=#FFE27A>" + PromotionText.FormatLock(left) + "</color>\n뒤에 교체 가능"
                : "<color=#CFFFD0>다른 다이스로\n교체 가능</color>");
        }

        private void RefreshMissions(PromotionManager manager, bool queued, PromotionQueueView queue)
        {
            int used = 0;

            if (queued)
            {
                int slot = PromotionManager.SlotOf(queue.DiceType);
                progressTitle.SetText("승급 진행도  <size=26><color=#C9D6EE>" + queue.TargetTier + "단계 미션</color></size>");

                for (int i = 0; i < PromotionRules.MissionCount && used < MaxMissionRows; i++)
                {
                    var mission = (PromotionMission)i;
                    int need = PromotionRules.Requirement(slot, mission, queue.TargetTier);
                    if (need <= 0)
                        continue;

                    SetMission(missionRows[used++], PromotionText.MissionName(mission), manager.GetProgress(mission), need);
                }

                PromotionOwned owned = PromotionRules.AssignedOwned(slot, queue.TargetTier);
                if (owned != PromotionOwned.None && used < MaxMissionRows)
                    SetMission(missionRows[used++], PromotionText.OwnedName(owned), manager.GetOwnedValue(owned),
                        PromotionRules.OwnedRequirement(owned));
            }
            else
            {
                progressTitle.SetText("승급 진행도");
            }

            for (int i = used; i < missionRows.Count; i++)
                missionRows[i].Root.SetActive(false);

            progressEmptyText.gameObject.SetActive(!queued);
        }

        private static void SetMission(MissionRow row, string name, int done, int need)
        {
            row.Root.SetActive(true);
            bool met = done >= need;
            row.Name.SetText(name);
            row.Name.color = met ? BarDoneColor : Color.white;
            float fill = need <= 0 ? 1f : Mathf.Clamp01((float)done / need);
            row.Fill.anchorMax = new Vector2(fill, 1f);
            row.Fill.gameObject.SetActive(fill > 0f);
            row.FillImage.color = met ? BarDoneColor : BarColor;
            row.Count.SetText(Mathf.Min(done, need) + " / " + need);
        }

        private void RefreshWaiting(PromotionManager manager, DiceType queuedDice)
        {
            var waiting = new List<(DiceType dice, PromotionRegisterResult result)>();
            if (manager != null)
            {
                DateTime now = DateTime.UtcNow;
                foreach (DiceType dice in UIDiceGrowthPage.PromotionOrder)
                {
                    if (dice == queuedDice)
                        continue;

                    // 아직 없는 다이스는 승급할 수 없다(정보 창도 "미보유는 승급할 수 없어요").
                    if (DiceOwnershipManager.Instance != null && !DiceOwnershipManager.Instance.IsOwned(dice))
                        continue;

                    PromotionRegisterResult result = manager.CanRegister(dice, now);
                    if (IsWaiting(result))
                        waiting.Add((dice, result));
                }
            }

            for (int i = 0; i < waiting.Count; i++)
            {
                UIDiceGrowthItem card = i < cards.Count ? cards[i] : CreateCard();
                if (card == null)
                    break;

                card.gameObject.SetActive(true);
                card.Bind(waiting[i].dice, OpenPopup);
                card.PromotionMode = true;

                // 다른 다이스의 교체 잠금 때문에만 막힌 카드는 흐리게(눌러 보면 남은 시간이 나온다).
                CanvasGroup group = card.GetComponent<CanvasGroup>();
                if (group == null)
                    group = card.gameObject.AddComponent<CanvasGroup>();
                group.alpha = waiting[i].result == PromotionRegisterResult.Ok ? 1f : 0.55f;
            }

            for (int i = waiting.Count; i < cards.Count; i++)
                cards[i].gameObject.SetActive(false);

            waitingEmptyText.gameObject.SetActive(waiting.Count == 0);
        }

        // ── 만들기 ─────────────────────────────────────────────────────

        private void Build(RectTransform root, GridLayoutGroup referenceGrid)
        {
            // 위: 큐 칸 + 진행도
            RectTransform header = NewRect("Header", root);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, HeaderHeight);
            header.anchoredPosition = Vector2.zero;

            // 큐 칸(왼쪽)
            RectTransform queueBox = NewBox("QueueBox", header, BoxArt, 5f).rectTransform;
            queueBox.anchorMin = new Vector2(0f, 0f);
            queueBox.anchorMax = new Vector2(0f, 1f);
            queueBox.pivot = new Vector2(0f, 0.5f);
            queueBox.sizeDelta = new Vector2(320f, 0f);
            queueBox.anchoredPosition = Vector2.zero;

            Label("QueueTitle", queueBox, "승급 큐", 32f, TitleColor, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(300f, 48f));

            Image slot = NewBox("Slot", queueBox, DarkArt, 5f);
            SetCenter(slot.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(180f, 180f));

            queueIcon = NewImage("Icon", slot.rectTransform, Color.white);
            queueIcon.preserveAspect = true;
            Stretch(queueIcon.rectTransform, 2f);

            queueEmptyText = Label("Empty", slot.rectTransform, "비어 있음", 30f, MutedColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 60f));

            queueTierText = Label("Tier", queueBox, string.Empty, 26f, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -292f), new Vector2(280f, 64f));
            lockText = Label("Lock", queueBox, string.Empty, 24f, MutedColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(280f, 64f));

            // 진행도(오른쪽)
            RectTransform progressBox = NewBox("ProgressBox", header, BoxArt, 5f).rectTransform;
            progressBox.anchorMin = new Vector2(0f, 0f);
            progressBox.anchorMax = new Vector2(1f, 1f);
            progressBox.pivot = new Vector2(0.5f, 0.5f);
            progressBox.offsetMin = new Vector2(328f, 0f);
            progressBox.offsetMax = Vector2.zero;

            progressTitle = Label("Title", progressBox, "승급 진행도", 32f, TitleColor, TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 1f), new Vector2(0f, -32f), Vector2.zero);
            StretchHorizontal(progressTitle.rectTransform, 40f, -46f, 48f);

            for (int i = 0; i < MaxMissionRows; i++)
                missionRows.Add(CreateMissionRow(progressBox, -124f - i * 100f));

            progressEmptyText = Label("Empty", progressBox, "승급 중인 다이스가 없어요", 28f, MutedColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(560f, 60f));

            // 아래: 승급 대기
            Image waitingBar = NewBox("WaitingBar", root, DarkArt, 4f);
            StretchHorizontal(waitingBar.rectTransform, 0f, -HeaderHeight - 52f, 84f);
            TMP_Text waitingTitle = Label("WaitingTitle", waitingBar.transform, "승급 대기", 32f, TitleColor, TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            StretchHorizontal(waitingTitle.rectTransform, 36f, -40f, 48f);

            RectTransform viewport = NewImage("WaitingViewport", root, new Color(0f, 0f, 0f, 0.001f)).rectTransform;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(0f, -HeaderHeight - 106f);
            viewport.gameObject.AddComponent<RectMask2D>();

            waitingContent = NewRect("Content", viewport);
            waitingContent.anchorMin = new Vector2(0f, 1f);
            waitingContent.anchorMax = new Vector2(1f, 1f);
            waitingContent.pivot = new Vector2(0.5f, 1f);
            waitingContent.sizeDelta = Vector2.zero;
            var grid = waitingContent.gameObject.AddComponent<GridLayoutGroup>();
            // 다이스 탭 그리드와 같은 칸·간격·열 수(다이스 탭은 줄끼리 살짝 겹친다 — 카드 그림 둘레 여백 때문).
            grid.cellSize = referenceGrid != null ? referenceGrid.cellSize : new Vector2(283.54f, 270f);
            grid.spacing = referenceGrid != null ? referenceGrid.spacing : new Vector2(7.4f, -47.3f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = referenceGrid != null && referenceGrid.constraint == GridLayoutGroup.Constraint.FixedColumnCount
                ? referenceGrid.constraintCount : 3;
            grid.childAlignment = referenceGrid != null ? referenceGrid.childAlignment : TextAnchor.UpperCenter;
            grid.padding = new RectOffset(0, 0, 8, 8);
            var fitter = waitingContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = waitingContent;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            waitingEmptyText = Label("WaitingEmpty", viewport, "승급할 수 있는 다이스가 없어요\n<size=26><color=#C9D6EE>Lv.5 / 15 / 30 이 되면 여기에 나와요</color></size>",
                30f, MutedColor, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(800f, 120f));
        }

        private MissionRow CreateMissionRow(RectTransform parent, float y)
        {
            var row = new MissionRow();
            RectTransform root = NewRect("Mission", parent);
            StretchHorizontal(root, 40f, y, 84f);
            row.Root = root.gameObject;

            row.Name = Label("Name", root, string.Empty, 26f, Color.white, TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            StretchHorizontal(row.Name.rectTransform, 0f, -18f, 36f);

            Image back = NewBox("Bar", root, "Upgrade/Upgrade_Gauge_Bg", 2f);
            StretchHorizontal(back.rectTransform, 0f, -60f, 40f);
            RectTransform area = NewRect("Area", back.rectTransform);
            Stretch(area, 6f);

            row.FillImage = NewImage("Fill", area, BarColor);
            row.Fill = row.FillImage.rectTransform;
            row.Fill.anchorMin = Vector2.zero;
            row.Fill.anchorMax = new Vector2(0f, 1f);
            row.Fill.offsetMin = Vector2.zero;
            row.Fill.offsetMax = Vector2.zero;

            row.Count = Label("Count", back.rectTransform, string.Empty, 24f, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(row.Count.rectTransform, 0f);
            return row;
        }

        private UIDiceGrowthItem CreateCard()
        {
            if (cardPrefab == null || waitingContent == null)
                return null;

            UIDiceGrowthItem card = Instantiate(cardPrefab, waitingContent);
            cards.Add(card);
            return card;
        }

        private void OpenPopup(DiceType dice)
        {
            UIPromotionPopup popup = OJ.DI.GameContainer.UI?.Get<UIPromotionPopup>();
            if (popup != null)
                popup.Open(dice, Refresh);
            else
                PromotionRegisterFlow.Open(dice, Refresh);
        }

        // ── 도구 ───────────────────────────────────────────────────────

        private RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private Image NewImage(string name, Transform parent, Color color)
        {
            RectTransform rect = NewRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>테두리가 있는 판(9분할). <paramref name="pixelScale"/> 은 그림의 점 하나를 몇 배로 키울지다.</summary>
        private Image NewBox(string name, Transform parent, string art, float pixelScale)
        {
            Image image = NewImage(name, parent, Color.white);
            image.sprite = OJ.Bounty.UIBountyUIFactory.LoadSprite(art);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / pixelScale;
            return image;
        }

        private TMP_Text Label(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align, Vector2 anchor, Vector2 position, Vector2 sizeDelta)
        {
            RectTransform rect = NewRect(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
                label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            SetCenter(rect, anchor, position, sizeDelta);
            return label;
        }

        private static void SetCenter(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>위쪽 기준 가로로 늘인 줄. <paramref name="centerY"/> 는 부모 위변에서의 중심(음수), 좌우 여백 <paramref name="inset"/>.</summary>
        private static void StretchHorizontal(RectTransform rect, float inset, float centerY, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(-inset * 2f, height);
            rect.anchoredPosition = new Vector2(0f, centerY);
        }
    }
}

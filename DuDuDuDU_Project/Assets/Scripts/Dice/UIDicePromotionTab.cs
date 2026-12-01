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
        private static readonly Color BoxColor = new Color(0.06f, 0.09f, 0.20f, 0.92f);
        private static readonly Color SlotColor = new Color(0.12f, 0.17f, 0.34f, 1f);
        private static readonly Color BarBackColor = new Color(0.03f, 0.05f, 0.12f, 1f);
        private static readonly Color BarColor = new Color(0.42f, 0.78f, 1f, 1f);
        private static readonly Color BarDoneColor = new Color(0.36f, 0.86f, 0.46f, 1f);
        private static readonly Color MutedColor = new Color(0.78f, 0.84f, 0.94f, 1f);
        private static readonly Color CardColor = new Color(0.14f, 0.20f, 0.40f, 1f);
        private static readonly Color CardLockedColor = new Color(0.14f, 0.16f, 0.24f, 1f);

        private const int MaxMissionRows = 3;
        private const float HeaderHeight = 400f;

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
        private readonly List<WaitingCard> cards = new List<WaitingCard>();

        private float nextLockRefresh;

        private sealed class MissionRow
        {
            public GameObject Root;
            public TMP_Text Name;
            public RectTransform Fill;
            public Image FillImage;
            public TMP_Text Count;
        }

        private sealed class WaitingCard
        {
            public GameObject Root;
            public Image Back;
            public Image Icon;
            public TMP_Text Name;
            public TMP_Text Info;
            public DiceType Dice;
        }

        /// <summary>그 다이스를 대기 목록에 올리는가: 레벨이 차서 등록할 수 있거나, 다른 다이스의 교체 잠금 때문에만 막혔다.</summary>
        public static bool IsWaiting(PromotionRegisterResult result)
        {
            return result == PromotionRegisterResult.Ok || result == PromotionRegisterResult.ReplaceLocked;
        }

        public static UIDicePromotionTab Create(RectTransform parent, TMP_FontAsset font)
        {
            var go = new GameObject("PromotionTab", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            Stretch(rect, 18f);

            var tab = go.AddComponent<UIDicePromotionTab>();
            tab.font = font;
            tab.Build(rect);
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

                    PromotionRegisterResult result = manager.CanRegister(dice, now);
                    if (IsWaiting(result))
                        waiting.Add((dice, result));
                }
            }

            for (int i = 0; i < waiting.Count; i++)
            {
                WaitingCard card = i < cards.Count ? cards[i] : CreateCard();
                card.Root.SetActive(true);
                card.Dice = waiting[i].dice;
                card.Icon.sprite = DiceMetaDataProvider.GetIcon(card.Dice);
                card.Name.SetText(PromotionText.DiceName(card.Dice));
                int level = DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(card.Dice) : 1;
                int target = (manager != null ? manager.GetTier(card.Dice) : 0) + 1;
                card.Info.SetText("Lv." + level + "  " + target + "단계로");
                card.Back.color = waiting[i].result == PromotionRegisterResult.Ok ? CardColor : CardLockedColor;
            }

            for (int i = waiting.Count; i < cards.Count; i++)
                cards[i].Root.SetActive(false);

            waitingEmptyText.gameObject.SetActive(waiting.Count == 0);
        }

        // ── 만들기 ─────────────────────────────────────────────────────

        private void Build(RectTransform root)
        {
            // 위: 큐 칸 + 진행도
            RectTransform header = NewRect("Header", root);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, HeaderHeight);
            header.anchoredPosition = Vector2.zero;

            // 큐 칸(왼쪽)
            RectTransform queueBox = NewImage("QueueBox", header, BoxColor).rectTransform;
            queueBox.anchorMin = new Vector2(0f, 0f);
            queueBox.anchorMax = new Vector2(0f, 1f);
            queueBox.pivot = new Vector2(0f, 0.5f);
            queueBox.sizeDelta = new Vector2(320f, 0f);
            queueBox.anchoredPosition = Vector2.zero;

            Label("QueueTitle", queueBox, "승급 큐", 32f, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(300f, 48f));

            Image slot = NewImage("Slot", queueBox, SlotColor);
            SetCenter(slot.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(200f, 200f));

            queueIcon = NewImage("Icon", slot.rectTransform, Color.white);
            queueIcon.preserveAspect = true;
            Stretch(queueIcon.rectTransform, 10f);

            queueEmptyText = Label("Empty", slot.rectTransform, "비어 있음", 30f, MutedColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 60f));

            queueTierText = Label("Tier", queueBox, string.Empty, 26f, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -296f), new Vector2(300f, 64f));
            lockText = Label("Lock", queueBox, string.Empty, 24f, MutedColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(300f, 64f));

            // 진행도(오른쪽)
            RectTransform progressBox = NewImage("ProgressBox", header, BoxColor).rectTransform;
            progressBox.anchorMin = new Vector2(0f, 0f);
            progressBox.anchorMax = new Vector2(1f, 1f);
            progressBox.pivot = new Vector2(0.5f, 0.5f);
            progressBox.offsetMin = new Vector2(340f, 0f);
            progressBox.offsetMax = Vector2.zero;

            progressTitle = Label("Title", progressBox, "승급 진행도", 32f, Color.white, TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 1f), new Vector2(0f, -32f), Vector2.zero);
            StretchHorizontal(progressTitle.rectTransform, 24f, -32f, 48f);

            for (int i = 0; i < MaxMissionRows; i++)
                missionRows.Add(CreateMissionRow(progressBox, -100f - i * 96f));

            progressEmptyText = Label("Empty", progressBox, "승급 중인 다이스가 없어요", 28f, MutedColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(560f, 60f));

            // 아래: 승급 대기
            TMP_Text waitingTitle = Label("WaitingTitle", root, "승급 대기", 32f, Color.white, TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            StretchHorizontal(waitingTitle.rectTransform, 8f, -HeaderHeight - 44f, 48f);

            RectTransform viewport = NewImage("WaitingViewport", root, new Color(0f, 0f, 0f, 0.001f)).rectTransform;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(0f, -HeaderHeight - 80f);
            viewport.gameObject.AddComponent<RectMask2D>();

            waitingContent = NewRect("Content", viewport);
            waitingContent.anchorMin = new Vector2(0f, 1f);
            waitingContent.anchorMax = new Vector2(1f, 1f);
            waitingContent.pivot = new Vector2(0.5f, 1f);
            waitingContent.sizeDelta = Vector2.zero;
            var grid = waitingContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(230f, 250f);
            grid.spacing = new Vector2(18f, 18f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.UpperCenter;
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
            StretchHorizontal(root, 24f, y, 84f);
            row.Root = root.gameObject;

            row.Name = Label("Name", root, string.Empty, 26f, Color.white, TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            StretchHorizontal(row.Name.rectTransform, 0f, -18f, 36f);

            Image back = NewImage("Bar", root, BarBackColor);
            StretchHorizontal(back.rectTransform, 0f, -60f, 34f);

            row.FillImage = NewImage("Fill", back.rectTransform, BarColor);
            row.Fill = row.FillImage.rectTransform;
            row.Fill.anchorMin = Vector2.zero;
            row.Fill.anchorMax = new Vector2(0f, 1f);
            row.Fill.offsetMin = Vector2.zero;
            row.Fill.offsetMax = Vector2.zero;

            row.Count = Label("Count", back.rectTransform, string.Empty, 24f, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(row.Count.rectTransform, 0f);
            return row;
        }

        private WaitingCard CreateCard()
        {
            var card = new WaitingCard();
            Image back = NewImage("Card", waitingContent, CardColor);
            back.raycastTarget = true;
            card.Root = back.gameObject;
            card.Back = back;

            var button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            button.onClick.AddListener(() => PromotionRegisterFlow.Open(card.Dice, Refresh));

            card.Icon = NewImage("Icon", back.rectTransform, Color.white);
            card.Icon.preserveAspect = true;
            SetCenter(card.Icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(140f, 140f));

            card.Name = Label("Name", back.rectTransform, string.Empty, 28f, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(220f, 40f));
            card.Info = Label("Info", back.rectTransform, string.Empty, 22f, MutedColor, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(220f, 34f));

            cards.Add(card);
            return card;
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

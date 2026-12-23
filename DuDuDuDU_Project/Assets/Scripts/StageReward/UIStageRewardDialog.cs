using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using OJ.DI;
using OJ.Dice;
using OJ.Hunting;
using OJ.Point;
using OJ.UI;

namespace OJ.StageReward
{
    /// <summary>
    /// 스테이지 진행 보상. 위의 깃발을 <b>좌우로 밀어</b> 이전·다음 보상을 넘겨 보고, 아래 판에 그 보상을 그린다.
    ///
    /// 드래그는 이 루트가 받는다 — 깃발과 좌우 버튼은 드래그를 안 받으므로 누름은 그쪽에, 밀기는 여기까지 올라온다.
    /// </summary>
    public class UIStageRewardDialog : DialogBase, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float SlideTime = 0.2f;
        /// <summary>이만큼(캔버스 px) 밀면 손을 떼도 넘어간다.</summary>
        private const float SwipeDistance = 110f;
        private const float MaxCell = 210f;
        private const float MinCellGap = 10f;

        [Header("Milestones")]
        [SerializeField] private RectTransform[] milestoneSlots;
        [SerializeField] private UIStageRewardMilestoneItem milestoneTemplate;

        [Header("Reward Detail")]
        [SerializeField] private RectTransform rewardRoot;
        [SerializeField] private UIRewardElement rewardElementTemplate;
        [SerializeField] private TMP_Text stateText;

        [Header("Buttons")]
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button claimButton;

        private readonly List<UIStageRewardMilestoneItem> milestoneItems = new List<UIStageRewardMilestoneItem>();
        private readonly List<UIRewardElement> rewardElements = new List<UIRewardElement>();

        private int selectedIndex = -1;

        private Vector2[] slotHomes;
        private float slotSpacing;
        private float slideOffset;
        private float dragStartX;
        private bool dragging;
        private int slideSequence;

        protected override void OnLoad()
        {
            base.OnLoad();

            if (rewardRoot == null && rewardElementTemplate != null)
                rewardRoot = rewardElementTemplate.transform.parent as RectTransform;

            if (milestoneTemplate != null)
                milestoneTemplate.gameObject.SetActive(false);
            if (rewardElementTemplate != null)
                rewardElementTemplate.gameObject.SetActive(false);

            // 칸은 줄 수에 맞춰 ArrangeRewards 가 직접 놓는다. 격자는 모자란 줄을 왼쪽으로 몰고 칸을 납작하게 만든다.
            if (rewardRoot != null && rewardRoot.TryGetComponent(out GridLayoutGroup grid))
                grid.enabled = false;

            AddFarSlots();

            if (previousButton != null) previousButton.onClick.AddListener(SelectPrevious);
            if (nextButton != null) nextButton.onClick.AddListener(SelectNext);
            if (claimButton != null) claimButton.onClick.AddListener(ClaimSelected);
        }

        protected override void OnDestroy()
        {
            if (previousButton != null) previousButton.onClick.RemoveListener(SelectPrevious);
            if (nextButton != null) nextButton.onClick.RemoveListener(SelectNext);
            if (claimButton != null) claimButton.onClick.RemoveListener(ClaimSelected);

            if (StageRewardManager.Instance != null)
                StageRewardManager.Instance.OnChanged -= Refresh;

            base.OnDestroy();
        }

        protected override void OnEnter()
        {
            base.OnEnter();

            if (StageRewardManager.Instance != null)
                StageRewardManager.Instance.OnChanged += Refresh;

            selectedIndex = StageRewardManager.Instance != null ? StageRewardManager.Instance.GetFocusIndex() : -1;
            Refresh();

            // Refresh 가 보상 칸과 마일스톤을 다 채운 뒤여야 한다.
            UIAppear.PlayChildren(rewardRoot);
        }

        protected override void OnExit()
        {
            if (StageRewardManager.Instance != null)
                StageRewardManager.Instance.OnChanged -= Refresh;

            StopSlide();
            base.OnExit();
        }

        public void Open()
        {
            Enter();
        }

        /// <summary>받기 버튼. 해금 가이드가 "받아 보세요" 하고 가리키는 데 쓴다(<c>LobbyUnlockDirector</c>).</summary>
        public Button ClaimButton => claimButton;

        private void SelectPrevious()
        {
            Slide(-1);
        }

        private void SelectNext()
        {
            Slide(1);
        }

        private void SelectMilestone(UIStageRewardMilestoneItem item)
        {
            if (item == null || item.Milestone == null)
                return;

            int index = StageRewardDatabaseProvider.GetDatabase().IndexOf(item.Milestone.StableId);
            if (Mathf.Abs(index - selectedIndex) == 1)
                Slide(index - selectedIndex);
            else
                SelectIndex(index);
        }

        // ── 좌우로 넘기기 ───────────────────────────────────────

        /// <summary>양 끝에 한 칸씩 더 둔다. 없으면 넘기는 동안 새로 들어올 깃발 자리가 비어 있다가 갑자기 나타난다.</summary>
        private void AddFarSlots()
        {
            int count = GetMilestoneSlotCount();
            if (count < 2 || milestoneSlots[0] == null || milestoneSlots[count - 1] == null)
                return;

            slotSpacing = milestoneSlots[1].anchoredPosition.x - milestoneSlots[0].anchoredPosition.x;

            var slots = new RectTransform[count + 2];
            milestoneSlots.CopyTo(slots, 1);
            slots[0] = NewFarSlot("Milestone_FarLeft", milestoneSlots[0], -slotSpacing);
            slots[count + 1] = NewFarSlot("Milestone_FarRight", milestoneSlots[count - 1], slotSpacing);
            milestoneSlots = slots;

            slotHomes = new Vector2[slots.Length];
            for (int i = 0; i < slots.Length; i++)
                slotHomes[i] = slots[i] != null ? slots[i].anchoredPosition : Vector2.zero;
        }

        private static RectTransform NewFarSlot(string name, RectTransform source, float offset)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = source.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(source.parent, false);
            rect.SetSiblingIndex(source.GetSiblingIndex());
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.sizeDelta = source.sizeDelta;
            rect.anchoredPosition = source.anchoredPosition + new Vector2(offset, 0f);
            return rect;
        }

        private bool CanSlide(int step)
        {
            int next = selectedIndex + step;
            return selectedIndex >= 0 && next >= 0 && next < StageRewardDatabaseProvider.GetDatabase().Milestones.Count;
        }

        private void SetSlide(float offset)
        {
            slideOffset = offset;
            if (slotHomes == null || slotSpacing <= 0f)
                return;

            for (int i = 0; i < slotHomes.Length; i++)
            {
                if (milestoneSlots[i] == null)
                    continue;

                float x = slotHomes[i].x + offset;
                milestoneSlots[i].anchoredPosition = new Vector2(x, slotHomes[i].y);
                if (i < milestoneItems.Count && milestoneItems[i] != null)
                    milestoneItems[i].SetFocus(1f - Mathf.Clamp01(Mathf.Abs(x) / slotSpacing));
            }
        }

        private void StopSlide()
        {
            slideSequence++;
            dragging = false;
            SetSlide(0f);
        }

        /// <summary><paramref name="step"/> 칸 넘긴다(+1 다음, -1 이전, 0 제자리로). 더 갈 데가 없으면 제자리로 돌아온다.</summary>
        private void Slide(int step)
        {
            if (step != 0 && !CanSlide(step))
                step = 0;

            SlideAsync(step, ++slideSequence).Forget();
        }

        private async UniTaskVoid SlideAsync(int step, int mine)
        {
            // 고르는 것은 바로 바꾸고 그림만 뒤따라 미끄러지게 한다. 넘어가는 도중에 또 눌러도 한 칸씩 정확히 간다.
            if (step != 0)
            {
                float carried = slideOffset + step * slotSpacing;
                SelectIndex(selectedIndex + step);
                SetSlide(Mathf.Clamp(carried, -slotSpacing, slotSpacing));
                UIAppear.PlayChildren(rewardRoot);
            }

            float from = slideOffset;
            for (float t = 0f; t < SlideTime;)
            {
                await UniTask.Yield(PlayerLoopTiming.Update);
                if (this == null || mine != slideSequence)
                    return;

                t += Time.unscaledDeltaTime;
                SetSlide(Mathf.Lerp(from, 0f, UIEase.OutCubic(Mathf.Clamp01(t / SlideTime))));
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!TryGetLocalX(eventData, out float x))
                return;

            slideSequence++;
            dragging = true;
            dragStartX = x - slideOffset;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || !TryGetLocalX(eventData, out float x))
                return;

            float offset = Mathf.Clamp(x - dragStartX, -slotSpacing, slotSpacing);

            // 끝에서는 조금만 딸려 온다 — 더 없다는 것이 손에 느껴지게.
            if (!CanSlide(offset < 0f ? 1 : -1))
                offset *= 0.2f;

            SetSlide(offset);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging)
                return;

            dragging = false;
            Slide(slideOffset <= -SwipeDistance ? 1 : slideOffset >= SwipeDistance ? -1 : 0);
        }

        private bool TryGetLocalX(PointerEventData eventData, out float x)
        {
            bool hit = RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform, eventData.position, eventData.pressEventCamera, out Vector2 local);
            x = local.x;
            return hit;
        }

        private void SelectIndex(int nextIndex)
        {
            IReadOnlyList<StageRewardMilestone> milestones = StageRewardDatabaseProvider.GetDatabase().Milestones;
            if (milestones == null || milestones.Count == 0)
            {
                selectedIndex = -1;
                Refresh();
                return;
            }

            selectedIndex = Mathf.Clamp(nextIndex, 0, milestones.Count - 1);
            Refresh();
        }

        private void Refresh()
        {
            StageRewardManager manager = StageRewardManager.Instance;
            IReadOnlyList<StageRewardMilestone> milestones = StageRewardDatabaseProvider.GetDatabase().Milestones;
            int totalCount = milestones != null ? milestones.Count : 0;

            if (totalCount <= 0)
            {
                selectedIndex = -1;
                SetEmptyState();
                return;
            }

            if (selectedIndex < 0)
                selectedIndex = manager != null ? manager.GetFocusIndex() : 0;
            selectedIndex = Mathf.Clamp(selectedIndex, 0, totalCount - 1);

            EnsureMilestoneItems();
            RefreshMilestoneSlots(manager, milestones, totalCount);

            StageRewardMilestone selectedMilestone = milestones[selectedIndex];
            StageRewardState selectedState = manager != null ? manager.GetState(selectedMilestone) : StageRewardState.Locked;
            RefreshSelectedDetail(selectedMilestone, selectedState, totalCount);
        }

        private void RefreshMilestoneSlots(
            StageRewardManager manager,
            IReadOnlyList<StageRewardMilestone> milestones,
            int totalCount)
        {
            int slotCount = GetMilestoneSlotCount();
            int centerSlotIndex = slotCount / 2;

            for (int i = 0; i < milestoneItems.Count; i++)
            {
                UIStageRewardMilestoneItem item = milestoneItems[i];
                if (item == null)
                    continue;

                item.gameObject.SetActive(true);

                int milestoneIndex = selectedIndex + i - centerSlotIndex;
                bool hasMilestone = milestoneIndex >= 0 && milestoneIndex < totalCount;
                if (!hasMilestone)
                {
                    item.BindEmpty();
                    continue;
                }

                StageRewardMilestone milestone = milestones[milestoneIndex];
                StageRewardState state = manager != null ? manager.GetState(milestone) : StageRewardState.Locked;
                item.Bind(milestone, state, milestoneIndex == selectedIndex, SelectMilestone);
            }
        }

        private void SetEmptyState()
        {
            if (stateText != null)
                stateText.SetText(string.Empty);

            SetClaimButtonVisible(false);

            if (previousButton != null)
                previousButton.interactable = false;
            if (nextButton != null)
                nextButton.interactable = false;

            for (int i = 0; i < milestoneItems.Count; i++)
            {
                if (milestoneItems[i] != null)
                    milestoneItems[i].gameObject.SetActive(false);
            }

            BindRewards(null);
        }

        private void RefreshSelectedDetail(StageRewardMilestone milestone, StageRewardState state, int totalCount)
        {
            if (stateText != null)
            {
                switch (state)
                {
                    case StageRewardState.Claimable:
                        stateText.SetText("수령 가능");
                        break;
                    case StageRewardState.Claimed:
                        stateText.SetText("수령 완료");
                        break;
                    default:
                        stateText.SetText(milestone != null ? milestone.RequirementText : string.Empty);
                        break;
                }
            }

            SetClaimButtonVisible(state == StageRewardState.Claimable);

            if (previousButton != null)
                previousButton.interactable = selectedIndex > 0;
            if (nextButton != null)
                nextButton.interactable = selectedIndex >= 0 && selectedIndex < totalCount - 1;

            BindRewards(milestone);
        }

        private void SetClaimButtonVisible(bool visible)
        {
            if (claimButton == null)
                return;

            claimButton.gameObject.SetActive(visible);
            claimButton.interactable = visible;

            // 받을 수 있을 때만 맥동한다. 이 버튼은 꺼졌다 켜졌다 하므로 켜질 때마다 다시 건다.
            UIIdlePulse.Apply(claimButton, visible);
        }

        /// <summary>
        /// 고른 마일스톤의 보상을 그린다.
        ///
        /// <b>다이스는 <c>milestone.rewards</c> 에 없다.</b> 그 목록은 <c>PointType</c> 전용이고
        /// 다이스 언락의 정본은 <c>DiceUnlockDatabase</c> 다. 그래서 재화를 다 그린 뒤
        /// 다이스 칸을 <b>한 칸 이어 붙인다</b> — 이걸 빠뜨리면 "스테이지 8 클리어로 얻는다"
        /// 고 안내해 놓고 정작 그 스테이지의 보상 목록에는 안 보이는 상태가 된다.
        /// </summary>
        private void BindRewards(StageRewardMilestone milestone)
        {
            IReadOnlyList<StageRewardEntry> rewards = milestone != null ? milestone.rewards : null;
            int count = rewards != null ? rewards.Count : 0;

            DiceType dice = ResolvePreviewDice(milestone);
            int total = count + (dice != DiceType.Max ? 1 : 0);

            EnsureRewardElements(rewardElements, rewardElementTemplate, rewardRoot, total);
            ArrangeRewards(total);

            for (int i = 0; i < rewardElements.Count; i++)
            {
                UIRewardElement rewardElement = rewardElements[i];
                if (rewardElement == null)
                    continue;

                bool shouldShow = i < total;
                rewardElement.gameObject.SetActive(shouldShow);
                if (!shouldShow)
                    continue;

                if (i < count)
                {
                    StageRewardEntry reward = rewards[i];
                    rewardElement.Bind(PointRewardUtility.GetPointIcon(reward.pointType), reward.amount, "x{0:#,##0}");
                    rewardElement.CycleRandom(reward.pointType);
                    rewardElement.SetInfo(reward.pointType);
                    continue;
                }

                BindDicePreview(rewardElement, dice);
                rewardElement.SetInfo(PointManager.ToScrollType(dice));
            }
        }

        /// <summary>
        /// 보상 칸을 판 한가운데에 놓는다. 네 개까지는 한 줄, 그보다 많으면 두 줄로 나누고 <b>줄마다 가운데로</b> 맞춘다.
        /// 칸은 늘 정사각형이고, 줄 수와 칸 수가 허락하는 만큼 키운다.
        /// </summary>
        private void ArrangeRewards(int total)
        {
            if (rewardRoot == null || total <= 0)
                return;

            int rows = total <= 4 ? 1 : 2;
            int columns = (total + rows - 1) / rows;
            Vector2 area = rewardRoot.rect.size;
            float cell = Mathf.Min(MaxCell, area.y / rows, area.x / columns - MinCellGap);
            float pitchX = Mathf.Min(area.x / columns, cell + 30f);

            for (int i = 0; i < total && i < rewardElements.Count; i++)
            {
                int row = i / columns;
                int inRow = Mathf.Min(columns, total - row * columns);
                var rect = (RectTransform)rewardElements[i].transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(cell, cell);
                rect.anchoredPosition = new Vector2(
                    (i % columns - (inRow - 1) * 0.5f) * pitchX,
                    ((rows - 1) * 0.5f - row) * (area.y / rows));
            }
        }

        /// <summary>
        /// 이 마일스톤이 열어 주는 다이스. 없으면 <c>DiceType.Max</c>.
        ///
        /// <b>지급과 같은 판정을 쓴다</b>(마지막 칸인가 + 스테이지 번호로 조회) —
        /// 미리보기가 다른 식으로 판정하면 보여 준 것과 준 것이 갈라진다.
        /// </summary>
        private static DiceType ResolvePreviewDice(StageRewardMilestone milestone)
        {
            if (milestone == null)
                return DiceType.Max;

            if (!StageRewardDatabaseProvider.GetDatabase().IsFinalMilestoneOf(milestone))
                return DiceType.Max;

            return DiceUnlockDatabaseProvider.Database.GetStageUnlock(milestone.requiredStageIndex);
        }

        /// <summary>
        /// 이미 보유한 다이스면 <b>받게 될 것은 환급 재화</b>다. 그것을 미리 보여 주지 않으면
        /// 수령하고 나서 "다이스인 줄 알았는데" 가 된다.
        /// </summary>
        private static void BindDicePreview(UIRewardElement element, DiceType dice)
        {
            Sprite diceSprite = DiceMetaDataProvider.GetIcon(dice);
            DiceOwnershipManager ownership = DiceOwnershipManager.Instance;

            if (ownership == null || !ownership.IsOwned(dice))
            {
                element.BindDice(diceSprite);
                return;
            }

            element.BindDice(diceSprite,
                PointRewardUtility.GetPointIcon(DiceOwnershipManager.GetPriceCurrency(dice)),
                ownership.GetPrice(dice));
        }

        private void ClaimSelected()
        {
            StageRewardManager manager = StageRewardManager.Instance;
            IReadOnlyList<StageRewardMilestone> milestones = StageRewardDatabaseProvider.GetDatabase().Milestones;
            if (manager == null || milestones == null || selectedIndex < 0 || selectedIndex >= milestones.Count)
                return;

            if (!manager.TryClaim(milestones[selectedIndex], out List<PointRewardEntry> rewards,
                    out DiceRewardView diceView, out bool hasDice))
                return;

            Refresh();

            // 카탈로그에서 꺼내 띄운다. (10.4)
            //
            // 예전에는 결과창을 [SerializeField] 로 직접 가리켰고, 그 참조가 None 이면
            // 아무 로그 없이 창만 안 떴다. 보상은 이미 지급된 뒤라 유저 눈에는
            // 그냥 눌러도 아무 일이 없는 버튼이 된다. UIService 는 못 열면 사유를 남긴다.
            //
            // Show 가 아니라 Get 인 이유: Open 이 보상 목록을 채운 뒤 스스로 Enter 를 부른다.
            UIRewardResultDialog resultDialog = GameContainer.UI?.Get<UIRewardResultDialog>();
            if (resultDialog != null)
            {
                // 처음 얻었든 환급이든 다이스 칸을 세운다 — 딤 처리 여부로 둘을 구별한다.
                List<DiceRewardView> diceRewards = hasDice
                    ? new List<DiceRewardView> { diceView }
                    : null;

                resultDialog.Open(rewards, diceRewards,
                    hasDice && diceView.WasNew ? "새 다이스를 얻었습니다!" : "보상을 획득했습니다.",
                    HandleClaimResultClosed);
                return;
            }

            HandleClaimResultClosed();
        }

        private void HandleClaimResultClosed()
        {
            if (StageRewardManager.Instance != null)
                selectedIndex = StageRewardManager.Instance.GetFocusIndex();

            Refresh();
        }

        private int GetMilestoneSlotCount()
        {
            return milestoneSlots != null ? milestoneSlots.Length : 0;
        }

        private void EnsureMilestoneItems()
        {
            int slotCount = GetMilestoneSlotCount();
            if (slotCount <= 0)
                return;

            while (milestoneItems.Count < slotCount)
                milestoneItems.Add(null);

            for (int i = 0; i < slotCount; i++)
            {
                RectTransform slot = milestoneSlots[i];
                if (slot == null)
                    continue;

                slot.gameObject.SetActive(true);

                if (milestoneItems[i] != null)
                    continue;

                UIStageRewardMilestoneItem item = slot.GetComponentInChildren<UIStageRewardMilestoneItem>(true);
                if (item == null || item == milestoneTemplate)
                {
                    if (milestoneTemplate == null)
                        continue;

                    item = Object.Instantiate(milestoneTemplate, slot);
                }

                RectTransform itemRect = item.transform as RectTransform;
                if (itemRect != null)
                    StretchToSlot(itemRect);

                item.gameObject.SetActive(false);
                milestoneItems[i] = item;
            }
        }

        private static void StretchToSlot(RectTransform rectTransform)
        {
            rectTransform.SetParent(rectTransform.parent, false);
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            rectTransform.anchoredPosition = Vector2.zero;
            rectTransform.localRotation = Quaternion.identity;
            rectTransform.localScale = Vector3.one;
        }

        private static void EnsureRewardElements(
            List<UIRewardElement> elements,
            UIRewardElement template,
            RectTransform root,
            int count)
        {
            if (elements == null || template == null || root == null)
                return;

            while (elements.Count < count)
            {
                UIRewardElement rewardElement = Object.Instantiate(template, root);
                rewardElement.gameObject.SetActive(true);
                elements.Add(rewardElement);
            }
        }
    }
}

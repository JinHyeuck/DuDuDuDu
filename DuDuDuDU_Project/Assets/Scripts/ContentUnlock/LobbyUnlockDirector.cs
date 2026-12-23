using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using OJ.Core;
using OJ.Dice;
using OJ.Equipment;
using OJ.Hunting;
using OJ.IdleReward;
using OJ.Lobby;
using OJ.Pinball;
using OJ.Point;
using OJ.Synergy;
using OJ.StageReward;
using OJ.Tower;
using OJ.DI;
using OJ.Tutorial;
using OJ.UI;
using OJ.Utils;

namespace OJ.ContentUnlock
{
    /// <summary>
    /// 로비에 들어올 때 새로 열린 컨텐츠를 보여 준다 — 해금 연출, 그리고 가이드. (Docs/ContentUnlock.md)
    ///
    /// <b>화면은 인게임 튜토리얼의 오버레이를 그대로 쓴다</b>(<see cref="UITutorialOverlay"/>).
    /// 딤드·손가락·말풍선이 이미 있고, 오버레이는 "무엇을 언제" 를 모른다 — 그 판단만 여기 있다.
    ///
    /// <b>한 진입의 흐름.</b> <see cref="ContentUnlockManager.GetVisitQueue"/> 가 준 것을 표 순서대로:
    /// <list type="number">
    /// <item>입구를 꺼내 튀어나오게 하고, 딤드로 그 자리만 연 채 "무엇이 열렸다" 를 말한다(탭으로 넘김).</item>
    /// <item>가이드면 손가락으로 입구를 가리키고 <b>실제로 누를 때까지</b> 기다린 뒤, 열린 화면 위에서 한 마디 더 한다.</item>
    /// <item>끝까지 봤으면 그때 기록한다 — 도중에 앱을 끄면 다음 진입에 처음부터다.</item>
    /// </list>
    /// 대기열은 가이드 하나에서 끊기므로 한 진입에 가이드는 많아야 하나다.
    /// </summary>
    public sealed class LobbyUnlockDirector
    {
        /// <summary>입구가 튀어나오는 시간. 튜토리얼의 선물 연출(0→1.3→1)과 같은 모양이다.</summary>
        private const float PopSeconds = 0.4f;
        private const float PopOvershoot = 1.3f;

        /// <summary>누른 뒤 화면이 열리고 자리를 잡을 때까지. 열리는 연출 위에 말풍선이 겹치면 어색하다.</summary>
        private const float SettleSeconds = 0.35f;

        /// <summary>홈으로 돌아온 뒤 다음 가이드를 걸기까지 잠깐 쉰다. 화면 전환 연출과 겹치지 않게.</summary>
        private const float ChainRestSeconds = 0.6f;

        /// <summary>고기 축제 가이드 때 채워 두는 세트 수. 한 세트가 고기 <c>IdleRewardManager.MeatPerSet</c> 개(1)라 30개가 되게 30세트를 채운다.</summary>
        private const int GuideMeatSets = 30;

        /// <summary>한 번의 로비 방문에서 이어 붙이는 가이드의 최대 수. 이 수를 넘는 것은 다음 방문에 나온다.</summary>
        /// <summary>스테이지 보상 → 장비 → 다이스가 한 방문에 이어서 나오도록 셋이다.</summary>
        private const int MaxChainedGuides = 3;

        /// <summary>다이스 가이드가 노멀 다이스를 올려 주는 목표 레벨. 이 레벨의 마일스톤(최종 대미지 +10%)을 짚어 준다.</summary>
        private const int DiceGuideTargetLevel = 3;

        private readonly LobbyContentGate gate;
        private UITutorialOverlay overlay;
        private CancellationToken token;

        public LobbyUnlockDirector(LobbyContentGate gate)
        {
            this.gate = gate;
        }

        public async UniTaskVoid RunAsync(CancellationToken cancellationToken)
        {
            token = cancellationToken;

            ContentUnlockManager manager = ContentUnlockManager.Instance;
            if (manager == null || gate == null)
                return;

            List<ContentUnlockDefinition> queue = manager.GetVisitQueue();
            if (queue.Count == 0)
            {
                // 연출이 남아 있지 않은 진입에서만 킹 다이스 강화 안내를 한다. 시너지 가이드는 그다음 차례다 —
                // 해금 연출 위에 겹치지 않고, 킹 다이스 안내와도 한 진입에 둘이 나오지 않는다.
                if (ShouldGuideKingUpgrade())
                    await KingUpgradeGuideAsync();
                else if (ShouldGuideSynergy())
                {
                    await SynergyGuideUntilDoneAsync(manager);
                    if (!token.IsCancellationRequested && !ShouldGuideSynergy())
                        await StageEntryNudgeAsync();
                }

                return;
            }

            try
            {
                int guidesThisVisit = 0;
                while (queue.Count > 0)
                {
                    ContentId last = queue[queue.Count - 1].contentId;
                    await RunQueueAsync(manager, queue);
                    guidesThisVisit++;

                    // 가이드에서 끊긴 뒤에도 남은 연출이 있으면 <b>바로 이어서</b> 건다(상한 MaxChainedGuides).
                    // 예전에는 다음 로비 진입까지 안 나와서 "다이스를 보고 왔는데 고기 축제 가이드가 안 나온다" 로 보였다.
                    queue = manager.GetVisitQueue();
                    if (queue.Count == 0)
                        break;

                    // 상한을 넘으면 남은 것은 다음 진입으로 넘긴다 — 가이드가 줄줄이 이어지면 피로하다.
                    if (guidesThisVisit >= MaxChainedGuides)
                    {
                        queue = new List<ContentUnlockDefinition>();
                        break;
                    }

                    // 탭(다이스·장비)으로 들어간 가이드는 끝에 상세 창을 닫아 하단 탭이 보이므로 홈을 거치지 않고 잇는다.
                    // 그 밖의 가이드는 화면(탑·핀볼·상점 …)이 하단 탭을 가릴 수 있어 유저가 홈으로 돌아오기를 기다린다.
                    if (!IsTabGuide(last))
                    {
                        await UniTask.WaitUntil(() => LobbyLayoutController.CurrentTab == LobbyTab.Home,
                            PlayerLoopTiming.Update, token);
                    }

                    float rest = Time.unscaledTime + ChainRestSeconds;
                    await UniTask.WaitUntil(() => Time.unscaledTime >= rest, PlayerLoopTiming.Update, token);
                }

                // 첫 판을 지고 나온 로비는 스테이지 보상 가이드 다음에 시너지 가이드가 이어진다(홈으로 돌아온 뒤).
                if (ShouldGuideSynergy())
                {
                    await UniTask.WaitUntil(() => LobbyLayoutController.CurrentTab == LobbyTab.Home,
                        PlayerLoopTiming.Update, token);
                    await SynergyGuideUntilDoneAsync(manager);
                    guidesThisVisit++;
                }

                // 가이드를 한 뒤에는 스테이지 입장을 약하게 이끈다(딤드 없이 손가락만).
                if (guidesThisVisit > 0)
                    await StageEntryNudgeAsync();
            }
            catch (OperationCanceledException)
            {
                // 로비가 내려갔다. 기록하지 않은 것은 다음 진입에 다시 나온다.
            }
        }

        /// <summary>대기열 한 판. 화면(오버레이)을 열고 표 순서대로 보여 준 뒤 닫는다.</summary>
        private async UniTask RunQueueAsync(ContentUnlockManager manager, List<ContentUnlockDefinition> queue)
        {
            try
            {
                // 한 프레임 미룬다. 입구들의 Start 와 레이아웃이 자리를 잡은 뒤에 재야 구멍이 맞는다.
                await UniTask.Yield(PlayerLoopTiming.Update, token);

                overlay = GameContainer.UI?.Get<UITutorialOverlay>();
                if (overlay == null)
                {
                    // 화면이 없으면 알릴 방법이 없다. 그렇다고 입구를 영영 숨겨 둘 수는 없으니
                    // 연출 없이 꺼내고 본 것으로 적는다. 사유는 UIService 가 이미 로그로 남겼다.
                    Debug.LogError("[해금] 오버레이를 열지 못해 연출 없이 입구만 꺼낸다. " +
                                   "OJ/개발/튜토리얼/UI 프리팹 굽기 → 다이얼로그 카탈로그 갱신을 확인할 것.");
                    foreach (ContentUnlockDefinition d in queue)
                    {
                        gate.Reveal(d.contentId);
                        manager.MarkAnnounced(d.contentId);
                    }

                    return;
                }

                overlay.Enter();

                foreach (ContentUnlockDefinition d in queue)
                {
                    // 고기 축제는 "눌러서 받아요" 를 가르치는 가이드라 받을 게 있어야 한다. 고기 30개를 채워 둔다.
                    if (d.contentId == ContentId.MeatFestival)
                        IdleRewardManager.Instance?.EnsureMeatSets(GuideMeatSets);

                    // 다이스·장비 가이드는 "강화하라" 는 안내다. 강화할 재화(웨이브 보상)를 아직 안 받았으면 뭘 하라는지 모른다 —
                    // 받을 보상이 있으면 그것부터 받게 한다.
                    if (IsTabGuide(d.contentId))
                        await RewardClaimGuideAsync();
                    else
                        await BackToHomeAsync();

                    await AnnounceAsync(d);

                    if (d.presentation == UnlockPresentation.Guide)
                        await GuideAsync(d);

                    overlay.ClearAll();
                    manager.MarkAnnounced(d.contentId);
                }
            }
            finally
            {
                if (overlay != null)
                {
                    overlay.ClearAll();
                    overlay.Exit();
                }
            }
        }

        private async UniTask AnnounceAsync(ContentUnlockDefinition d)
        {
            RectTransform target = gate.Reveal(d.contentId);
            if (target == null)
                Debug.LogError("[해금] " + d.contentId + " 의 입구를 못 찾았다. 화면 전체를 막은 채 말만 한다.");

            // 켜진 입구가 레이아웃에 자리를 잡은 뒤에 잰다.
            await UniTask.Yield(PlayerLoopTiming.Update, token);

            overlay.SetFinger(null);
            overlay.SetDim(target);
            overlay.SetTalk(null);

            if (target != null)
                await PopAsync(target);

            overlay.SetTalk("새로운 컨텐츠가 열렸어요!\n<b>" + d.displayName + "</b>\n" + d.description, tapToContinue: true);
            await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);
        }

        private async UniTask GuideAsync(ContentUnlockDefinition d)
        {
            RectTransform target = gate.TargetOf(d.contentId);
            Button button = gate.ButtonOf(d.contentId);
            if (target == null || button == null)
            {
                // 누를 것이 없으면 가이드를 할 수 없다. 막힌 채 멈추는 것보다 건너뛰는 편이 낫다.
                Debug.LogError("[해금] " + d.contentId + " 가이드의 버튼을 못 찾아 건너뛴다.");
                return;
            }

            bool clicked = false;
            void OnClick() => clicked = true;
            button.onClick.AddListener(OnClick);

            try
            {
                overlay.SetDim(target);
                overlay.SetFinger(target);
                overlay.SetTalk(d.guideTapText);
                await UniTask.WaitUntil(() => clicked, PlayerLoopTiming.Update, token);
            }
            finally
            {
                if (button != null)
                    button.onClick.RemoveListener(OnClick);
            }

            if (string.IsNullOrEmpty(d.guideDetailText))
                return;

            // 열린 화면 위에서 말한다. 화면 전체를 막아 탭이 말풍선만 넘기게 한다 —
            // 막지 않으면 설명을 읽기도 전에 그 화면의 버튼이 눌린다.
            overlay.SetFinger(null);
            overlay.SetDim();
            overlay.SetTalk(null);

            float settle = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);

            overlay.SetTalk(d.guideDetailText, tapToContinue: true, UITutorialOverlay.TalkPlacement.Top);
            await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);

            // 핀볼 가이드는 설명으로 끝나지 않는다 — 한 발 쏘게 하고, 그 한 발이 센터핀을 맞혀 보상 라운드(대박)까지 간다. 거기서 킹 노멀을 준다.
            if (d.contentId == ContentId.Pinball && ShouldGuidePinballBonus())
                await PinballBonusGuideAsync();

            // 스테이지 보상 가이드는 설명으로 끝나지 않는다 — 받을 보상이 있으면 받게 하고 창을 닫는다.
            if (d.contentId == ContentId.StageReward)
                await StageRewardGuideAsync();

            // 장비 가이드도 설명으로 끝나지 않는다 — 무기를 눌러 강화 팝업에서 강화 버튼을 눌러 보게 한다(강제).
            if (d.contentId == ContentId.Equipment && ShouldGuideEquipmentUpgrade())
                await EquipmentUpgradeGuideAsync();

            // 승급 가이드도 설명으로 끝나지 않는다 — Lv5 가 된 다이스를 눌러 정보 창의 승급 칸까지 짚어 준다.
            // 두 가이드는 "카드 → 정보 창" 순서를 짚는다. 목록에서 바로 레벨업하는 동작은 그동안 끈다.
            if (d.contentId == ContentId.Promotion)
            {
                UIDiceGrowthItem.QuickLevelUpSuspended = true;
                try { await PromotionGuideAsync(); }
                finally { UIDiceGrowthItem.QuickLevelUpSuspended = false; }
            }

            // 다이스 가이드는 설명으로 끝나지 않는다 — 노멀 다이스를 한 번 강화해 보게 한다(강제). 강화할 줄 모르면 뉴비가 약한 채로 막힌다.
            if (d.contentId == ContentId.Dice && ShouldGuideDiceUpgrade())
                await DiceUpgradeGuideAsync();
        }

        // ── 다이스 가이드: 노멀 3레벨까지 + 3레벨 마일스톤 강조 ──────────────

        /// <summary>장비 가이드가 올려 보게 하는 부위.</summary>
        private const EquipmentType EquipmentGuideTarget = EquipmentType.Weapon;

        private static bool IsTabGuide(ContentId id)
        {
            return id == ContentId.Dice || id == ContentId.Equipment || id == ContentId.Promotion;
        }

        /// <summary>노멀 다이스가 목표 레벨 미만일 때만 — 이미 올렸으면(재시도·옛 세이브) 다시 시키지 않는다.</summary>
        private static bool ShouldGuideDiceUpgrade()
        {
            DiceLevelManager levels = DiceLevelManager.Instance;
            return levels != null && levels.GetLevel(DiceType.Normal) < DiceGuideTargetLevel;
        }

        /// <summary>
        /// 목표 레벨까지 올리는 데 필요한 재화(골드·노멀 두루마리)를 <b>선물로 얹어 둔다</b> — 가진 것과 상관없이 필요한 만큼이다.
        /// 모자랄 때만 채우면 방금 받은 웨이브 보상 골드가 이 가이드에 먹혀 번개·불 다이스 강화가 모자라진다.
        /// 가이드가 "눌러 보세요" 라고 했는데 재화가 없어 버튼이 안 눌리면 뉴비가 그 자리에서 멈추기도 한다.
        /// </summary>
        private static void EnsureUpgradeResources(int fromLevel, int toLevel)
        {
            PointManager points = PointManager.Instance;
            if (points == null)
                return;

            int needGold = 0;
            int needScroll = 0;
            for (int level = Mathf.Max(1, fromLevel); level < toLevel; level++)
            {
                var cost = DiceMetaDataProvider.GetUpgradeCost(DiceType.Normal, level);
                needGold += cost.goldCost;
                needScroll += cost.scrollCost;
            }

            if (needGold > 0)
                points.Add(PointType.Gold, needGold);

            if (needScroll > 0)
                points.Add(PointType.NormalScroll, needScroll);
        }

        // ── 가이드 앞: 웨이브 보상 받기 ───────────────────────────────

        /// <summary>
        /// 받을 웨이브 보상이 있으면 보상 창을 열게 하고 받기를 눌러 <b>다 받게</b> 한다. 없으면 바로 돌아간다.
        /// 받는 순간 뜨는 보상 결과 창은 유저가 직접 닫는다(그 동안 안내는 거둔다). 다 받으면 보상 창을 닫아 준다 —
        /// 열린 채로 두면 아래 하단 탭이 가려져 다음 가이드가 탭을 못 짚는다.
        /// </summary>
        private async UniTask RewardClaimGuideAsync()
        {
            StageRewardManager rewards = StageRewardManager.Instance;
            Button entry = gate != null ? gate.ButtonOf(ContentId.StageReward) : null;
            RectTransform entryRect = gate != null ? gate.TargetOf(ContentId.StageReward) : null;
            if (rewards == null || entry == null || entryRect == null || !rewards.HasClaimableReward())
                return;

            // 1) 입구를 눌러 보상 창을 연다.
            await OpenRewardDialogAsync(entry, entryRect, "웨이브 보상을 받을 수 있어요!\n눌러서 받아 봐요.");

            UIStageRewardDialog dialog = GameContainer.UI?.Get<UIStageRewardDialog>();
            if (dialog == null)
            {
                Debug.LogError("[해금] 보상 창을 못 찾아 보상 받기 가이드를 건너뛴다.");
                return;
            }

            await ClaimAllInDialogAsync(rewards, dialog, "보상을 받았어요!\n이 재료로 강화해 봐요.");
        }

        /// <summary>입구를 짚어 누르게 하고 보상 창이 열리는 것을 기다린다.</summary>
        private async UniTask OpenRewardDialogAsync(Button entry, RectTransform entryRect, string talk)
        {
            bool opened = false;
            void OnEntryClick() => opened = true;
            entry.onClick.AddListener(OnEntryClick);
            try
            {
                overlay.SetDim(entryRect);
                overlay.SetFinger(entryRect);
                overlay.SetTalk(talk);
                await UniTask.WaitUntil(() => opened, PlayerLoopTiming.Update, token);
            }
            finally
            {
                if (entry != null)
                    entry.onClick.RemoveListener(OnEntryClick);
            }

            overlay.SetFinger(null);
            overlay.SetDim();
            overlay.SetTalk(null);

            UIStageRewardDialog shownDialog = GameContainer.UI?.Get<UIStageRewardDialog>();
            if (shownDialog == null)
                return;

            await UniTask.WaitUntil(() => shownDialog.isEnter, PlayerLoopTiming.Update, token);
            float settle = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);
        }

        /// <summary>
        /// 열린 보상 창에서 받을 것이 남아 있는 동안 받기 버튼을 짚는다. 다 받으면 한 마디 하고 창을 닫는다.
        /// 받을 것이 없으면 아무것도 안 하고 돌아온다(창은 그대로 — 부른 쪽이 닫는다).
        /// </summary>
        private async UniTask ClaimAllInDialogAsync(StageRewardManager rewards, UIStageRewardDialog dialog, string doneTalk)
        {
            // 2) 받을 것이 남아 있는 동안 받기 버튼을 짚는다.
            while (rewards.HasClaimableReward())
            {
                Button claim = dialog.ClaimButton;
                await UniTask.WaitUntil(() => claim != null && claim.isActiveAndEnabled, PlayerLoopTiming.Update, token);

                RectTransform claimRect = claim.transform as RectTransform;
                bool claimed = false;
                void OnClaim() => claimed = true;
                claim.onClick.AddListener(OnClaim);
                try
                {
                    overlay.SetDim(claimRect);
                    overlay.SetFinger(claimRect);
                    overlay.SetTalk("<b>받기</b>를 눌러요!");
                    await UniTask.WaitUntil(() => claimed, PlayerLoopTiming.Update, token);
                }
                finally
                {
                    if (claim != null)
                        claim.onClick.RemoveListener(OnClaim);
                }

                // 받으면 보상 결과 창이 뜬다. 유저가 닫을 때까지 안내를 거두고 기다린다.
                overlay.ClearAll();
                await UniTask.Delay(300, DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, token);
                await UniTask.WaitUntil(() => !IsRewardResultOpen(), PlayerLoopTiming.Update, token);
                await UniTask.Delay(300, DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, token);
            }

            overlay.SetDim();
            overlay.SetTalk(doneTalk, tapToContinue: true, UITutorialOverlay.TalkPlacement.Top);
            await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);

            GameContainer.UI?.Hide<UIStageRewardDialog>();
        }

        /// <summary>
        /// 스테이지 보상 가이드의 뒷부분. 입구를 눌러 창이 열리고 설명을 들은 뒤(<see cref="GuideAsync"/>),
        /// 받을 보상이 있으면 받게 하고 창을 닫는다. 받을 것이 없으면 창만 닫는다 — 열린 채로 두면 아래 하단 탭이 가려
        /// 이어지는 장비·다이스 가이드가 탭을 못 짚는다.
        /// </summary>
        private async UniTask StageRewardGuideAsync()
        {
            StageRewardManager rewards = StageRewardManager.Instance;
            UIStageRewardDialog dialog = GameContainer.UI?.Get<UIStageRewardDialog>();
            if (rewards == null || dialog == null)
                return;

            if (rewards.HasClaimableReward())
                await ClaimAllInDialogAsync(rewards, dialog, "보상을 받았어요!\n웨이브를 더 깰수록 더 많이 받아요.");

            GameContainer.UI?.Hide<UIStageRewardDialog>();
        }

        // ── 장비 가이드: 무기 → 강화 팝업 → 강화 ───────────────────────────

        /// <summary>무기가 아직 1레벨일 때만 — 이미 올렸으면(재시도·옛 세이브) 다시 시키지 않는다.</summary>
        private static bool ShouldGuideEquipmentUpgrade()
        {
            EquipmentManager equipment = EquipmentManager.Instance;
            return equipment != null && equipment.GetLevel(EquipmentGuideTarget) <= 1 && !equipment.IsMaxLevel(EquipmentGuideTarget);
        }

        /// <summary>한 번 올리는 데 필요한 골드·두루마리를 <b>선물로 얹어 둔다</b>(다이스 가이드와 같은 판단 — 재화가 없어 버튼이 안 눌리면 멈춘다).</summary>
        private static void EnsureEquipmentUpgradeResources()
        {
            PointManager points = PointManager.Instance;
            EquipmentManager equipment = EquipmentManager.Instance;
            if (points == null || equipment == null)
                return;

            (int goldCost, int scrollCost) = equipment.GetNextUpgradeCost(EquipmentGuideTarget);
            PointType scrollType = PointManager.ToEquipmentScrollType(EquipmentGuideTarget);

            int lackGold = goldCost - points.Get(PointType.Gold);
            if (lackGold > 0)
                points.Add(PointType.Gold, lackGold);

            int lackScroll = scrollCost - points.Get(scrollType);
            if (lackScroll > 0)
                points.Add(scrollType, lackScroll);
        }

        private async UniTask EquipmentUpgradeGuideAsync()
        {
            EquipmentManager equipment = EquipmentManager.Instance;
            if (equipment == null)
                return;

            EnsureEquipmentUpgradeResources();

            // 목록이 그려질 때까지 기다린다(탭을 연 직후 한두 프레임은 비어 있다).
            UIEquipmentItem item = null;
            for (int i = 0; i < 120 && item == null; i++)
            {
                foreach (UIEquipmentItem candidate in UnityEngine.Object.FindObjectsByType<UIEquipmentItem>(FindObjectsSortMode.None))
                {
                    if (candidate.isActiveAndEnabled && candidate.Type == EquipmentGuideTarget && candidate.ClickButton != null)
                    {
                        item = candidate;
                        break;
                    }
                }

                if (item == null)
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            if (item == null)
            {
                Debug.LogError("[해금] 장비 목록에서 무기를 못 찾아 강화 가이드를 건너뛴다.");
                return;
            }

            // 1) 무기를 눌러 강화 팝업을 연다.
            bool opened = false;
            void OnItemClick() => opened = true;
            item.ClickButton.onClick.AddListener(OnItemClick);
            try
            {
                overlay.SetDim(item.transform as RectTransform);
                overlay.SetFinger(item.transform as RectTransform);
                overlay.SetTalk("<b>무기</b>를 눌러서\n강화해 봐요!");
                await UniTask.WaitUntil(() => opened, PlayerLoopTiming.Update, token);
            }
            finally
            {
                if (item != null && item.ClickButton != null)
                    item.ClickButton.onClick.RemoveListener(OnItemClick);
            }

            overlay.SetFinger(null);
            overlay.SetDim();
            overlay.SetTalk(null);

            // 2) 강화 팝업이 열리고 강화 버튼이 보일 때까지.
            UIEquipmentConfirmDialog popup = UnityEngine.Object.FindFirstObjectByType<UIEquipmentConfirmDialog>(FindObjectsInactive.Include);
            if (popup == null)
            {
                Debug.LogError("[해금] 장비 강화 팝업을 못 찾아 강화 가이드를 건너뛴다.");
                return;
            }

            await UniTask.WaitUntil(() => popup.isEnter && popup.LevelUpButton != null && popup.LevelUpButton.isActiveAndEnabled,
                PlayerLoopTiming.Update, token);

            float settle = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);

            // 3) 강화 버튼을 눌러 레벨이 오를 때까지.
            int level = equipment.GetLevel(EquipmentGuideTarget);
            RectTransform upgrade = popup.LevelUpButton.transform as RectTransform;
            overlay.SetDim(upgrade);
            overlay.SetFinger(upgrade);
            overlay.SetTalk("<b>강화</b> 버튼을 눌러요!");
            await UniTask.WaitUntil(() => equipment.GetLevel(EquipmentGuideTarget) > level, PlayerLoopTiming.Update, token);

            // 4) 강화된 모습(레벨·공격력)을 팝업에서 보여 주고 한 마디 한다. 팝업은 화면 전체라 딤만 걷고 말풍선을 위에 둔다.
            overlay.SetFinger(null);
            overlay.SetDim();
            overlay.SetTalk(null);
            float rest = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= rest, PlayerLoopTiming.Update, token);

            overlay.SetTalk("강해졌어요!\n장비는 <b>모든 다이스</b>의 공격력을 올려요.",
                tapToContinue: true, UITutorialOverlay.TalkPlacement.Top);
            await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);

            // 팝업은 닫아 준다 — 열린 채로 두면 아래 하단 탭이 가려져 다음 가이드가 탭을 못 짚는다.
            popup.Exit();
        }

        private static bool IsRewardResultOpen()
        {
            // 레어 다이스를 전체 화면으로 보여 주는 동안은 보상 창이 아직 안 열렸을 뿐이다.
            if (UIRareDiceReveal.IsPlaying)
                return true;

            foreach (UIRewardResultDialog dialog in UnityEngine.Object.FindObjectsByType<UIRewardResultDialog>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (dialog != null && dialog.isEnter)
                    return true;
            }

            return false;
        }

        private static int NormalLevel()
        {
            return DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(DiceType.Normal) : DiceGuideTargetLevel;
        }

        private async UniTask DiceUpgradeGuideAsync()
        {
            EnsureUpgradeResources(NormalLevel(), DiceGuideTargetLevel);

            // 목록이 그려질 때까지 기다린다(탭을 연 직후 한두 프레임은 비어 있다).
            UIDiceGrowthItem item = null;
            for (int i = 0; i < 120 && item == null; i++)
            {
                foreach (UIDiceGrowthItem candidate in UnityEngine.Object.FindObjectsByType<UIDiceGrowthItem>(FindObjectsSortMode.None))
                {
                    if (candidate.isActiveAndEnabled && candidate.DiceType == DiceType.Normal && candidate.Button != null)
                    {
                        item = candidate;
                        break;
                    }
                }

                if (item == null)
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            if (item == null)
            {
                Debug.LogError("[해금] 다이스 목록에서 노멀 다이스를 못 찾아 강화 가이드를 건너뛴다.");
                return;
            }

            // 1) 노멀 다이스 카드를 눌러 목표 레벨이 될 때까지 올린다. 정보 창의 강화 버튼은 없어졌고,
            //    카드를 누르면 그 자리에서 1레벨씩 오른다(UIDiceGrowthItem.HandleClick). 한 번 누를 때마다 다음 안내로 넘어간다.
            RectTransform card = item.transform as RectTransform;
            while (NormalLevel() < DiceGuideTargetLevel)
            {
                int level = NormalLevel();
                overlay.SetDim(card);
                overlay.SetFinger(card);
                overlay.SetTalk(level <= 1
                    ? "<b>노멀 다이스</b>를 눌러서\n강화해 봐요!"
                    : "한 번 더! 레벨이 오를수록\n새로운 효과가 열려요.");

                await UniTask.WaitUntil(() => NormalLevel() > level, PlayerLoopTiming.Update, token);

                overlay.SetFinger(null);
                overlay.SetDim();
                overlay.SetTalk(null);
                float rest = Time.unscaledTime + SettleSeconds;
                await UniTask.WaitUntil(() => Time.unscaledTime >= rest, PlayerLoopTiming.Update, token);
            }

            // 2) 효과 줄을 보여 줄 정보 창을 코드로 연다.
            UIDiceGrowthDetailPanel panel = GameContainer.UI?.Get<UIDiceGrowthDetailPanel>();
            if (panel == null)
            {
                Debug.LogError("[해금] 다이스 상세 창을 못 찾아 강화 가이드를 건너뛴다.");
                return;
            }

            panel.Open(DiceType.Normal, null);
            await UniTask.WaitUntil(() => panel.isEnter, PlayerLoopTiming.Update, token);

            float settle = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);

            // 4) 승급 첫 단계 줄(Lv5)을 짚어 준다(2026-12-03 사용자 지시 — 예전엔 Lv10 마일스톤을 짚었다).
            //    튜토리얼은 3레벨까지만 올리므로 이 줄은 아직 잠긴 채로 "여기까지 키우면 승급할 수 있다" 로 보여 준다.
            //    승급 줄이 없는 다이스면 첫 마일스톤 줄로 대신한다.
            int promotionLevel = ContentUnlockRules.PromotionGuideDiceLevel;
            RectTransform row = panel.GetPromotionRow(promotionLevel);
            bool promotionRow = row != null;
            if (!promotionRow)
                row = panel.GetMilestoneRow(OJ.Core.DiceMilestoneLevels.First);

            if (row != null)
                overlay.SetDim(row);
            else
                overlay.SetDim();

            overlay.SetFinger(null);
            overlay.SetTalk(
                promotionRow
                    ? "<b>" + promotionLevel + "레벨</b>이 되면 <b>승급</b>할 수 있어요!\n승급하면 이런 새 효과가 열려요.\n어떤 다이스를 키울지가 <b>전략</b>이에요!"
                    : "<b>" + OJ.Core.DiceMilestoneLevels.First + "레벨</b>이 되면 이 효과가 열려요!\n레벨마다 이런 효과가 생겨요.\n어떤 다이스를 키울지가 <b>전략</b>이에요!",
                tapToContinue: true, UITutorialOverlay.TalkPlacement.Top);
            await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);

            // 상세 창은 닫아 준다 — 열린 채로 두면 아래 하단 탭이 가려져 다음 가이드가 탭을 못 짚는다.
            GameContainer.UI?.Hide<UIDiceGrowthDetailPanel>();
        }

        // ── 승급 가이드: Lv5 다이스 → 정보 창 → 승급 미션 ─────────────────────

        /// <summary>
        /// 승급 첫 단계 레벨(<see cref="ContentUnlockRules.PromotionGuideDiceLevel"/>)에 닿은 다이스를 눌러 정보 창을 열게 하고,
        /// 승급 칸의 "승급 미션" 버튼을 눌러 미션 창을 보게 한 뒤 한 마디 하고 둘 다 닫는다(등록은 유저가 고른다).
        /// </summary>
        private async UniTask PromotionGuideAsync()
        {
            // 목록이 그려질 때까지 기다린다. 승급할 수 있는 다이스 중 레벨이 가장 높은 것, 같으면 목록 앞쪽.
            UIDiceGrowthItem item = null;
            for (int i = 0; i < 120 && item == null; i++)
            {
                int best = ContentUnlockRules.PromotionGuideDiceLevel - 1;
                foreach (UIDiceGrowthItem candidate in UnityEngine.Object.FindObjectsByType<UIDiceGrowthItem>(FindObjectsSortMode.None))
                {
                    if (!candidate.isActiveAndEnabled || candidate.Button == null || !PromotionManager.IsPromotable(candidate.DiceType))
                        continue;

                    int level = DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(candidate.DiceType) : 0;
                    bool earlier = item != null && level == best && candidate.transform.GetSiblingIndex() < item.transform.GetSiblingIndex();
                    if (level > best || earlier)
                    {
                        best = level;
                        item = candidate;
                    }
                }

                if (item == null)
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            if (item == null)
            {
                Debug.LogError("[해금] 다이스 목록에서 Lv5 다이스를 못 찾아 승급 가이드를 설명으로 끝낸다.");
                return;
            }

            // 1) 그 다이스를 눌러 정보 창을 연다.
            bool opened = false;
            void OnItemClick() => opened = true;
            item.Button.onClick.AddListener(OnItemClick);
            try
            {
                overlay.SetDim(item.transform as RectTransform);
                overlay.SetFinger(item.transform as RectTransform);
                overlay.SetTalk("<b>Lv" + ContentUnlockRules.PromotionGuideDiceLevel + "</b>가 된 다이스를 눌러 봐요!");
                await UniTask.WaitUntil(() => opened, PlayerLoopTiming.Update, token);
            }
            finally
            {
                if (item != null && item.Button != null)
                    item.Button.onClick.RemoveListener(OnItemClick);
            }

            overlay.SetFinger(null);
            overlay.SetDim();
            overlay.SetTalk(null);

            UIDiceGrowthDetailPanel panel = GameContainer.UI?.Get<UIDiceGrowthDetailPanel>();
            if (panel == null)
            {
                Debug.LogError("[해금] 다이스 정보 창을 못 찾아 승급 가이드를 건너뛴다.");
                return;
            }

            await UniTask.WaitUntil(() => panel.isEnter && panel.PromotionButton != null && panel.PromotionButton.isActiveAndEnabled,
                PlayerLoopTiming.Update, token);
            float settle = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);

            // 2) 승급 미션 버튼을 눌러 미션 창을 연다.
            Button promotion = panel.PromotionButton;
            var promotionRect = promotion.transform as RectTransform;
            bool pressed = false;
            void OnPromotionClick() => pressed = true;
            promotion.onClick.AddListener(OnPromotionClick);
            try
            {
                overlay.SetDim(promotionRect);
                overlay.SetFinger(promotionRect);
                overlay.SetTalk("여기서 <b>승급 미션</b>을 볼 수 있어요.\n눌러 보세요!");
                await UniTask.WaitUntil(() => pressed, PlayerLoopTiming.Update, token);
            }
            finally
            {
                if (promotion != null)
                    promotion.onClick.RemoveListener(OnPromotionClick);
            }

            overlay.SetFinger(null);
            overlay.SetDim();
            overlay.SetTalk(null);
            settle = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);

            // 3) 미션 창 위에서 한 마디. 등록은 유저가 고를 일이라 시키지 않고, 창은 닫아 준다(하단 탭이 보여야 다음 안내가 짚는다).
            // 승급 창이 화면 가운데에 크게 뜬다 — 위에 두면 창 제목·닫기 버튼을 가려 아래에 둔다.
            overlay.SetTalk("미션을 등록하고 모두 채우면\n다이스가 <b>한 단계 강해져요</b>!\n키우고 싶은 다이스부터 등록해 봐요.",
                tapToContinue: true, UITutorialOverlay.TalkPlacement.Bottom);
            await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);

            GameContainer.UI?.Hide<UIPromotionPopup>();
            GameContainer.UI?.Hide<UIConfirmDialog>();
            GameContainer.UI?.Hide<UIDiceGrowthDetailPanel>();
        }

        // ── 가이드 뒤: 스테이지 입장 유도(약하게) ────────────────────────

        /// <summary>
        /// 가이드를 마친 뒤 입장 버튼을 손가락으로 가리킨다. <b>딤드도 탭 대기도 없다</b> — 입력은 그대로 열려 있고,
        /// 입장 버튼을 누르거나 홈을 떠나면 거둔다. 가이드로 연 화면(다이스 등)에 있으면 먼저 홈 탭을 가리킨다.
        /// </summary>
        private async UniTask StageEntryNudgeAsync()
        {
            LobbyLayoutController layout = UnityEngine.Object.FindFirstObjectByType<LobbyLayoutController>();
            Button enter = layout != null ? layout.EnterStageButton : null;
            if (enter == null || !enter.isActiveAndEnabled)
                return;

            try
            {
                // 핀볼 가이드는 보상 라운드를 유저에게 맡기고 끝난다 — 핀볼 화면을 닫고 나온 뒤에 가리킨다.
                await UniTask.WaitUntil(() => !IsPinballOpen(), PlayerLoopTiming.Update, token);

                // 홈에서 가이드가 연 보상 창 같은 것이 아직 떠 있으면 입장 버튼이 가려 있다 — 다 닫힌 뒤에 가리킨다.
                // 다른 탭(다이스·장비 페이지)은 페이지 자체가 열린 창으로 잡히므로 기다리지 않는다(아래에서 홈 탭을 먼저 가리킨다).
                if (LobbyLayoutController.CurrentTab == LobbyTab.Home)
                {
                    await UniTask.WaitUntil(() => AOSBackBtnManager.Instance == null || AOSBackBtnManager.Instance.OpenDialogCount == 0,
                        PlayerLoopTiming.Update, token);
                }

                overlay = GameContainer.UI?.Get<UITutorialOverlay>();
                if (overlay == null)
                    return;

                overlay.Enter();

                if (LobbyLayoutController.CurrentTab != LobbyTab.Home)
                {
                    RectTransform home = FindHomeTab();
                    if (home != null)
                    {
                        overlay.SetFinger(home);
                        overlay.SetTalk("홈으로 돌아가 볼까요?");
                        await UniTask.WaitUntil(() => LobbyLayoutController.CurrentTab == LobbyTab.Home,
                            PlayerLoopTiming.Update, token);
                    }
                }

                // 홈으로 막 돌아온 뒤라 닫히는 창이 남아 있을 수 있다 — 다 닫힌 뒤부터 "다른 곳에 들어갔는가" 를 본다.
                await UniTask.WaitUntil(() => AOSBackBtnManager.Instance == null || AOSBackBtnManager.Instance.OpenDialogCount == 0,
                    PlayerLoopTiming.Update, token);

                bool clicked = false;
                void OnClick() => clicked = true;
                enter.onClick.AddListener(OnClick);
                try
                {
                    overlay.ClearDim();
                    overlay.SetFinger(enter.transform as RectTransform);
                    overlay.SetTalk("스테이지에 도전해 봐요!");

                    // 입장 버튼을 누르거나, 홈을 떠나거나, <b>다른 컨텐츠 화면·창을 열면</b> 거둔다 —
                    // 다른 곳에 들어가 있는데 위에 "스테이지에 도전해 봐요" 가 계속 떠 있으면 이상하다.
                    await UniTask.WaitUntil(() => clicked || LobbyLayoutController.CurrentTab != LobbyTab.Home
                            || (AOSBackBtnManager.Instance != null && AOSBackBtnManager.Instance.OpenDialogCount > 0),
                        PlayerLoopTiming.Update, token);
                }
                finally
                {
                    if (enter != null)
                        enter.onClick.RemoveListener(OnClick);
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (overlay != null)
                {
                    overlay.ClearAll();
                    overlay.Exit();
                }
            }
        }

        /// <summary>
        /// 홈 화면 입구의 연출·가이드 앞에서, 탭 가이드(다이스·장비)가 다른 탭에 두고 왔으면 홈 탭을 눌러 돌아오게 한다.
        /// 다른 탭 페이지가 홈 입구를 덮고 있어 그 자리를 누르면 엉뚱한 칸이 눌린다(튜토리얼 직후 다이스 → 고기 축제가 그렇다).
        /// </summary>
        private async UniTask BackToHomeAsync()
        {
            if (LobbyLayoutController.CurrentTab == LobbyTab.Home)
                return;

            RectTransform home = FindHomeTab();
            if (home == null)
                return;

            overlay.SetDim(home);
            overlay.SetFinger(home);
            overlay.SetTalk("홈으로 돌아가 볼까요?");
            await UniTask.WaitUntil(() => LobbyLayoutController.CurrentTab == LobbyTab.Home, PlayerLoopTiming.Update, token);

            overlay.ClearAll();
            float settle = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);
        }

        private static bool IsPinballOpen()
        {
            UIPinballPage page = UnityEngine.Object.FindFirstObjectByType<UIPinballPage>(FindObjectsInactive.Include);
            return page != null && page.isEnter;
        }

        private static RectTransform FindHomeTab()
        {
            foreach (LobbyBottomBtn button in UnityEngine.Object.FindObjectsByType<LobbyBottomBtn>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (button._tab == LobbyTab.Home)
                    return button.transform as RectTransform;
            }

            return null;
        }

        // ── 시너지 가이드: 다이스계 리롤 한 번 ─────────────────────────

        /// <summary>
        /// 첫 판을 마친 뒤(<c>RunEnded</c>) 다이스계 시너지가 열려 있고(처음부터 열려 있다) 한 번도 굴려 본 적이 없을 때 —
        /// 스테이지 보상 가이드 다음에 나온다. 그 전까지는 입장 버튼이 가려져 있다(<c>ContentUnlockManager.IsStageEntryHeld</c>). 굴려 본 적이 있으면(가이드를 마쳤거나 스스로 굴렸으면) 다시 안 나온다.
        /// 끝까지 안 보고 나가면 리롤 횟수가 0 이라 다음 진입에 처음부터 다시 나온다 — 별도 기록이 없다.
        /// </summary>
        private bool ShouldGuideSynergy()
        {
            // 첫 판에서 진 뒤의 로비에서만(이기고 나온 로비에는 안 나온다) — 튜토리얼 직후 다이스 가이드에 겹치지 않는다.
            SynergyManager synergy = SynergyManager.Instance;
            if (ContentUnlockManager.Instance == null || !ContentUnlockManager.Instance.Defeated)
                return false;

            if (synergy == null || !synergy.IsOpen(SynergyCategory.Dice) || synergy.GetRerolls(SynergyCategory.Dice) > 0)
                return false;

            UISynergyEntryButton entry = UnityEngine.Object.FindFirstObjectByType<UISynergyEntryButton>();
            return entry != null && entry.isActiveAndEnabled && entry.Button != null;
        }

        /// <summary>
        /// 가이드가 리롤에 쓰는 티켓을 <b>모자란 만큼 얹어 둔다</b>(장비 가이드와 같은 판단 — 티켓이 없어 버튼이 안 눌리면 멈춘다).
        /// 이미 충분히 가졌으면 더 주지 않는다 — 중간에 나가 다시 시작해도 티켓이 불어나지 않는다.
        /// </summary>
        private static void EnsureSynergyTickets()
        {
            PointManager points = PointManager.Instance;
            if (points == null)
                return;

            int lack = SynergyRules.GuideTicketCount - points.Get(PointType.SynergyTicket);
            if (lack > 0)
                points.Add(PointType.SynergyTicket, lack);
        }

        /// <summary>
        /// 입장 버튼이 가려진 채라면(첫 판을 지고 나온 뒤) 가이드를 끝까지 볼 때까지 되풀이한다 — 창을 닫고 나가도 버튼이 영영 안 돌아오는 일이 없게.
        /// 가려지지 않은 일반 진입은 한 번만 보여 주고 다음 진입으로 넘긴다.
        /// </summary>
        private async UniTask SynergyGuideUntilDoneAsync(ContentUnlockManager manager)
        {
            try
            {
                await SynergyGuideAsync();

                while (manager.IsStageEntryHeld)
                {
                    float rest = Time.unscaledTime + ChainRestSeconds;
                    await UniTask.WaitUntil(() => Time.unscaledTime >= rest, PlayerLoopTiming.Update, token);
                    if (!ShouldGuideSynergy())
                        break;

                    await SynergyGuideAsync();
                }
            }
            catch (OperationCanceledException)
            {
                // 로비가 내려갔다. 리롤을 안 했으면 다음 진입에 다시 나온다.
            }
        }

        private async UniTask SynergyGuideAsync()
        {
            SynergyManager synergy = SynergyManager.Instance;
            UISynergyEntryButton entry = UnityEngine.Object.FindFirstObjectByType<UISynergyEntryButton>();
            if (synergy == null || entry == null || entry.Button == null)
                return;

            var target = entry.transform as RectTransform;
            Button entryButton = entry.Button;

            try
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);

                overlay = GameContainer.UI?.Get<UITutorialOverlay>();
                if (overlay == null)
                    return;

                overlay.Enter();
                EnsureSynergyTickets();

                // 1) 시너지 입구를 눌러 창을 연다.
                bool opened = false;
                void OnEntryClick() => opened = true;
                entryButton.onClick.AddListener(OnEntryClick);
                try
                {
                    overlay.SetDim(target);
                    overlay.SetFinger(target);
                    overlay.SetTalk("<b>시너지</b>로 다이스에\n특별한 효과를 붙여 봐요!");
                    await UniTask.WaitUntil(() => opened, PlayerLoopTiming.Update, token);
                }
                finally
                {
                    if (entryButton != null)
                        entryButton.onClick.RemoveListener(OnEntryClick);
                }

                overlay.SetFinger(null);
                overlay.SetDim();
                overlay.SetTalk(null);

                UISynergyDialog dialog = GameContainer.UI?.Get<UISynergyDialog>();
                if (dialog == null)
                {
                    Debug.LogError("[해금] 시너지 창을 못 찾아 시너지 가이드를 건너뛴다.");
                    return;
                }

                await UniTask.WaitUntil(() => dialog.isEnter, PlayerLoopTiming.Update, token);
                float settle = Time.unscaledTime + SettleSeconds;
                await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);

                Button reroll = dialog.RerollButtonOf(SynergyCategory.Dice);
                RectTransform rerollRect = reroll != null ? reroll.transform as RectTransform : null;
                if (rerollRect == null)
                {
                    Debug.LogError("[해금] 시너지 창에서 다이스계 리롤 버튼을 못 찾아 가이드를 건너뛴다.");
                    return;
                }

                // 2) 리롤을 눌러 보게 한다. 이 한 번은 무작위가 아니라 가이드 결과로 고정된다.
                synergy.BeginGuideRoll();
                overlay.SetDim(rerollRect);
                overlay.SetFinger(rerollRect);
                overlay.SetTalk("<b>리롤</b>을 눌러\n옵션을 뽑아 봐요!");
                await UniTask.WaitUntil(() => synergy.GetRerolls(SynergyCategory.Dice) > 0 || !dialog.isEnter,
                    PlayerLoopTiming.Update, token);

                // 창을 닫고 나갔으면 끝까지 본 것이 아니다 — 다음 진입에 다시 나온다.
                if (synergy.GetRerolls(SynergyCategory.Dice) == 0)
                    return;

                // 3) 나온 옵션을 읽어 준다. 문구는 실제 줄에서 만든다 — 가이드와 표기가 갈라지지 않는다.
                SynergyPreset preset = synergy.GetEquipped(SynergyCategory.Dice);
                string condition = SynergyText.Describe(preset.Condition, true);
                string effect = SynergyText.Describe(preset.Effects[0], false);

                RectTransform card = dialog.OptionsRectOf(SynergyCategory.Dice);
                overlay.SetFinger(null);
                if (card != null)
                    overlay.SetDim(card);
                else
                    overlay.SetDim();

                overlay.SetTalk(null);
                float rest = Time.unscaledTime + SettleSeconds;
                await UniTask.WaitUntil(() => Time.unscaledTime >= rest, PlayerLoopTiming.Update, token);

                overlay.SetTalk("<b>" + condition + "</b>\n" + effect + "\n조건을 채울 때마다 자동으로 발동해요!",
                    tapToContinue: true, UITutorialOverlay.TalkPlacement.Top);
                await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);

                // 창은 닫아 준다 — 열린 채로 두면 아래 하단 탭이 가려진다.
                dialog.Exit();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                synergy.EndGuideRoll();

                if (overlay != null)
                {
                    overlay.ClearAll();
                    overlay.Exit();
                }
            }
        }

        // ── 핀볼 첫 가이드: 대박(보상 라운드)까지 → 킹 노멀 ──────────────────

        /// <summary>
        /// 핀볼 첫 가이드가 선물로 주는 킹 다이스. 첫 시너지 조건이 "노멀 속성 다이스 공격"이라 노멀을 모으는 유저와 맞는다
        /// (2026-12-23 사용자 결정, 예전 킹 썬더).
        /// </summary>
        private const DiceType PinballGuideKing = DiceType.KingNormal;

        /// <summary>
        /// 킹 노멀이 이미 있어도 한다 — 바로 앞의 1스테이지 보상(레어 10종 무작위)에서 먼저 나올 수 있고, 그때 건너뛰면
        /// 대박 체험을 못 본다. 가진 유저에게는 선물이 그 다이스 1장으로 바뀐다. 가이드는 해금 때 한 번뿐이라 반복되지 않는다.
        /// </summary>
        private static bool ShouldGuidePinballBonus()
        {
            DiceOwnershipManager ownership = DiceOwnershipManager.Instance;
            return ownership != null && PinballManager.Instance != null;
        }

        /// <summary>
        /// 발사 버튼을 누르게 한다. 그 한 발은 센터핀을 맞히는 궤적으로 정해지고 게이지가 한 번 남기고 채워져 있어
        /// 공이 다 떨어지면 판이 돌아 보상 라운드가 열린다(<see cref="UIPinballPage.GuideBonusNextShot"/>).
        /// 라운드가 열리면 킹 노멀을 주고 알린 뒤, 라운드는 유저가 스스로 한다.
        /// </summary>
        private async UniTask PinballBonusGuideAsync()
        {
            UIPinballPage page = GameContainer.UI?.Get<UIPinballPage>();
            Button launch = page != null ? page.LaunchButton : null;
            PinballManager pinball = PinballManager.Instance;
            if (launch == null || pinball == null)
            {
                Debug.LogError("[해금] 핀볼 발사 버튼을 못 찾아 대박 가이드를 건너뛴다.");
                return;
            }

            // 쏠 티켓이 없으면 버튼이 안 눌려 멈춘다. 한 발치가 모자라면 얹어 둔다.
            int lack = pinball.ShotCost(1) - pinball.TicketCount;
            if (lack > 0)
                PointManager.Instance?.Add(PointType.PinballTicket, lack);

            // 발사는 버튼의 onClick 이 아니라 누르고 있기(UIHoldRepeat)로 나간다 — 쏜 순간 페이지가 깃발을 내리므로 그것을 기다린다.
            var target = launch.transform as RectTransform;
            UIPinballPage.GuideBonusNextShot = true;

            try
            {
                overlay.SetDim(target);
                overlay.SetFinger(target);
                overlay.SetTalk("공을 쏴 봐요!");
                await UniTask.WaitUntil(() => !UIPinballPage.GuideBonusNextShot || !page.isEnter, PlayerLoopTiming.Update, token);

                // 공이 굴러가는 동안은 화면을 막고 지켜보게 한다.
                overlay.SetFinger(null);
                overlay.SetTalk(null);
                overlay.SetDim();

                // 공이 다 떨어지면 칸 보상 결과창이 먼저 뜬다 — 그것을 닫아야 판이 돌아 보상 라운드가 열린다. 막지 않고 닫게 둔다.
                await UniTask.WaitUntil(() => page.ShowingBonus || IsRewardResultOpen() || !page.isEnter, PlayerLoopTiming.Update, token);
                overlay.ClearDim();
                await UniTask.WaitUntil(() => page.ShowingBonus || !page.isEnter, PlayerLoopTiming.Update, token);
            }
            finally
            {
                UIPinballPage.GuideBonusNextShot = false;
            }

            if (!page.ShowingBonus)
                return;

            var refunds = new List<PointRewardEntry>();
            DiceOwnershipManager.Instance?.GrantFromContent(PinballGuideKing, refunds);
            if (refunds.Count > 0)
                PointRewardUtility.GrantRewards(refunds);

            float settle = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);

            overlay.SetTalk("대박! 보너스 게임이 열렸어요!\n선물로 <b>킹 노멀</b>도 드려요.", tapToContinue: true, UITutorialOverlay.TalkPlacement.Top);
            await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);

            overlay.SetTalk("주사위를 굴려 족보가 좋을수록\n공이 많이 나가요. 직접 해 봐요!", tapToContinue: true, UITutorialOverlay.TalkPlacement.Top);
            await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);
        }

        // ── 탑 1층 클리어 뒤: 레어 다이스 강화 ────────────────────────────

        /// <summary>강화할 수 있는 레어가 있을 때만. 없으면 다음 로비 진입에서 다시 본다.</summary>
        private static bool ShouldGuideKingUpgrade()
        {
            TowerProgressManager tower = TowerProgressManager.Instance;
            return tower != null && !tower.KingUpgradeGuideDone
                && tower.HighestClearedFloor >= 1 && FindUpgradableRare() != DiceType.Max;
        }

        /// <summary>보유했고 지금 바로 강화할 수 있는 레어 다이스(레어·킹 10종). 없으면 <c>DiceType.Max</c>.</summary>
        private static DiceType FindUpgradableRare()
        {
            DiceOwnershipManager ownership = DiceOwnershipManager.Instance;
            DiceLevelManager levels = DiceLevelManager.Instance;
            PointManager points = PointManager.Instance;
            if (ownership == null || levels == null || points == null)
                return DiceType.Max;

            foreach (IReadOnlyList<DiceType> group in new[] { DiceEvolution.KingTypes, DiceEvolution.SpecialTypes })
            {
                foreach (DiceType type in group)
                {
                    if (!ownership.IsOwned(type))
                        continue;

                    (int goldCost, int scrollCost) = levels.GetNextUpgradeCost(type);
                    if (UpgradeAffordability.CanUpgrade(levels.IsMaxLevel(type), points.Get(PointType.Gold),
                            points.Get(PointManager.ToScrollType(type)), goldCost, scrollCost))
                        return type;
                }
            }

            return DiceType.Max;
        }

        /// <summary>모은 레어 다이스를 강화해 보게 한다. 다이스 탭을 눌러 열고 한 마디 한다.</summary>
        private async UniTask KingUpgradeGuideAsync()
        {
            Button tab = gate != null ? gate.ButtonOf(ContentId.Dice) : null;
            RectTransform target = gate != null ? gate.TargetOf(ContentId.Dice) : null;
            DiceType rare = FindUpgradableRare();
            if (tab == null || target == null || rare == DiceType.Max)
                return;

            try
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);

                overlay = GameContainer.UI?.Get<UITutorialOverlay>();
                if (overlay == null)
                    return;

                overlay.Enter();
                overlay.SetFinger(target);
                overlay.SetDim(target);
                overlay.SetTalk("강화할 수 있는 <b>레어 다이스</b>가 있어요!\n다이스에서 강화해 봐요.");

                bool clicked = false;
                void OnClick() => clicked = true;
                tab.onClick.AddListener(OnClick);
                try
                {
                    await UniTask.WaitUntil(() => clicked, PlayerLoopTiming.Update, token);
                }
                finally
                {
                    if (tab != null)
                        tab.onClick.RemoveListener(OnClick);
                }

                overlay.SetFinger(null);
                overlay.SetDim();
                overlay.SetTalk(null);

                float settle = Time.unscaledTime + SettleSeconds;
                await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);

                // 강화할 수 있는 레어 카드를 짚어 한 번 눌러 보게 한다. 카드는 목록에서 바로 레벨업한다(못 올리면 정보 창이 열린다).
                await RareCardStepAsync(rare);

                overlay.SetTalk("<b>레어 다이스</b>는 강화할수록\n탑과 전투에서 훨씬 강해져요!",
                    tapToContinue: true, UITutorialOverlay.TalkPlacement.Top);
                await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);

                TowerProgressManager.Instance?.MarkKingUpgradeGuideDone();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (overlay != null)
                {
                    overlay.ClearAll();
                    overlay.Exit();
                }
            }
        }

        /// <summary>
        /// 다이스 목록의 그 레어 카드를 보이게 스크롤하고 짚는다. 누르면 그 자리에서 1레벨 오르거나(재료가 있을 때),
        /// 정보 창이 열린다 — 정보 창이면 닫아 준다(뒤 한 마디가 목록 위에서 나오게). 카드를 못 찾으면 말로만 끝낸다.
        /// </summary>
        private async UniTask RareCardStepAsync(DiceType rare)
        {
            UIDiceGrowthItem item = null;
            for (int i = 0; i < 120 && item == null; i++)
            {
                foreach (UIDiceGrowthItem candidate in UnityEngine.Object.FindObjectsByType<UIDiceGrowthItem>(FindObjectsSortMode.None))
                {
                    if (candidate.isActiveAndEnabled && candidate.DiceType == rare && candidate.Button != null)
                    {
                        item = candidate;
                        break;
                    }
                }

                if (item == null)
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            if (item == null)
            {
                Debug.LogError("[해금] 다이스 목록에서 " + rare + " 을 못 찾아 카드 짚기를 건너뛴다.");
                return;
            }

            var itemRect = item.transform as RectTransform;
            ScrollIntoView(itemRect);
            await UniTask.Yield(PlayerLoopTiming.Update, token);

            bool clicked = false;
            void OnItemClick() => clicked = true;
            item.Button.onClick.AddListener(OnItemClick);
            try
            {
                overlay.SetDim(itemRect);
                overlay.SetFinger(itemRect);
                overlay.SetTalk("이 <b>레어 다이스</b>를 눌러 강화해 봐요!");
                await UniTask.WaitUntil(() => clicked, PlayerLoopTiming.Update, token);
            }
            finally
            {
                if (item != null && item.Button != null)
                    item.Button.onClick.RemoveListener(OnItemClick);
            }

            overlay.SetFinger(null);
            overlay.SetDim();
            overlay.SetTalk(null);

            float settle = Time.unscaledTime + SettleSeconds;
            await UniTask.WaitUntil(() => Time.unscaledTime >= settle, PlayerLoopTiming.Update, token);
            GameContainer.UI?.Hide<UIDiceGrowthDetailPanel>();
        }

        /// <summary>세로 스크롤 목록에서 이 칸이 가운데 오도록 옮긴다. 목록이 화면보다 짧으면 그대로 둔다.</summary>
        private static void ScrollIntoView(RectTransform item)
        {
            ScrollRect scroll = item != null ? item.GetComponentInParent<ScrollRect>() : null;
            if (scroll == null || scroll.content == null)
                return;

            Canvas.ForceUpdateCanvases();
            RectTransform content = scroll.content;
            RectTransform viewport = scroll.viewport != null ? scroll.viewport : scroll.transform as RectTransform;
            float contentHeight = content.rect.height;
            float viewHeight = viewport.rect.height;
            if (contentHeight <= viewHeight)
                return;

            Vector3 local = content.InverseTransformPoint(item.TransformPoint(item.rect.center));
            float fromTop = content.rect.yMax - local.y;
            float top = fromTop - viewHeight * 0.5f;
            scroll.velocity = Vector2.zero;
            scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(top / (contentHeight - viewHeight));
        }

        /// <summary>0 → 1.3 → 1. 배율만 쓴다 — 입구 대부분이 레이아웃 아래라 위치를 쓰면 배치가 무너진다(UIAppear 주석).</summary>
        private async UniTask PopAsync(Transform target)
        {
            float elapsed = 0f;
            while (elapsed < PopSeconds)
            {
                if (target == null)
                    return;

                float t = Mathf.Clamp01(elapsed / PopSeconds);
                float scale = t < 0.6f
                    ? Mathf.Lerp(0f, PopOvershoot, UIEase.OutQuad(t / 0.6f))
                    : Mathf.Lerp(PopOvershoot, 1f, UIEase.OutQuad((t - 0.6f) / 0.4f));
                target.localScale = Vector3.one * scale;

                await UniTask.Yield(PlayerLoopTiming.Update, token);
                elapsed += Time.unscaledDeltaTime;
            }

            if (target != null)
                target.localScale = Vector3.one;
        }
    }
}

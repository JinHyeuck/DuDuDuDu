using System;
using System.Collections.Generic;
using UnityEngine.Scripting;
using OJ.Core;
using OJ.Dice;
using OJ.Pinball;
using OJ.Point;
using OJ.Save;

namespace OJ.EventMinigame
{
    /// <summary>낚시 한 번의 결과. 화면이 그대로 그린다.</summary>
    public sealed class FishingCastResult
    {
        /// <summary>false 면 이벤트가 닫혔거나 배율이 잘못됐거나 낚싯대가 모자라 아무 일도 없었다.</summary>
        public bool Valid;

        public int Tier;
        public int Species;
        public int WeightClass;
        public FishTiming Timing;
        public int Multiplier;

        /// <summary>한 마리 점수(배율 전).</summary>
        public int FishScore;

        /// <summary>이번에 오른 점수(한 마리 점수 × 배율).</summary>
        public long CastScore;

        public long WeightGrams;

        /// <summary>이 어종의 최고 무게를 새로 썼는가.</summary>
        public bool NewRecord;

        /// <summary>이 무게 등급 이상이 나올 확률(‰). "상위 N%" 문구용.</summary>
        public int TopPermille;

        /// <summary>이번에 터진 떡밥 수.</summary>
        public int Baits;

        public int LuckStacks;
        public int RodLevelBefore;
        public int RodLevelAfter;
        public long TotalScore;

        /// <summary>이번 점수로 새로 받을 수 있게 된 마일스톤 줄 수. 지급은 보상 판의 "받기"에서 한다.</summary>
        public int NewlyClaimable;
    }

    /// <summary>보물찾기 한 칸의 결과.</summary>
    public sealed class TreasureDigOutcome
    {
        /// <summary>false 면 이벤트가 닫혔거나, 상자에 들어가 있지 않거나, 이미 판 칸이거나, 곡괭이가 모자라 아무 일도 없었다.</summary>
        public bool Valid;

        public DigResult Dig;

        /// <summary>판 상자 번호(0~3).</summary>
        public int Box;

        /// <summary>이 칸을 판 페이즈(1~3).</summary>
        public int Phase;

        /// <summary>이 칸을 판 라운드(1부터). 최종 상자가 열려 라운드가 넘어가도 판 시점의 번호다.</summary>
        public int Round;

        public int PicksSpent;

        /// <summary>이 칸으로 판의 보물을 다 찾아 페이즈를 깼는가.</summary>
        public bool PhaseCleared;

        /// <summary>이 칸으로 상자의 마지막 페이즈까지 깨 상자 보상과 열쇠를 받았는가.</summary>
        public bool BoxCompleted;

        /// <summary>열쇠 4개가 모여 최종 상자가 열렸는가.</summary>
        public bool FinalOpened;

        public List<PointRewardEntry> Rewards = new List<PointRewardEntry>();
    }

    /// <summary>래프팅 한 번의 결과.</summary>
    public sealed class RaftingSpinResult
    {
        public bool Valid;
        public int Multiplier;

        /// <summary>실제로 돈 횟수(무료 칸 연쇄 포함).</summary>
        public int Spins;

        /// <summary>돈 칸 번호를 차례로. 마지막만 무료가 아니다(연쇄가 상한에서 끊긴 때는 예외). 룰렛 연출이 쓴다.</summary>
        public List<int> Cells = new List<int>();

        /// <summary>이번에 늘어난 거리(m).</summary>
        public long Distance;

        public long TotalDistance;

        /// <summary>이번에 새로 고르기를 기다리게 된 3택1 줄 번호.</summary>
        public List<int> NewPendingChoices = new List<int>();

        public List<PointRewardEntry> Rewards = new List<PointRewardEntry>();
    }

    /// <summary>
    /// 이벤트 미니게임 3종(낚시·보물찾기·래프팅)의 상태와 진행. 규칙은 전부 static
    /// (<see cref="FishingRules"/>·<see cref="TreasureHuntRules"/>·<see cref="RaftingRules"/>)이고 여기는 상태·지급만 든다.
    ///
    /// <b>재화는 여기서만 쓴다.</b> <see cref="TrySpend"/> 가 <c>PointManager.TrySpend</c> 로 쓰고 곧바로
    /// <c>PromotionManager.NotifyEventCurrencySpent</c> 를 부른다 — 쓴 만큼이 승급 미션 B 진행도다.
    /// <c>OnPointSpent</c> 를 구독하지 않는 이유는 종료 환급도 소모로 잡히기 때문이다.
    ///
    /// <b>회차가 바뀌면 진행도를 비운다</b>(<see cref="EventMinigameRules.OccurrenceId"/>). 고르기를 기다리던 3택1 상자는
    /// 비우기 전에 첫 묶음으로 자동 지급한다. 낚시 도감 기록만 남는다.
    ///
    /// 난수와 시각은 밖에서 받는다(<see cref="Roll"/>, 각 메서드의 <c>utcNow</c>) — 헤드리스 테스트가 결정적으로 돌리려는 것이다.
    /// 세이브는 건드리지 않는다: 플레이 한 번마다 파일을 쓰면 연타가 끊긴다. 값은 <c>SaveService</c> 가 앱 정지·종료에서 쓴다.
    /// </summary>
    [Preserve]
    public sealed class EventMinigameManager : ISaveStateOwner
    {
        /// <summary>과도기 다리. 대입은 <c>GameContainer</c> 에서만 한다.</summary>
        public static EventMinigameManager Instance { get; internal set; }

        /// <summary>진행도·보상·회차가 바뀌어 화면이 다시 그려져야 할 때.</summary>
        public event Action OnChanged;

        /// <summary>첫 입장 가이드를 끝까지 본 이벤트. 회차가 바뀌어도 남는다(계정에 한 번).</summary>
        private readonly HashSet<EventKind> guided = new HashSet<EventKind>();

        /// <summary>이 이벤트의 첫 입장 가이드를 이미 봤는가.</summary>
        public bool IsGuided(EventKind kind) => guided.Contains(kind);

        /// <summary>첫 입장 가이드를 끝까지 봤다. 드문 일이라 그 자리에서 저장한다 — 끄고 다시 켜서 또 나오지 않게.</summary>
        public void MarkGuided(EventKind kind)
        {
            if (guided.Add(kind))
                OJ.DI.GameContainer.SaveService?.SaveAll();
        }

        /// <summary>회차가 바뀌며 자동 지급한 선택 상자 보상. 앱을 연 사이에 회차가 넘어갔을 때 알림 화면이 구독한다.</summary>
        public event Action<IReadOnlyList<PointRewardEntry>> OnSettled;

        /// <summary>0~1 난수. 테스트가 갈아끼운다.</summary>
        public Func<float> Roll = () => UnityEngine.Random.value;

        /// <summary>핀볼 한 발의 티켓 수. 비어 있으면 <c>PinballManager</c> 를 읽는다(없으면 1).</summary>
        public Func<int> PinballTicketCostSource;

        private readonly PointManager points;
        private readonly PromotionManager promotion;

        private int occurrenceId = int.MinValue;

        // 낚시
        private long fishingScore;
        private int luckStacks;
        private long luckUntilTicks;
        private int fishingClaimed;
        private long fishingOverflowClaimed;
        private readonly Dictionary<int, int> fishingRecords = new Dictionary<int, int>();

        // 보물찾기: 라운드, 상자 4개(각자 순번·페이즈·진행 중인 판), 지금 들어가 있는 상자(-1 = 상자 고르는 화면)
        private sealed class TreasureBox
        {
            /// <summary>몇 번째로 시작한 상자인가(0~3). 아직 안 들어가 봤으면 -1.</summary>
            public int Rank = -1;

            /// <summary>깬 페이즈 수(0~3). 3이면 상자 완료.</summary>
            public int Phases;

            public bool HasBoard;
            public int Seed;
            public readonly HashSet<int> RevealedCells = new HashSet<int>();

            // 시드로 다시 만든 판(저장하지 않는다).
            public TreasureBoard Board;
            public bool[] Revealed;

            public bool IsComplete
            {
                get { return Phases >= TreasureHuntRules.PhasesPerBox; }
            }

            public bool IsDefault
            {
                get { return Rank < 0 && Phases == 0 && !HasBoard; }
            }

            public void ClearBoard()
            {
                HasBoard = false;
                Seed = 0;
                RevealedCells.Clear();
                Board = null;
                Revealed = null;
            }
        }

        private int treasureRound = 1;
        private int treasureCurrentBox = -1;
        private readonly TreasureBox[] treasureBoxes = NewTreasureBoxes();

        // 래프팅
        private long raftingDistance;
        private int raftingClaimed;
        private readonly List<int> raftingPending = new List<int>();

        public EventMinigameManager(PointManager points, PromotionManager promotion)
        {
            this.points = points;
            this.promotion = promotion;
        }

        // ── 공통 ───────────────────────────────────────────────────────

        public bool IsOpen(EventKind kind, DateTime utcNow)
        {
            return EventCurrencyRules.IsEventOpen(utcNow)
                   && EventMinigameRules.KindOf(EventCurrencyRules.DayIndex(utcNow)) == kind;
        }

        /// <summary>지금 열린 이벤트.</summary>
        public EventKind OpenKind(DateTime utcNow)
        {
            return EventMinigameRules.KindOf(EventCurrencyRules.DayIndex(utcNow));
        }

        /// <summary>
        /// 회차가 바뀌었으면 지난 회차를 정산하고 진행도를 비운다. 앱 시작과 화면을 열 때 부른다 —
        /// 플레이 메서드도 처음에 부르므로 빠뜨려도 틀린 회차로 이어지지는 않는다.
        /// </summary>
        public void Tick(DateTime utcNow)
        {
            int current = EventMinigameRules.OccurrenceId(EventCurrencyRules.DayIndex(utcNow));
            if (current == occurrenceId)
                return;

            List<PointRewardEntry> settled = SettlePending();
            ResetProgress();
            occurrenceId = current;

            OnChanged?.Invoke();
            if (settled.Count > 0)
                OnSettled?.Invoke(settled);
        }

        private List<PointRewardEntry> SettlePending()
        {
            // 넘었지만 "받기"를 안 누른 낚시 보상도 회차가 끝나며 대신 받아 준다.
            var rewards = new List<PointRewardEntry>(GrantFishingClaimable());

            for (int i = 0; i < raftingPending.Count; i++)
            {
                int index = raftingPending[i];
                if (index >= 0 && index < EventRewardTables.Rafting.Length)
                    rewards.AddRange(Grant(EventRewardTables.Rafting[index].Default));
            }

            raftingPending.Clear();
            return PointRewardUtility.MergeRewards(rewards);
        }

        private void ResetProgress()
        {
            fishingScore = 0;
            luckStacks = 0;
            luckUntilTicks = 0;
            fishingClaimed = 0;
            fishingOverflowClaimed = 0;

            ResetTreasureRound(1);

            raftingDistance = 0;
            raftingClaimed = 0;
            raftingPending.Clear();
        }

        private bool TrySpend(EventKind kind, int amount, DateTime utcNow)
        {
            if (points == null || amount <= 0)
                return false;

            Tick(utcNow);
            if (!IsOpen(kind, utcNow))
                return false;

            PointType currency = EventMinigameRules.CurrencyOf(kind);
            if (!points.TrySpend(currency, amount, false))
                return false;

            if (promotion != null)
                promotion.NotifyEventCurrencySpent(currency, amount, utcNow);

            return true;
        }

        private int TicketCost()
        {
            if (PinballTicketCostSource != null)
                return PinballTicketCostSource();

            return PinballManager.Instance != null ? PinballManager.Instance.TicketCost : 1;
        }

        /// <summary>묶음을 지급하면 받게 될 목록(보상 판의 칸 그림용). 아무것도 주지 않는다.</summary>
        public List<PointRewardEntry> PreviewRewards(EventBundle bundle)
        {
            return bundle.ToRewards(TicketCost());
        }

        /// <summary>핀볼 1발에 해당하는 핀볼 재화 수.</summary>
        public int PinballCostPerShot
        {
            get { return TicketCost(); }
        }

        /// <summary>묶음을 지급하고 지급 목록을 돌려준다.</summary>
        private List<PointRewardEntry> Grant(EventBundle bundle)
        {
            List<PointRewardEntry> rewards = bundle.ToRewards(TicketCost());
            PointRewardUtility.ResolveRandom(rewards, points);
            for (int i = 0; i < rewards.Count; i++)
                points.Add(rewards[i].PointType, rewards[i].Amount, false);

            return rewards;
        }

        private void GrantOverflow(EventKind kind, long before, long after, List<PointRewardEntry> sink)
        {
            long shots = EventRewardTables.OverflowShots(kind, after) - EventRewardTables.OverflowShots(kind, before);
            if (shots <= 0)
                return;

            long tickets = shots * TicketCost();
            int amount = tickets > int.MaxValue ? int.MaxValue : (int)tickets;
            points.Add(PointType.PinballTicket, amount, false);
            sink.Add(new PointRewardEntry(PointType.PinballTicket, amount));
        }

        private int RollInt()
        {
            return (int)(Roll() * 2147483647f);
        }

        // ── 낚시 ───────────────────────────────────────────────────────

        public long FishingScore
        {
            get { return fishingScore; }
        }

        public int FishingRodLevel
        {
            get { return FishingRules.RodLevelFromScore(fishingScore); }
        }

        public int FishingClaimedCount
        {
            get { return fishingClaimed; }
        }

        /// <summary>점수가 닿은 마일스톤 줄 수(받았든 안 받았든).</summary>
        public int FishingReachedCount
        {
            get
            {
                EventMilestone[] table = EventRewardTables.Fishing;
                int reached = 0;
                while (reached < table.Length && fishingScore >= table[reached].Threshold)
                    reached++;
                return reached;
            }
        }

        /// <summary>점수는 넘었지만 아직 "받기"를 안 누른 줄 수.</summary>
        public int FishingClaimableRows
        {
            get { return FishingReachedCount - fishingClaimed; }
        }

        /// <summary>마지막 줄을 넘친 점수로 아직 안 받은 핀볼 발 수.</summary>
        public long FishingClaimableOverflowShots
        {
            get { return EventRewardTables.OverflowShots(EventKind.Fishing, fishingScore) - fishingOverflowClaimed; }
        }

        /// <summary>받을 낚시 보상이 남아 있는가(보상 버튼 레드닷).</summary>
        public bool HasFishingClaimable
        {
            get { return FishingClaimableRows > 0 || FishingClaimableOverflowShots > 0; }
        }

        /// <summary>
        /// 보상 판의 "받기". 점수가 넘은 줄과 넘친 점수의 핀볼을 한 번에 모두 지급하고 지급 목록을 돌려준다.
        /// 이벤트가 닫혔거나 받을 것이 없으면 빈 목록.
        /// </summary>
        public List<PointRewardEntry> ClaimFishingRewards(DateTime utcNow)
        {
            Tick(utcNow);
            if (!IsOpen(EventKind.Fishing, utcNow))
                return new List<PointRewardEntry>();

            List<PointRewardEntry> rewards = GrantFishingClaimable();
            if (rewards.Count > 0)
                OnChanged?.Invoke();

            return rewards;
        }

        private List<PointRewardEntry> GrantFishingClaimable()
        {
            var rewards = new List<PointRewardEntry>();
            if (points == null)
                return rewards;

            EventMilestone[] table = EventRewardTables.Fishing;
            int reached = FishingReachedCount;
            while (fishingClaimed < reached)
            {
                rewards.AddRange(Grant(table[fishingClaimed].Default));
                fishingClaimed++;
            }

            long shots = FishingClaimableOverflowShots;
            if (shots > 0)
            {
                long tickets = shots * TicketCost();
                int amount = tickets > int.MaxValue ? int.MaxValue : (int)tickets;
                points.Add(PointType.PinballTicket, amount, false);
                rewards.Add(new PointRewardEntry(PointType.PinballTicket, amount));
                fishingOverflowClaimed += shots;
            }

            return PointRewardUtility.MergeRewards(rewards);
        }

        /// <summary>지금 켜져 있는 행운 단계. 시한이 지났으면 0.</summary>
        public int GetFishingLuck(DateTime utcNow)
        {
            return luckUntilTicks > utcNow.Ticks ? luckStacks : 0;
        }

        public TimeSpan FishingLuckRemaining(DateTime utcNow)
        {
            return luckUntilTicks > utcNow.Ticks ? TimeSpan.FromTicks(luckUntilTicks - utcNow.Ticks) : TimeSpan.Zero;
        }

        /// <summary>어종의 최고 무게(g). 아직 못 낚았으면 0.</summary>
        public int GetFishingRecord(int speciesId)
        {
            return fishingRecords.TryGetValue(speciesId, out int grams) ? grams : 0;
        }

        /// <summary>
        /// 한 번 던진다. 낚싯대를 <paramref name="multiplier"/> 개 쓰고, 한 마리를 낚아 점수가 그 배율이 된다.
        /// 타이밍 판정은 화면이 정해서 넘긴다.
        /// </summary>
        public FishingCastResult Cast(int multiplier, FishTiming timing, DateTime utcNow)
        {
            var result = new FishingCastResult { Multiplier = multiplier, Timing = timing };

            if (Array.IndexOf(FishingRules.Multipliers, multiplier) < 0)
                return result;

            if (!TrySpend(EventKind.Fishing, multiplier, utcNow))
                return result;

            int rodBefore = FishingRodLevel;
            int luck = GetFishingLuck(utcNow);
            int effective = FishingRules.EffectiveLevel(rodBefore, luck);

            int tier = FishingRules.DrawTier(effective, Roll());
            int species = FishingRules.DrawSpecies(Roll());
            int weightClass = FishingRules.DrawWeightClass(Roll());
            int fishScore = FishingRules.FishScore(tier, weightClass, timing);
            long cast = FishingRules.CastScore(fishScore, multiplier);
            long grams = FishingRules.WeightGrams(tier, species, weightClass, Roll());

            int baits = FishingRules.BaitSuccesses(multiplier, Roll);
            if (baits > 0)
            {
                luckStacks = FishingRules.AddLuck(luck, baits);
                luckUntilTicks = utcNow.Ticks + TimeSpan.FromSeconds(FishingRules.LuckSeconds).Ticks;
            }

            int speciesId = FishingRules.SpeciesId(tier, species);
            int best = GetFishingRecord(speciesId);
            int gramsInt = grams > int.MaxValue ? int.MaxValue : (int)grams;
            bool newRecord = gramsInt > best;
            if (newRecord)
                fishingRecords[speciesId] = gramsInt;

            // 마일스톤 보상은 여기서 주지 않는다 — 점수만 올리고, 보상 판에서 "받기"를 눌러야 받는다(ClaimFishingRewards).
            int claimableBefore = FishingClaimableRows;
            fishingScore += cast;

            result.Valid = true;
            result.Tier = tier;
            result.Species = species;
            result.WeightClass = weightClass;
            result.FishScore = fishScore;
            result.CastScore = cast;
            result.WeightGrams = grams;
            result.NewRecord = newRecord;
            result.TopPermille = FishingRules.TopPermille(weightClass);
            result.Baits = baits;
            result.LuckStacks = GetFishingLuck(utcNow);
            result.RodLevelBefore = rodBefore;
            result.RodLevelAfter = FishingRodLevel;
            result.TotalScore = fishingScore;
            result.NewlyClaimable = FishingClaimableRows - claimableBefore;

            OnChanged?.Invoke();
            return result;
        }

        // ── 보물찾기 ───────────────────────────────────────────────────

        private static TreasureBox[] NewTreasureBoxes()
        {
            var boxes = new TreasureBox[TreasureHuntRules.BoxCount];
            for (int i = 0; i < boxes.Length; i++)
                boxes[i] = new TreasureBox();
            return boxes;
        }

        private void ResetTreasureRound(int round)
        {
            treasureRound = round < 1 ? 1 : round;
            treasureCurrentBox = -1;
            for (int i = 0; i < treasureBoxes.Length; i++)
            {
                treasureBoxes[i].Rank = -1;
                treasureBoxes[i].Phases = 0;
                treasureBoxes[i].ClearBoard();
            }
        }

        /// <summary>지금 라운드(1부터). 최종 상자를 열 때마다 1 오른다.</summary>
        public int TreasureRound
        {
            get { return treasureRound; }
        }

        /// <summary>이번 라운드에 모은 열쇠 = 다 깬 상자 수(0~4).</summary>
        public int TreasureKeys
        {
            get
            {
                int keys = 0;
                for (int i = 0; i < treasureBoxes.Length; i++)
                {
                    if (treasureBoxes[i].IsComplete)
                        keys++;
                }

                return keys;
            }
        }

        /// <summary>지금 들어가 있는 상자(0~3). 상자 고르는 화면이면 -1.</summary>
        public int TreasureCurrentBox
        {
            get { return treasureCurrentBox; }
        }

        /// <summary>그 상자에서 깬 페이즈 수(0~3).</summary>
        public int TreasureBoxPhases(int box)
        {
            return IsBoxIndex(box) ? treasureBoxes[box].Phases : 0;
        }

        public bool IsTreasureBoxStarted(int box)
        {
            return IsBoxIndex(box) && treasureBoxes[box].Rank >= 0;
        }

        /// <summary>
        /// 그 상자의 다음 판 번호(1~12). 아직 안 들어가 본 상자는 지금 들어가면 받을 순번으로 센다.
        /// 다 깬 상자는 마지막 판 번호.
        /// </summary>
        public int TreasureStageOfBox(int box)
        {
            if (!IsBoxIndex(box))
                return 1;

            TreasureBox state = treasureBoxes[box];
            int rank = state.Rank >= 0 ? state.Rank : StartedBoxCount();
            return TreasureHuntRules.StageOf(rank, state.Phases);
        }

        /// <summary>지금 상자의 판에서 칸 하나에 드는 곡괭이. 상자 밖이면 첫 상자에 들어갔을 때 값.</summary>
        public int TreasureDigCost
        {
            get
            {
                int box = treasureCurrentBox >= 0 ? treasureCurrentBox : 0;
                return TreasureHuntRules.DigCost(TreasureStageOfBox(box), treasureRound);
            }
        }

        /// <summary>
        /// 상자에 들어간다. 다른 상자에서 하던 판은 그대로 남는다(언제든 옮겨 다닐 수 있다). 처음 들어가는 상자는
        /// 이때 순번을 받아 난이도가 정해진다. 다 깬 상자나 닫힌 이벤트면 false.
        /// </summary>
        public bool SelectTreasureBox(int box, DateTime utcNow)
        {
            Tick(utcNow);
            if (!IsOpen(EventKind.TreasureHunt, utcNow) || !IsBoxIndex(box) || treasureBoxes[box].IsComplete)
                return false;

            TreasureBox state = treasureBoxes[box];
            if (state.Rank < 0)
                state.Rank = StartedBoxCount();

            treasureCurrentBox = box;
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>상자 고르는 화면으로 나간다. 판 진행은 상자에 남는다.</summary>
        public void LeaveTreasureBox()
        {
            if (treasureCurrentBox < 0)
                return;

            treasureCurrentBox = -1;
            OnChanged?.Invoke();
        }

        /// <summary>
        /// 지금 상자의 판. 상자 밖이면 둘 다 null. <paramref name="cells"/> 는 판 크기의 "이미 판 칸" 표
        /// (복사본이 아니라 안쪽 상태다 — 고치지 말 것).
        /// </summary>
        public void GetTreasureBoard(DateTime utcNow, out TreasureBoard currentBoard, out bool[] cells)
        {
            Tick(utcNow);
            currentBoard = null;
            cells = null;
            if (treasureCurrentBox < 0)
                return;

            TreasureBox state = treasureBoxes[treasureCurrentBox];
            EnsureBoard(state);
            currentBoard = state.Board;
            cells = state.Revealed;
        }

        private void EnsureBoard(TreasureBox state)
        {
            if (!state.HasBoard)
            {
                state.HasBoard = true;
                state.Seed = RollInt();
                state.RevealedCells.Clear();
                state.Board = null;
            }

            if (state.Board != null)
                return;

            int stage = TreasureHuntRules.StageOf(state.Rank, state.Phases);
            state.Board = TreasureHuntRules.Generate(TreasureHuntRules.TierOfStage(stage), state.Seed);
            state.Revealed = new bool[state.Board.Width * state.Board.Height];
            foreach (int cell in state.RevealedCells)
            {
                if (cell >= 0 && cell < state.Revealed.Length)
                    state.Revealed[cell] = true;
            }
        }

        /// <summary>
        /// 지금 상자의 판에서 칸 하나를 판다. 곡괭이를 <see cref="TreasureDigCost"/> 개 쓰고, 보물을 다 찾으면 페이즈 보상,
        /// 마지막 페이즈면 상자 보상 + 열쇠, 열쇠가 4개 모이면 최종 상자까지 한 번에 지급한다.
        /// 상자를 다 깨면 상자 고르는 화면으로 나가고, 최종 상자가 열리면 다음 라운드가 시작된다.
        /// </summary>
        public TreasureDigOutcome Dig(int x, int y, DateTime utcNow)
        {
            var outcome = new TreasureDigOutcome { Box = treasureCurrentBox, Round = treasureRound };

            Tick(utcNow);
            if (!IsOpen(EventKind.TreasureHunt, utcNow) || treasureCurrentBox < 0)
                return outcome;

            int box = treasureCurrentBox;
            TreasureBox state = treasureBoxes[box];
            EnsureBoard(state);

            TreasureBoard board = state.Board;
            if (x < 0 || y < 0 || x >= board.Width || y >= board.Height || state.Revealed[y * board.Width + x])
                return outcome;

            int stage = TreasureHuntRules.StageOf(state.Rank, state.Phases);
            int cost = TreasureHuntRules.DigCost(stage, treasureRound);
            if (!TrySpend(EventKind.TreasureHunt, cost, utcNow))
                return outcome;

            DigResult dig = TreasureHuntRules.Dig(board, state.Revealed, x, y);
            state.RevealedCells.Add(y * board.Width + x);

            outcome.Valid = true;
            outcome.Dig = dig;
            outcome.Box = box;
            outcome.Phase = state.Phases + 1;
            outcome.Round = treasureRound;
            outcome.PicksSpent = cost;

            if (dig.StageCleared)
            {
                var rewards = new List<PointRewardEntry>();
                rewards.AddRange(Grant(TreasureHuntRules.PhaseReward(stage)));
                outcome.PhaseCleared = true;

                // 다음 페이즈: 판은 처음 열 때 만든다.
                state.Phases++;
                state.ClearBoard();

                if (state.IsComplete)
                {
                    rewards.AddRange(Grant(TreasureHuntRules.BoxReward(box)));
                    outcome.BoxCompleted = true;
                    treasureCurrentBox = -1;

                    if (TreasureKeys >= TreasureHuntRules.BoxCount)
                    {
                        rewards.AddRange(Grant(TreasureHuntRules.FinalReward(treasureRound)));
                        outcome.FinalOpened = true;
                        ResetTreasureRound(treasureRound + 1);
                    }
                }

                outcome.Rewards = PointRewardUtility.MergeRewards(rewards);
            }

            OnChanged?.Invoke();
            return outcome;
        }

        private int StartedBoxCount()
        {
            int count = 0;
            for (int i = 0; i < treasureBoxes.Length; i++)
            {
                if (treasureBoxes[i].Rank >= 0)
                    count++;
            }

            return count;
        }

        private static bool IsBoxIndex(int box)
        {
            return box >= 0 && box < TreasureHuntRules.BoxCount;
        }

        // ── 래프팅 ─────────────────────────────────────────────────────

        public long RaftingDistance
        {
            get { return raftingDistance; }
        }

        public int RaftingClaimedCount
        {
            get { return raftingClaimed; }
        }

        /// <summary>고르기를 기다리는 3택1 줄 번호(복사본).</summary>
        public List<int> GetRaftingPending()
        {
            return new List<int>(raftingPending);
        }

        /// <summary>보트 <paramref name="multiplier"/> 개로 룰렛을 돌린다. 무료 칸이 나오면 보트 없이 이어 돈다.</summary>
        public RaftingSpinResult Spin(int multiplier, DateTime utcNow)
        {
            var result = new RaftingSpinResult { Multiplier = multiplier };

            if (Array.IndexOf(RaftingRules.Multipliers, multiplier) < 0)
                return result;

            if (!TrySpend(EventKind.Rafting, multiplier, utcNow))
                return result;

            int spins;
            long distance = RaftingRules.SpinChain(multiplier, Roll, result.Cells, out spins);

            long before = raftingDistance;
            raftingDistance += distance;

            var rewards = new List<PointRewardEntry>();
            EventMilestone[] table = EventRewardTables.Rafting;
            while (raftingClaimed < table.Length && raftingDistance >= table[raftingClaimed].Threshold)
            {
                if (table[raftingClaimed].IsChoice)
                {
                    raftingPending.Add(raftingClaimed);
                    result.NewPendingChoices.Add(raftingClaimed);
                }
                else
                {
                    rewards.AddRange(Grant(table[raftingClaimed].Default));
                }

                raftingClaimed++;
            }

            GrantOverflow(EventKind.Rafting, before, raftingDistance, rewards);

            result.Valid = true;
            result.Spins = spins;
            result.Distance = distance;
            result.TotalDistance = raftingDistance;
            result.Rewards = PointRewardUtility.MergeRewards(rewards);

            OnChanged?.Invoke();
            return result;
        }

        /// <summary>고르기를 기다리던 3택1 상자에서 하나를 받는다. 받은 지급 목록을 돌려주고, 실패하면 null.</summary>
        public List<PointRewardEntry> TryClaimChoice(int milestoneIndex, int option, DateTime utcNow)
        {
            Tick(utcNow);

            int slot = raftingPending.IndexOf(milestoneIndex);
            if (slot < 0 || milestoneIndex >= EventRewardTables.Rafting.Length)
                return null;

            EventMilestone milestone = EventRewardTables.Rafting[milestoneIndex];
            if (option < 0 || option >= milestone.Options.Length)
                return null;

            raftingPending.RemoveAt(slot);
            List<PointRewardEntry> rewards = Grant(milestone.Options[option]);

            OnChanged?.Invoke();
            return rewards;
        }

        // ── 저장 ───────────────────────────────────────────────────────

        public void WriteTo(SaveState saveState)
        {
            EventMinigameSave target = saveState.EventMinigames;

            target.OccurrenceId = occurrenceId;

            target.FishingScore = fishingScore;
            target.FishingLuckStacks = luckStacks;
            target.FishingLuckUntilUtcTicks = luckUntilTicks;
            target.FishingClaimed = fishingClaimed;
            target.FishingOverflowClaimed = fishingOverflowClaimed;
            target.FishingRecords.Clear();
            foreach (KeyValuePair<int, int> pair in fishingRecords)
            {
                if (pair.Value > 0)
                    target.FishingRecords[pair.Key.ToString()] = pair.Value;
            }

            target.TreasureRound = treasureRound;
            target.TreasureCurrentBox = treasureCurrentBox;
            target.TreasureBoxes.Clear();
            for (int i = 0; i < treasureBoxes.Length; i++)
            {
                // 손대지 않은 상자는 적지 않는다 — 새 세이브(빈 표)와 로드 직후 상태가 같아야 저장 자가 검사를 통과한다.
                TreasureBox state = treasureBoxes[i];
                if (state.IsDefault)
                    continue;

                var save = new TreasureBoxSave
                {
                    Rank = state.Rank,
                    Phases = state.Phases,
                    HasBoard = state.HasBoard,
                    BoardSeed = state.HasBoard ? state.Seed : 0,
                };

                if (state.HasBoard)
                {
                    save.Revealed.AddRange(state.RevealedCells);
                    save.Revealed.Sort();
                }

                target.TreasureBoxes[i.ToString()] = save;
            }

            target.RaftingDistance = raftingDistance;
            target.RaftingClaimed = raftingClaimed;
            target.RaftingPending.Clear();
            target.RaftingPending.AddRange(raftingPending);

            target.Guided.Clear();
            var names = new List<string>();
            foreach (EventKind kind in guided)
                names.Add(kind.ToString());
            names.Sort(StringComparer.Ordinal);
            target.Guided.AddRange(names);
        }

        public void ReadFrom(SaveState saveState)
        {
            EventMinigameSave source = saveState.EventMinigames;

            ResetProgress();
            fishingRecords.Clear();

            guided.Clear();
            foreach (string name in source.Guided)
            {
                if (Enum.TryParse(name, out EventKind kind) && Enum.IsDefined(typeof(EventKind), kind))
                    guided.Add(kind);
            }
            occurrenceId = source.OccurrenceId;

            fishingScore = source.FishingScore < 0 ? 0 : source.FishingScore;
            luckStacks = source.FishingLuckStacks < 0 ? 0 : (source.FishingLuckStacks > FishingRules.MaxLuckStacks ? FishingRules.MaxLuckStacks : source.FishingLuckStacks);
            luckUntilTicks = source.FishingLuckUntilUtcTicks < 0 ? 0 : source.FishingLuckUntilUtcTicks;

            // 받은 줄·발 수는 점수가 닿은 만큼을 넘을 수 없다.
            int fishingRows = FishingReachedCount;
            fishingClaimed = source.FishingClaimed < 0 ? 0 : (source.FishingClaimed > fishingRows ? fishingRows : source.FishingClaimed);
            long overflowShots = EventRewardTables.OverflowShots(EventKind.Fishing, fishingScore);
            fishingOverflowClaimed = source.FishingOverflowClaimed < 0 ? 0 : (source.FishingOverflowClaimed > overflowShots ? overflowShots : source.FishingOverflowClaimed);

            foreach (KeyValuePair<string, int> pair in source.FishingRecords)
            {
                // 모르는 어종 id 와 0 이하 무게는 손상이다 — 그대로 들이면 다음 저장에서 굳는다.
                if (!int.TryParse(pair.Key, out int id) || !IsKnownSpecies(id) || pair.Value <= 0)
                    continue;

                fishingRecords[id] = pair.Value;
            }

            ReadTreasure(source);

            raftingDistance = source.RaftingDistance < 0 ? 0 : source.RaftingDistance;
            int raftingRows = EventRewardTables.Rafting.Length;
            raftingClaimed = source.RaftingClaimed < 0 ? 0 : (source.RaftingClaimed > raftingRows ? raftingRows : source.RaftingClaimed);

            foreach (int index in source.RaftingPending)
            {
                // 이미 처리한 줄 안에 있고 3택1 인 것만 기다림으로 인정한다.
                if (index >= 0 && index < raftingClaimed && EventRewardTables.Rafting[index].IsChoice && !raftingPending.Contains(index))
                    raftingPending.Add(index);
            }
        }

        private void ReadTreasure(EventMinigameSave source)
        {
            ResetTreasureRound(source.TreasureRound);

            var usedRanks = new HashSet<int>();
            foreach (KeyValuePair<string, TreasureBoxSave> pair in source.TreasureBoxes)
            {
                if (!int.TryParse(pair.Key, out int index) || !IsBoxIndex(index) || pair.Value == null)
                    continue;

                TreasureBoxSave save = pair.Value;
                TreasureBox state = treasureBoxes[index];

                // 순번은 0~3 에서 겹치지 않아야 한다. 진행이 있는데 순번이 없거나 겹치면 손상이라 상자를 처음으로 돌린다.
                if (save.Rank < 0 || save.Rank >= TreasureHuntRules.BoxCount || !usedRanks.Add(save.Rank))
                    continue;

                state.Rank = save.Rank;
                state.Phases = save.Phases < 0 ? 0 : (save.Phases > TreasureHuntRules.PhasesPerBox ? TreasureHuntRules.PhasesPerBox : save.Phases);

                if (save.HasBoard && !state.IsComplete)
                {
                    // 판은 시드와 판 번호로 다시 만든다. 칸 번호가 판 밖이면 그 칸은 버린다.
                    state.HasBoard = true;
                    state.Seed = save.BoardSeed;
                    TreasureTier tier = TreasureHuntRules.TierData(TreasureHuntRules.StageOf(state.Rank, state.Phases));
                    int cells = tier.Width * tier.Height;
                    foreach (int cell in save.Revealed)
                    {
                        if (cell >= 0 && cell < cells)
                            state.RevealedCells.Add(cell);
                    }
                }
            }

            int current = source.TreasureCurrentBox;
            treasureCurrentBox = IsBoxIndex(current) && treasureBoxes[current].Rank >= 0 && !treasureBoxes[current].IsComplete
                ? current
                : -1;
        }

        private static bool IsKnownSpecies(int id)
        {
            int tier = id / 10;
            int species = id % 10;
            return id >= 0 && tier < FishingRules.TierCount && species < FishingRules.SpeciesPerTier;
        }
    }
}

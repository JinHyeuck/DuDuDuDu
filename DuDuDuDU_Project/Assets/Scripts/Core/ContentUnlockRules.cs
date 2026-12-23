using System;
using System.Collections.Generic;

namespace OJ.Core
{
    /// <summary>
    /// 스테이지 클리어로 여는 로비 컨텐츠. (Docs/ContentUnlock.md)
    ///
    /// <b>이름을 세이브에 쓴다</b>(<c>ContentUnlockSave.Announced</c>). 결정 2 로 enum 리네임
    /// 금지는 풀렸지만, 이름을 바꾸면 그 컨텐츠의 연출이 이미 본 사람에게 다시 뜬다.
    /// </summary>
    public enum ContentId
    {
        Dice = 0,
        Equipment,
        StageReward,
        IdleReward,
        StageStar,
        MeatFestival,
        Sweep,
        SpecialSevenDays,
        Quest,
        Pinball,
        Shop,
        Membership,
        SeasonPass,
        Relic,
        Tower,
        EventMinigame,
        Promotion,
    }

    /// <summary>열렸을 때 유저에게 어떻게 알리는가.</summary>
    public enum UnlockPresentation
    {
        /// <summary>
        /// 아무 연출 없이 입구만 나타난다. 알리는 것은 입구 자신의 레드닷이다
        /// ("받기" 버튼 하나뿐이라 설명이 필요 없는 것).
        /// </summary>
        Quiet = 0,

        /// <summary>해금 연출: 입구가 튀어나오고 딤드 + 말풍선으로 무엇인지 한 번 알린다.</summary>
        Announce,

        /// <summary>해금 연출 뒤 입구를 직접 누르게 하고, 열린 화면을 설명한다.</summary>
        Guide,
    }

    /// <summary>
    /// 컨텐츠 하나의 해금 조건과 알리는 방법.
    ///
    /// <b>Core 에 두는 이유.</b> 기본표·검사·대기열 규칙을 헤드리스 러너에서 돌리려면
    /// SO 밖에 있어야 한다(SO 는 거기서 못 만든다). SO(<c>ContentUnlockDatabase</c>)는
    /// 이 클래스의 목록을 직렬화해 들기만 한다.
    /// </summary>
    [Serializable]
    public sealed class ContentUnlockDefinition
    {
        public ContentId contentId;

        /// <summary>이 스테이지를 클리어하면 열린다. 0 이면 처음부터(튜토리얼 직후) 열려 있다.</summary>
        public int requiredClear;

        /// <summary>
        /// 0 보다 크면 <b>[<see cref="requiredWaveStage"/>]스테이지의 이 웨이브를 깨는 것</b>으로도 열린다(<see cref="requiredClear"/> 를 못 채웠어도).
        /// 다이스는 1-10, 장비는 2-10 이다. 스테이지를 통째로 깨면 어차피 열리므로
        /// <see cref="requiredClear"/> 는 그 스테이지 번호 그대로다(여는 쪽이 둘이 아니라 빠른 길 하나가 더 있는 것).
        /// </summary>
        public int requiredWave;

        /// <summary><see cref="requiredWave"/> 를 세는 스테이지. 웨이브 조건이 없으면 뜻이 없다.</summary>
        public int requiredWaveStage = 1;

        /// <summary>
        /// 0 보다 크면 <b>다이스 하나라도 이 레벨에 닿아야</b> 열린다(요구 클리어와 함께 — 둘 다 채워야 한다).
        /// 승급 가이드처럼 스테이지가 아니라 성장 상태에 걸리는 것.
        /// </summary>
        public int requiredDiceLevel;

        /// <summary>
        /// 참이면 <b>첫 판이 끝난 뒤</b>(이겼든 졌든, 몇 웨이브든) 열린다. 스테이지 보상 가이드처럼 "한 번 죽어 봐야 의미가 있는" 것.
        /// 이미 웨이브를 깬 기록이 있는 세이브는 판을 마친 것으로 본다. <see cref="requiredClear"/> 는 그대로 1 이다(통째로 깨도 열린다).
        /// </summary>
        public bool requiresRunEnded;

        public UnlockPresentation presentation;

        /// <summary>해금 연출과 잠긴 탭 안내에 쓰는 이름.</summary>
        public string displayName = string.Empty;

        /// <summary>해금 연출 말풍선의 둘째 줄 — 무엇을 하는 곳인지 한 문장.</summary>
        public string description = string.Empty;

        /// <summary>가이드: 입구를 가리키며 하는 말. <see cref="UnlockPresentation.Guide"/> 일 때만 쓴다.</summary>
        public string guideTapText = string.Empty;

        /// <summary>가이드: 입구를 누른 뒤 열린 화면 위에서 하는 말. 비면 누르는 것으로 끝난다.</summary>
        public string guideDetailText = string.Empty;

        public ContentUnlockDefinition()
        {
        }

        public ContentUnlockDefinition(
            ContentId contentId, int requiredClear, UnlockPresentation presentation,
            string displayName, string description,
            string guideTapText = "", string guideDetailText = "", int requiredWave = 0, bool requiresRunEnded = false,
            int requiredWaveStage = 1, int requiredDiceLevel = 0)
        {
            this.requiredDiceLevel = requiredDiceLevel;
            this.requiredWave = requiredWave;
            this.requiredWaveStage = requiredWaveStage;
            this.requiresRunEnded = requiresRunEnded;
            this.contentId = contentId;
            this.requiredClear = requiredClear;
            this.presentation = presentation;
            this.displayName = displayName ?? string.Empty;
            this.description = description ?? string.Empty;
            this.guideTapText = guideTapText ?? string.Empty;
            this.guideDetailText = guideDetailText ?? string.Empty;
        }
    }

    /// <summary>
    /// 컨텐츠 해금의 규칙. 정본 수치는 SO 이고, 여기는 판정과 기본표다. (Docs/ContentUnlock.md)
    ///
    /// <b>열림은 저장하지 않는다.</b> "마지막으로 클리어한 스테이지 ≥ 요구 클리어" 로 매번 계산한다.
    /// 열림까지 세이브에 적으면 요구 스테이지를 고쳤을 때 이미 연 사람과 새로 여는 사람이 갈린다.
    /// 저장하는 것은 <b>연출을 봤는가</b> 하나다.
    /// </summary>
    public static class ContentUnlockRules
    {
        /// <summary>승급 가이드가 열리는 다이스 레벨(승급 첫 단계 <c>PromotionRules</c> 의 레벨 5).</summary>
        public const int PromotionGuideDiceLevel = 5;

        /// <summary>
        /// 시너지 가이드를 보기 전까지 스테이지 입장 버튼을 가리는가. 첫 판에서 지고 나왔는데(<paramref name="defeated"/>)
        /// 다이스계 시너지가 열려 있고 한 번도 안 굴렸으면(<paramref name="diceRerolls"/> 0) 가이드를 먼저 보게 한다.
        /// </summary>
        public static bool IsStageEntryHeldForSynergyGuide(bool defeated, bool diceSynergyOpen, int diceRerolls)
        {
            return defeated && diceSynergyOpen && diceRerolls <= 0;
        }

        /// <summary>
        /// 시너지 가이드(첫 리롤)를 마친 뒤 <b>첫 판의 두 번째 소환</b>을 노멀 다이스로 고정하는가. 같은 다이스가 둘이어야
        /// 시너지 조건이 바로 차오르는 것을 보여 줄 수 있다. 한 판에만 쓰고(<paramref name="alreadyDone"/>) 다시는 안 건다.
        /// <paramref name="summonsSoFar"/> 는 이번 판에 이미 한 소환 수라 1 이면 지금이 두 번째다.
        /// </summary>
        public static bool ShouldForceNormalSecondSummon(bool alreadyDone, bool diceSynergyOpen, int diceRerolls, int summonsSoFar)
        {
            return !alreadyDone && diceSynergyOpen && diceRerolls > 0 && summonsSoFar == 1;
        }

        public static bool IsOpen(ContentUnlockDefinition definition, int lastClearedStage, Func<int, int> bestWaveOf = null, bool runEnded = false,
            int maxDiceLevel = 0)
        {
            if (definition == null)
                return false;

            if (definition.requiredDiceLevel > 0 && maxDiceLevel < definition.requiredDiceLevel)
                return false;

            if (lastClearedStage >= definition.requiredClear)
                return true;

            if (definition.requiredWave > 0 && BestWave(bestWaveOf, definition.requiredWaveStage) >= definition.requiredWave)
                return true;

            // 1스테이지에서 웨이브를 하나라도 깬 기록이 있으면 판을 마친 것이다(이 기능 이전 세이브).
            return definition.requiresRunEnded && (runEnded || BestWave(bestWaveOf, 1) >= 1);
        }

        /// <summary>
        /// 언제 열리는지 한 문장. 잠긴 탭 안내와 재화 설명 창의 바로가기가 같이 쓴다.
        /// 여는 길이 둘이면(스테이지 클리어 또는 웨이브) <b>빠른 쪽</b>을 말한다.
        /// </summary>
        public static string ConditionText(ContentUnlockDefinition definition)
        {
            if (definition == null)
                return "곧 열려요.";
            if (definition.requiredDiceLevel > 0)
                return "다이스 하나가 Lv" + definition.requiredDiceLevel + "가 되면 열려요.";
            if (definition.requiredWave > 0)
                return definition.requiredWaveStage + "스테이지 " + definition.requiredWave + "웨이브를 클리어하면 열려요.";
            if (definition.requiresRunEnded)
                return "첫 전투를 마치면 열려요.";
            return definition.requiredClear > 0 ? definition.requiredClear + "스테이지를 클리어하면 열려요." : "곧 열려요.";
        }

        /// <summary><see cref="ConditionText"/> 의 짧은 꼴. 좁은 칸에 적는다. 예: "4스테이지 클리어".</summary>
        public static string ConditionShort(ContentUnlockDefinition definition)
        {
            if (definition == null)
                return "곧 열려요";
            if (definition.requiredDiceLevel > 0)
                return "다이스 Lv" + definition.requiredDiceLevel;
            if (definition.requiredWave > 0)
                return definition.requiredWaveStage + "스테이지 " + definition.requiredWave + "웨이브";
            if (definition.requiresRunEnded)
                return "첫 전투 후";
            return definition.requiredClear > 0 ? definition.requiredClear + "스테이지 클리어" : "곧 열려요";
        }

        /// <summary>그 스테이지에서 깬 가장 높은 웨이브. 조회가 없으면 0 이다.</summary>
        private static int BestWave(Func<int, int> bestWaveOf, int stage)
        {
            return bestWaveOf != null ? bestWaveOf(stage) : 0;
        }

        /// <summary>
        /// 입구를 보이는가. 열렸어도 <b>연출을 아직 안 봤으면 숨긴다</b> — 연출이 입구를
        /// 튀어나오게 하는데, 이미 보이고 있으면 무엇이 새로 생겼는지 알 수 없다.
        /// </summary>
        public static bool IsVisible(
            ContentUnlockDefinition definition, int lastClearedStage, ICollection<ContentId> announced, Func<int, int> bestWaveOf = null,
            bool runEnded = false, int maxDiceLevel = 0)
        {
            if (!IsOpen(definition, lastClearedStage, bestWaveOf, runEnded, maxDiceLevel))
                return false;

            return definition.presentation == UnlockPresentation.Quiet || announced.Contains(definition.contentId);
        }

        /// <summary>열렸는데 연출을 아직 안 본 것이 있는가.</summary>
        public static bool HasPending(
            IReadOnlyList<ContentUnlockDefinition> definitions, int lastClearedStage, ICollection<ContentId> announced, Func<int, int> bestWaveOf = null,
            bool runEnded = false, int maxDiceLevel = 0)
        {
            return VisitQueue(definitions, lastClearedStage, announced, bestWaveOf, runEnded, maxDiceLevel).Count > 0;
        }

        /// <summary>
        /// 이번 로비 진입에서 보여 줄 연출, 표 순서대로.
        ///
        /// <b>가이드 하나에서 끊는다(그 가이드는 포함).</b> 한 번 들어온 로비에서 가이드가 둘이면
        /// 유저는 마지막 것만 기억한다. 뒤에 남은 것은 다음 진입에 이어서 나온다 — 그래서 같은
        /// 클리어에 걸린 것끼리는 <b>표에서 연출을 가이드보다 앞에</b> 둔다.
        /// </summary>
        public static List<ContentUnlockDefinition> VisitQueue(
            IReadOnlyList<ContentUnlockDefinition> definitions, int lastClearedStage, ICollection<ContentId> announced,
            Func<int, int> bestWaveOf = null, bool runEnded = false, int maxDiceLevel = 0)
        {
            var queue = new List<ContentUnlockDefinition>();
            if (definitions == null)
                return queue;

            for (int i = 0; i < definitions.Count; i++)
            {
                ContentUnlockDefinition d = definitions[i];
                if (d == null || d.presentation == UnlockPresentation.Quiet)
                    continue;

                if (!IsOpen(d, lastClearedStage, bestWaveOf, runEnded, maxDiceLevel) || announced.Contains(d.contentId))
                    continue;

                queue.Add(d);
                if (d.presentation == UnlockPresentation.Guide)
                    break;
            }

            return queue;
        }

        /// <summary>
        /// 연출 기록이 없는 세이브를 "이미 본 것" 으로 채워야 하는가.
        ///
        /// 이 기능보다 먼저 생긴 세이브에는 기록이 없다. 그대로 두면 10스테이지까지 깬 사람에게
        /// 연출 열 개가 한꺼번에 쏟아진다. 반대로 <b>한 판도 안 깬 세이브는 채우지 않는다</b> —
        /// 튜토리얼만 마친 신규 유저라, 다이스 가이드를 받아야 한다.
        /// </summary>
        public static bool ShouldBackfill(bool initialized, int lastClearedStage)
        {
            return !initialized && lastClearedStage >= 1;
        }

        /// <summary>
        /// 세이브의 스테이지 기록에서 마지막으로 클리어한 스테이지를 뽑는다.
        /// <c>StageProgressManager.GetLastClearedStageIndex</c> 와 같은 판정이다(최고 등급이 None 보다 크면 클리어).
        /// 키가 숫자가 아니면 건너뛴다.
        /// </summary>
        public static int LastClearedFromSave(SaveState state)
        {
            int last = 0;
            if (state == null)
                return last;

            foreach (KeyValuePair<string, StageRecordSave> pair in state.Stage.Records)
            {
                if (pair.Value == null || pair.Value.BestClearGrade <= 0)
                    continue;

                if (int.TryParse(pair.Key, out int index))
                    last = OJMath.Max(last, index);
            }

            return last;
        }

        /// <summary>
        /// 표가 성한지 본다. 비어 있으면 문제 없음.
        /// <list type="bullet">
        /// <item>모든 <see cref="ContentId"/> 가 <b>빠짐없이 한 번씩</b> — 빠진 것은 영영 안 열린다.</item>
        /// <item>요구 클리어는 0 이상, <paramref name="stageCount"/> 이하(0 이면 그 검사는 건너뛴다).</item>
        /// <item>이름이 비면 연출과 잠긴 탭 안내가 빈 글자가 된다.</item>
        /// <item>가이드인데 가리키며 할 말이 없으면 무엇을 누르라는지 모른다.</item>
        /// <item>요구 클리어는 표 순서대로 줄지 않아야 한다 — <see cref="VisitQueue"/> 가 표 순서로 끊기 때문이다.</item>
        /// </list>
        /// </summary>
        public static List<string> Validate(IReadOnlyList<ContentUnlockDefinition> definitions, int stageCount)
        {
            var problems = new List<string>();
            if (definitions == null)
            {
                problems.Add("표가 없다.");
                return problems;
            }

            var seen = new HashSet<ContentId>();
            int previousRequired = 0;

            for (int i = 0; i < definitions.Count; i++)
            {
                ContentUnlockDefinition d = definitions[i];
                if (d == null)
                {
                    problems.Add(i + "번 줄이 비었다.");
                    continue;
                }

                string at = d.contentId + "(" + i + "번 줄)";

                if (!seen.Add(d.contentId))
                    problems.Add(at + ": 중복이다.");

                if (d.requiredWave < 0)
                    problems.Add(at + ": 요구 웨이브가 음수다.");
                else if (d.requiredWave > 0 && d.requiredClear < 1)
                    problems.Add(at + ": 요구 웨이브가 있는데 요구 클리어가 0 이다 — 처음부터 열려 있어 웨이브 조건이 뜻이 없다.");

                if (d.requiredWave > 0)
                {
                    if (d.requiredWaveStage < 1)
                        problems.Add(at + ": 요구 웨이브의 스테이지가 1 보다 작다.");
                    else if (d.requiredWaveStage > d.requiredClear)
                        problems.Add(at + ": 요구 웨이브의 스테이지 " + d.requiredWaveStage + " 가 요구 클리어 " + d.requiredClear + " 보다 크다 — 그 스테이지를 깨기 전에 이미 열려 웨이브 조건이 뜻이 없다.");
                }

                if (d.requiresRunEnded && d.requiredClear < 1)
                    problems.Add(at + ": 판 종료 조건이 있는데 요구 클리어가 0 이다 — 처음부터 열려 있어 조건이 뜻이 없다.");

                if (d.requiredDiceLevel < 0)
                    problems.Add(at + ": 요구 다이스 레벨이 음수다.");

                if (d.requiredClear < 0)
                    problems.Add(at + ": 요구 클리어가 음수다.");
                else if (stageCount > 0 && d.requiredClear > stageCount)
                    problems.Add(at + ": 요구 클리어 " + d.requiredClear + " 가 스테이지 수 " + stageCount + " 를 넘어 영영 안 열린다.");

                if (d.requiredClear < previousRequired)
                    problems.Add(at + ": 요구 클리어 " + d.requiredClear + " 가 앞 줄(" + previousRequired + ")보다 작다. 표는 해금 순서대로 적는다.");
                previousRequired = OJMath.Max(previousRequired, d.requiredClear);

                if (string.IsNullOrEmpty(d.displayName))
                    problems.Add(at + ": 이름이 비었다.");

                if (d.presentation == UnlockPresentation.Guide && string.IsNullOrEmpty(d.guideTapText))
                    problems.Add(at + ": 가이드인데 가리키며 할 말(guideTapText)이 없다.");
            }

            foreach (ContentId id in Enum.GetValues(typeof(ContentId)))
            {
                if (!seen.Contains(id))
                    problems.Add(id + ": 표에 없다. 영영 안 열린다.");
            }

            return problems;
        }

        /// <summary>
        /// 기본표. SO 에셋을 처음 만들 때와, 에셋이 없을 때의 폴백이 이것을 쓴다 —
        /// <b>기본값이 두 벌이 되지 않게</b> 한 곳에서만 적는다. (Docs/ContentUnlock.md 의 표와 같다)
        /// </summary>
        public static List<ContentUnlockDefinition> BuildDefaults()
        {
            return new List<ContentUnlockDefinition>
            {
                // 0클리어 — 튜토리얼 직후 다이스 강화 가이드 → 고기 축제 가이드 → 입장 유도(2026-11 재설계).
                new ContentUnlockDefinition(ContentId.Dice, 0, UnlockPresentation.Guide,
                    "다이스", "다이스를 강화하면\n전투에서 더 강해져요.",
                    "다이스가 열렸어요!\n강화해 봐요.",
                    "여기서 다이스를 강화하고\n새 다이스를 열 수 있어요."),
                new ContentUnlockDefinition(ContentId.MeatFestival, 0, UnlockPresentation.Guide,
                    "고기 축제", "시간이 지나면 고기가 구워져요.\n눌러서 받아요!",
                    "고기가 구워졌어요! 눌러 보세요.",
                    "고기는 시간이 지나면 쌓여요.\n가득 차기 전에 받아 가요."),

                // 다이스 하나가 Lv5 가 되면(승급 첫 단계) 승급 가이드. 스테이지와 무관해 요구 클리어 0 줄에 둔다.
                new ContentUnlockDefinition(ContentId.Promotion, 0, UnlockPresentation.Guide,
                    "다이스 승급", "Lv5 가 된 다이스는\n승급 미션으로 더 강해져요.",
                    "다이스가 Lv5 가 됐어요!\n승급을 확인해 봐요.",
                    "다이스 정보에서 승급 미션을 등록하고\n채우면 다이스가 한 단계 강해져요.",
                    requiredDiceLevel: PromotionGuideDiceLevel),

                // 1스테이지 — <b>이 순서가 곧 나오는 순서다</b>(표 순서 = VisitQueue 순서).
                // 첫 판이 끝난 뒤(몇 웨이브에서 죽었든) 웨이브 보상 가이드가 나오고, 진 판이면 시너지 가이드가 이어진다(표 밖, 디렉터가 건다).
                // 1스테이지를 깨면 핀볼 가이드(첫 판은 대박까지 고정, 킹 노멀 지급). 방치 보상·별의 시련·이벤트는 입구만 보이고 레드닷.
                new ContentUnlockDefinition(ContentId.StageReward, 1, UnlockPresentation.Guide,
                    "웨이브 보상", "웨이브를 깰수록\n보상을 받아요.",
                    "웨이브를 깨면 보상을 받아요!\n눌러서 확인해 봐요.",
                    "웨이브를 많이 깰수록\n더 좋은 보상이 열려요.",
                    requiresRunEnded: true),
                new ContentUnlockDefinition(ContentId.IdleReward, 1, UnlockPresentation.Quiet,
                    "방치 보상", "게임을 꺼 둬도 보상이 쌓여요.\n자주 받으러 와요!"),
                new ContentUnlockDefinition(ContentId.StageStar, 1, UnlockPresentation.Quiet,
                    "별의 시련", "별을 모으면 보상을 받아요."),
                new ContentUnlockDefinition(ContentId.EventMinigame, 1, UnlockPresentation.Quiet,
                    "이벤트", "핀볼에서 모은 재화로\n이벤트를 즐겨요."),
                new ContentUnlockDefinition(ContentId.Pinball, 1, UnlockPresentation.Guide,
                    "핀볼", "티켓으로 핀볼을 굴려\n고기와 보상을 받아요.",
                    "핀볼이 열렸어요! 눌러 보세요.",
                    "티켓으로 공을 쏘면\n맞힌 핀만큼 보상을 받아요."),

                // 2클리어 — 장비는 2스테이지 10웨이브(2-10)를 깨도 열린다. 무기를 눌러 강화해 보는 데까지 간다.
                new ContentUnlockDefinition(ContentId.Equipment, 2, UnlockPresentation.Guide,
                    "장비", "장비를 강화하면 다이스가 더 세져요.",
                    "2스테이지 10웨이브를 넘었어요!\n장비가 열렸어요. 눌러 보세요.",
                    "골드로 장비를 강화하면\n모든 다이스의 공격력이 올라요.",
                    requiredWave: 10, requiredWaveStage: 2),

                // 3클리어 — 클리어 직후 아랫줄이 봉인되고(TowerSealDirector) 탑 1층을 깨야 풀린다.
                // 탑 가이드는 진행 방식만 말한다(킹은 핀볼 가이드가 이미 줬다). 연출(퀘스트)을 가이드(탑)보다 앞에 둔다.
                new ContentUnlockDefinition(ContentId.Quest, 3, UnlockPresentation.Announce,
                    "퀘스트", "미션을 깨고 보상을 받아요."),
                new ContentUnlockDefinition(ContentId.Tower, 3, UnlockPresentation.Guide,
                    "무한의 탑", "층을 하나씩 올라\n보상을 받아요.",
                    "무한의 탑이 열렸어요! 눌러 보세요.",
                    "층을 골라 도전하고, 깨면 다음 층이 열려요.\n1층을 깨면 봉인된 아랫줄이 풀리고,\n층을 깰수록 보상이 커져요."),

                // 4클리어
                new ContentUnlockDefinition(ContentId.Membership, 4, UnlockPresentation.Quiet,
                    "멤버십", "멤버십 혜택을 받아요."),
                new ContentUnlockDefinition(ContentId.SpecialSevenDays, 4, UnlockPresentation.Quiet,
                    "특별한 7일", "7일 동안 매일 보석을 받아요."),
                new ContentUnlockDefinition(ContentId.Sweep, 4, UnlockPresentation.Guide,
                    "소탕", "깬 스테이지의 보상을 바로 받아요.",
                    "소탕이 열렸어요! 눌러 보세요.",
                    "고기를 써서 깬 스테이지 보상을\n전투 없이 받아요."),

                // 5클리어
                new ContentUnlockDefinition(ContentId.SeasonPass, 5, UnlockPresentation.Quiet,
                    "시즌 패스", "고기를 쓰면 패스가 올라\n보상을 받아요."),
                new ContentUnlockDefinition(ContentId.Shop, 5, UnlockPresentation.Guide,
                    "상점", "보석을 뽑아 장비에 끼워요.",
                    "상점이 열렸어요! 눌러 보세요.",
                    "보석을 뽑아서 장비 칸에 끼우면\n능력치가 올라요."),

                // 6클리어
                new ContentUnlockDefinition(ContentId.Relic, 6, UnlockPresentation.Guide,
                    "유물", "유물을 소환해\n전투를 유리하게 만들어요.",
                    "유물이 열렸어요! 눌러 보세요.",
                    "유물은 전투 내내 효과를 줘요.\n소환하고 레벨을 올려 봐요."),
            };
        }
    }
}

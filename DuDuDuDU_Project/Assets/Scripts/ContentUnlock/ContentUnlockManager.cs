using System;
using System.Collections.Generic;
using UnityEngine.Scripting;
using OJ.Core;
using OJ.DI;
using OJ.Save;
using OJ.Stage;

namespace OJ.ContentUnlock
{
    /// <summary>
    /// 로비 컨텐츠가 열렸는가, 보이는가, 그리고 <b>해금 연출을 봤는가</b>. (Docs/ContentUnlock.md)
    ///
    /// <b>열림은 저장하지 않는다</b>(<see cref="ContentUnlockRules"/> 주석). 마지막 클리어
    /// 스테이지를 <see cref="StageProgressManager"/> 에서 매번 읽고, 이 매니저가 드는 것은
    /// "연출을 끝까지 봤는가" 하나다.
    ///
    /// <b>MonoBehaviour 가 아니다.</b> <c>GameContainer</c> 가 만들고 <c>SaveService</c> 가 저장한다.
    /// </summary>
    [Preserve]
    public sealed class ContentUnlockManager : ISaveStateOwner
    {
        /// <summary>과도기 다리. 대입은 <c>GameContainer</c> 에서만 한다.</summary>
        public static ContentUnlockManager Instance { get; internal set; }

        private readonly HashSet<ContentId> announced = new HashSet<ContentId>();

        /// <summary>
        /// 연출 기록을 들고 있는 세이브인가. <b>기본값이 true 다</b> — 세이브 파일이 없는 첫 실행은
        /// <c>ReadFrom</c> 이 안 불리고, 그 사람은 처음부터 기록을 쌓는다. 파일을 읽으면 적힌 값으로 덮인다.
        /// </summary>
        private bool initialized = true;

        /// <summary>
        /// 이 기능보다 먼저 생긴 세이브라, 이미 열린 것을 "본 것" 으로 채워야 한다.
        /// <b>읽을 때 바로 채우지 않는다</b> — 무엇이 열렸는지는 표(SO)가 알고, 표는 씬이 선 뒤에만
        /// 읽을 수 있다(<see cref="ContentUnlockDatabaseProvider"/> 주석). 처음 물을 때 채운다.
        /// </summary>
        private bool pendingBackfill;

        /// <summary>첫 판이 끝났는가(<see cref="ContentUnlockDefinition.requiresRunEnded"/>). 한 번 켜지면 꺼지지 않는다.</summary>
        private bool firstRunEnded;

        /// <summary>
        /// 판을 마친 적이 있는가. 첫 판 기록이 없어도 <b>웨이브를 깬 기록이 있으면</b> 마친 것으로 본다(이 기능 이전 세이브).
        /// </summary>
        public bool RunEnded => firstRunEnded;

        private bool firstDefeated;

        private bool synergyOpeningSummonDone;

        /// <summary>
        /// 이번 소환이 "시너지 가이드 뒤 첫 판의 두 번째 소환" 이라 노멀로 고정돼야 하는가. 맞으면 <b>그 자리에서 썼다고 적는다</b>
        /// (저장). 한 번만 참이다 — 호출하는 쪽은 참이면 반드시 노멀을 소환할 것.
        /// </summary>
        public bool TryTakeSynergyOpeningSummon(int summonsSoFar)
        {
            OJ.Synergy.SynergyManager synergy = OJ.Synergy.SynergyManager.Instance;
            if (synergy == null)
                return false;

            if (!ContentUnlockRules.ShouldForceNormalSecondSummon(synergyOpeningSummonDone,
                    synergy.IsOpen(SynergyCategory.Dice), synergy.GetRerolls(SynergyCategory.Dice), summonsSoFar))
                return false;

            synergyOpeningSummonDone = true;
            GameContainer.SaveService?.SaveAll();
            return true;
        }

        /// <summary>첫 판에서 진 적이 있는가. 시너지 가이드는 이긴 판이 아니라 <b>진 판</b> 뒤에 나온다.</summary>
        public bool Defeated => firstDefeated;

        /// <summary>옛 시작 고기 기록. 2026-11 재설계로 고기 축제가 튜토리얼 직후로 돌아와 더는 주지 않는다 — 세이브 왕복을 위해 들고만 있다.</summary>
        private bool starterMeatGranted;

        /// <summary>
        /// 시너지 가이드를 보기 전까지 입장 버튼을 가린다(<see cref="ContentUnlockRules.IsStageEntryHeldForSynergyGuide"/>).
        /// 가이드를 끝까지 보면 다이스계 리롤이 1이 되어 풀린다.
        /// </summary>
        public bool IsStageEntryHeld
        {
            get
            {
                OJ.Synergy.SynergyManager synergy = OJ.Synergy.SynergyManager.Instance;
                return synergy != null && ContentUnlockRules.IsStageEntryHeldForSynergyGuide(
                    firstDefeated, synergy.IsOpen(SynergyCategory.Dice), synergy.GetRerolls(SynergyCategory.Dice));
            }
        }

        /// <summary>
        /// 튜토리얼이 아닌 판이 끝났다(이겼든 졌든). 처음 한 번만 적고 그 자리에서 저장한다 —
        /// 로비에 돌아와 스테이지 보상 가이드가 나오는 것이 이 기록 덕분이다.
        /// </summary>
        public void MarkRunEnded(bool defeated = false)
        {
            if (firstRunEnded && (firstDefeated || !defeated))
                return;

            firstRunEnded = true;
            if (defeated)
                firstDefeated = true;
            GameContainer.SaveService?.SaveAll();
            OnChanged?.Invoke();
        }

        /// <summary>연출을 봤다고 적었을 때. 로비 입구들이 보임을 다시 맞춘다.</summary>
        public event Action OnChanged;

        private static IReadOnlyList<ContentUnlockDefinition> Definitions =>
            ContentUnlockDatabaseProvider.Database.Definitions;

        /// <summary>마지막으로 클리어한 스테이지. 0 이면 아직 한 판도 안 깼다.</summary>
        public int LastClearedStage =>
            StageProgressManager.Instance != null ? StageProgressManager.Instance.GetLastClearedStageIndex() : 0;

        /// <summary>가진 다이스 중 가장 높은 레벨. 다이스 레벨로 여는 컨텐츠(<c>requiredDiceLevel</c>, 승급)가 본다.</summary>
        public static int MaxDiceLevel
        {
            get
            {
                OJ.Dice.DiceLevelManager levels = OJ.Dice.DiceLevelManager.Instance;
                if (levels == null)
                    return 0;

                int max = 0;
                for (int i = 0; i < (int)OJ.DiceType.Max; i++)
                    max = Math.Max(max, levels.GetLevel((OJ.DiceType)i));
                return max;
            }
        }

        /// <summary>연출(조용한 컨텐츠는 첫 누름)을 이미 봤는가. 조용한 입구의 "새로 열림" 레드닷이 본다.</summary>
        public bool IsAnnounced(ContentId id)
        {
            ApplyBackfillIfNeeded();
            return announced.Contains(id);
        }

        /// <summary>그 스테이지에서 깬 가장 높은 웨이브. 웨이브로 여는 컨텐츠(<c>requiredWave</c>)가 본다.</summary>
        private static int BestWaveOf(int stage) =>
            StageProgressManager.Instance != null ? StageProgressManager.Instance.GetBestClearedWave(stage) : 0;

        public ContentUnlockDefinition GetDefinition(ContentId id)
        {
            return ContentUnlockDatabaseProvider.Database.Get(id);
        }

        /// <summary>요구 클리어를 넘었는가. 표에 없으면 열린 것으로 본다 — 검사가 먼저 운다.</summary>
        public bool IsOpen(ContentId id)
        {
            ContentUnlockDefinition definition = GetDefinition(id);
            return definition == null || ContentUnlockRules.IsOpen(definition, LastClearedStage, BestWaveOf, firstRunEnded, MaxDiceLevel);
        }

        /// <summary>입구를 보이는가. 열렸어도 연출 전이면 숨는다.</summary>
        public bool IsVisible(ContentId id)
        {
            ApplyBackfillIfNeeded();
            ContentUnlockDefinition definition = GetDefinition(id);
            return definition == null || ContentUnlockRules.IsVisible(definition, LastClearedStage, announced, BestWaveOf, firstRunEnded, MaxDiceLevel);
        }

        /// <summary>이번 로비 진입에 보여 줄 연출(가이드 하나에서 끊긴다).</summary>
        public List<ContentUnlockDefinition> GetVisitQueue()
        {
            ApplyBackfillIfNeeded();
            return ContentUnlockRules.VisitQueue(Definitions, LastClearedStage, announced, BestWaveOf, firstRunEnded, MaxDiceLevel);
        }

        /// <summary>
        /// 연출을 기다리는 것이 있는가. <b>로비의 자동 팝업(특별한 7일)이 이것을 보고 그 진입을 쉰다</b> —
        /// 해금 연출·가이드 위로 결제 창이 튀어나오면 흐름이 끊긴다.
        /// </summary>
        public bool HasPending()
        {
            ApplyBackfillIfNeeded();
            return ContentUnlockRules.HasPending(Definitions, LastClearedStage, announced, BestWaveOf, firstRunEnded, MaxDiceLevel);
        }

        /// <summary>
        /// 연출(가이드면 가이드까지)을 끝까지 봤다고 적고 <b>그 자리에서</b> 저장한다.
        /// 가이드 도중에 앱을 끄면 이 줄에 닿지 않으므로 다음 진입에 처음부터 다시 나온다.
        /// </summary>
        public void MarkAnnounced(ContentId id)
        {
            if (!announced.Add(id))
                return;

            initialized = true;
            GameContainer.SaveService?.SaveAll();
            OnChanged?.Invoke();
        }

        /// <summary>개발 치트: 연출 기록을 비운다. 열린 것들의 연출이 다음 로비 진입에 다시 나온다.</summary>
        public void ResetAnnouncements()
        {
            announced.Clear();
            pendingBackfill = false;
            firstRunEnded = false;
            firstDefeated = false;
            synergyOpeningSummonDone = false;
            GameContainer.SaveService?.SaveAll();
            OnChanged?.Invoke();
        }

        private void ApplyBackfillIfNeeded()
        {
            if (!pendingBackfill)
                return;

            pendingBackfill = false;
            initialized = true;

            IReadOnlyList<ContentUnlockDefinition> definitions = Definitions;
            int lastCleared = LastClearedStage;
            for (int i = 0; i < definitions.Count; i++)
            {
                ContentUnlockDefinition d = definitions[i];
                if (d != null && ContentUnlockRules.IsOpen(d, lastCleared, BestWaveOf, firstRunEnded, MaxDiceLevel))
                    announced.Add(d.contentId);
            }
        }

        // ── 저장 ───────────────────────────────────────────────────────

        public void WriteTo(SaveState state)
        {
            // 읽은 값 그대로 쓴다(채우기·연출 기록이 생겨야 true 가 된다). 채우기 전에 저장이 오면
            // "기록 없음" 이 그대로 남아야 다음 실행에서 채운다 — 그리고 SaveService 의 왕복 검사가
            // 읽은 것과 다시 쓴 것을 문자열로 대조한다.
            state.ContentUnlock.Initialized = initialized;
            state.ContentUnlock.FirstRunEnded = firstRunEnded;
            state.ContentUnlock.StarterMeatGranted = starterMeatGranted;
            state.ContentUnlock.FirstDefeated = firstDefeated;
            state.ContentUnlock.SynergyOpeningSummonDone = synergyOpeningSummonDone;

            state.ContentUnlock.Announced.Clear();
            var names = new List<string>();
            foreach (ContentId id in announced)
                names.Add(id.ToString());
            names.Sort(StringComparer.Ordinal);
            state.ContentUnlock.Announced.AddRange(names);
        }

        public void ReadFrom(SaveState state)
        {
            announced.Clear();
            foreach (string name in state.ContentUnlock.Announced)
            {
                // 모르는 이름은 버린다 — 컨텐츠가 표에서 빠졌거나 이름이 바뀐 것이다.
                if (Enum.TryParse(name, out ContentId id) && Enum.IsDefined(typeof(ContentId), id))
                    announced.Add(id);
            }

            initialized = state.ContentUnlock.Initialized;
            firstRunEnded = state.ContentUnlock.FirstRunEnded;
            starterMeatGranted = state.ContentUnlock.StarterMeatGranted;
            firstDefeated = state.ContentUnlock.FirstDefeated;
            synergyOpeningSummonDone = state.ContentUnlock.SynergyOpeningSummonDone;
            pendingBackfill = ContentUnlockRules.ShouldBackfill(initialized, ContentUnlockRules.LastClearedFromSave(state));
        }
    }
}

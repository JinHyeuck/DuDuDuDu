using System;
using UnityEngine;
using UnityEngine.UI;
using OJ.ContentUnlock;
using OJ.Core;
using OJ.DI;
using OJ.EventMinigame;
using OJ.IdleReward;
using OJ.Lobby;
using OJ.Mission;
using OJ.Pinball;
using OJ.SeasonPass;
using OJ.Shop;
using OJ.Stage;
using OJ.StageReward;
using OJ.StageStar;
using OJ.Synergy;
using OJ.Tower;
using OJ.UI;

namespace OJ.Bag
{
    /// <summary>
    /// 재화 설명 창의 획득처·소비처 칸이 데려다 주는 곳.
    ///
    /// <b>화면을 직접 열지 않고 로비 입구를 누른다</b>(<see cref="LobbyContentGate.ButtonOf"/>). 입구마다 다른 여는 절차
    /// (이벤트는 오늘 열린 것, 소탕은 클리어 검사, 새로 열림 레드닷)를 여기 또 적으면 갈라진다.
    /// </summary>
    public static class ItemShortcut
    {
        public readonly struct State
        {
            public readonly bool Open;
            /// <summary>못 가는 이유, 좁은 칸용.</summary>
            public readonly string Short;
            /// <summary>못 가는 이유 한 문장.</summary>
            public readonly string Message;

            public State(bool open, string shortText, string message)
            {
                Open = open;
                Short = shortText;
                Message = message;
            }
        }

        private static readonly State Ready = new State(true, string.Empty, string.Empty);

        public static State StateOf(ItemPlace place)
        {
            ContentUnlockManager unlock = ContentUnlockManager.Instance;

            if (ItemGuideRules.TryGetContent(place, out ContentId id))
            {
                // 전투에는 문지기가 없다. 해금은 표로 판정하고, 이동은 아래에서 로비가 아니라고 막는다.
                bool accessible = LobbyContentGate.Current != null
                    ? LobbyContentGate.Current.IsAccessible(id)
                    : unlock == null || unlock.IsVisible(id);
                if (!accessible)
                {
                    ContentUnlockDefinition definition = unlock?.GetDefinition(id);

                    // 조건은 채웠는데 안내를 아직 안 본 것. "2스테이지를 클리어하면" 이라고 하면 이미 깬 사람에게 틀린 말이다.
                    return unlock != null && unlock.IsOpen(id)
                        ? new State(false, "곧 열려요", "곧 열려요. 로비에서 안내를 확인해 주세요.")
                        : new State(false, ContentUnlockRules.ConditionShort(definition), ContentUnlockRules.ConditionText(definition));
                }
            }
            else if (place == ItemPlace.Synergy && unlock != null && !unlock.Defeated)
            {
                // 시너지는 해금표에 없다. 첫 패배 뒤에 열린다(UISynergyEntryButton.ApplyLock).
                return new State(false, "첫 패배 후", "전투에서 한 번 지면 열려요.");
            }

            // 기간이 끝난 7일 이벤트는 입구가 그림만 꺼져 있다.
            if (place == ItemPlace.SpecialSevenDays &&
                (SpecialSevenDaysManager.Instance == null || !SpecialSevenDaysManager.Instance.IsEntryVisible))
                return new State(false, "기간 종료", "이벤트 기간이 끝났어요.");

            return Ready;
        }

        /// <summary>그곳으로 간다. 못 가면 이유를 알리고 false.</summary>
        public static bool Go(ItemPlace place)
        {
            State state = StateOf(place);
            if (!state.Open)
            {
                Notice(ItemGuideRules.Name(place), state.Message);
                return false;
            }

            LobbyLayoutController lobby = UnityEngine.Object.FindFirstObjectByType<LobbyLayoutController>();
            if (lobby == null || LobbyContentGate.Current == null)
            {
                Notice(ItemGuideRules.Name(place), "전투가 끝나고 로비에서 갈 수 있어요.");
                return false;
            }

            UIService ui = GameContainer.UI;
            if (ui == null)
                return false;

            // 이미 그 화면 위에서 눌렀다면 위에 뜬 창만 걷는다. 닫았다 다시 열면 핀볼처럼 진행 중이던 것이 끊긴다.
            Type dialog = DialogOf(place);
            if (dialog != null && ui.CloseAbove(dialog))
                return true;

            ui.CloseAllPopups();

            switch (place)
            {
                case ItemPlace.Stage:
                    lobby.ShowTab(LobbyTab.Home);
                    return true;

                // 입구를 누르면 고기를 <b>받아 버린다</b>. 있는 자리만 보여 준다.
                case ItemPlace.MeatFestival:
                    lobby.ShowTab(LobbyTab.Home);
                    UIRewardFly.Punch(LobbyContentGate.Current.TargetOf(ContentId.MeatFestival));
                    return true;

                case ItemPlace.Synergy:
                    return Press(UnityEngine.Object.FindFirstObjectByType<UISynergyEntryButton>()?.GetComponentInChildren<Button>(true), place);
            }

            return ItemGuideRules.TryGetContent(place, out ContentId id) && Press(LobbyContentGate.Current.ButtonOf(id), place);
        }

        private static bool Press(Button button, ItemPlace place)
        {
            if (button == null)
            {
                Debug.LogError("[재화 설명] 로비에서 " + place + " 입구를 찾지 못했다.");
                return false;
            }

            button.onClick.Invoke();
            return true;
        }

        /// <summary>팝업으로 뜨는 화면. 로비 탭(상점·장비·다이스·유물)과 이벤트(매일 다른 화면)는 null.</summary>
        private static Type DialogOf(ItemPlace place)
        {
            switch (place)
            {
                case ItemPlace.StageReward: return typeof(UIStageRewardDialog);
                case ItemPlace.IdleReward: return typeof(UIIdleRewardDialog);
                case ItemPlace.Sweep: return typeof(UISweepCountDialog);
                case ItemPlace.StageStar: return typeof(UIStageStarDialog);
                case ItemPlace.Tower: return typeof(UITowerFloorSelectDialog);
                case ItemPlace.Quest: return typeof(UIQuestDialog);
                case ItemPlace.Pinball: return typeof(UIPinballPage);
                case ItemPlace.SeasonPass: return typeof(UISeasonPassDialog);
                case ItemPlace.SpecialSevenDays: return typeof(UISpecialSevenDaysDialog);
                case ItemPlace.Synergy: return typeof(UISynergyDialog);
                case ItemPlace.EventMinigame:
                    EventMinigameManager manager = EventMinigameManager.Instance;
                    if (manager == null)
                        return null;

                    switch (manager.OpenKind(EventMinigameClock.UtcNow))
                    {
                        case EventKind.Fishing: return typeof(UIFishingPage);
                        case EventKind.TreasureHunt: return typeof(UITreasureHuntPage);
                        default: return typeof(UIRaftingPage);
                    }
                default: return null;
            }
        }

        private static void Notice(string title, string message)
        {
            UIConfirmDialog dialog = GameContainer.UI?.Get<UIConfirmDialog>();
            if (dialog != null)
                dialog.Open(title, message, "확인", null, null);
        }
    }
}

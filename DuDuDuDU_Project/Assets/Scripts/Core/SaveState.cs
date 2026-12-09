using System;
using System.Collections.Generic;

namespace OJ.Core
{
    /// <summary>
    /// 저장되는 영구 상태 전부. (MIGRATION_BASELINE 7.2)
    ///
    /// <b>왜 하나로 모으나.</b> 지금은 매니저 9개가 각자 PlayerPrefs 키를 들고 각자 저장한다 —
    /// <c>OJ.Point.*</c>, <c>OJ.Bullet.Level.*</c>, <c>OJ.Equipment.Save</c>, <c>OJ.Relic.Save</c>,
    /// <c>OJ.Stage.Progress</c>, <c>OJ.StageReward.Progress</c>, <c>OJ.StageStar.Progress</c>,
    /// <c>OJ.IdleReward.*</c>. 그래서 <b>세이브의 일부만 쓰이다 중단되면 서로 어긋난 상태로 남는다</b> —
    /// 재화는 빠졌는데 장비는 안 올라간, 되돌릴 수 없는 상태가 나온다. 파일 하나를 원자적으로
    /// 쓰면(7.4) 전부 반영되거나 전부 안 되거나 둘 중 하나가 된다.
    ///
    /// <b>여기 안 오는 것: <c>RunHistoryManager</c>.</b> 그건 진단용 로그(런 30개 × 이벤트 400개)라
    /// 크기도 수명도 다르다. 세이브가 커지면 원자 쓰기 비용이 그만큼 오르고, 로그가 깨졌다고
    /// 진행도까지 잃을 이유가 없다. 별도 파일로 남긴다.
    ///
    /// <b>키가 문자열인 이유.</b> <c>OJ.Core</c> 는 <c>DiceType</c>·<c>PointType</c> 같은 enum 을
    /// 못 본다(asmdef 경계). 그런데 그 제약이 오히려 맞다 — 기존 코드는 enum 을 <b>정수로</b>
    /// 저장했고, 그래서 enum 에 값을 끼워 넣으면 저장된 값이 조용히 다른 것을 가리킨다.
    /// 실제로 이 리포에서 보석 <c>targetDiceType</c> 이 그렇게 어긋나 효과 52개가 죽어 있었다.
    /// 이름으로 저장하면 순서를 바꿔도 안전하고, 없어진 이름은 로드할 때 눈에 보인다.
    ///
    /// <b>컬렉션이 전부 get-only 인 이유.</b> Newtonsoft 는 set 할 수 없는 컬렉션 속성을
    /// <i>기존 인스턴스에 채워 넣는다.</i> 그래서 역직렬화 뒤에도 null 이 될 수 없다.
    /// 기존 매니저 4곳에 있던 <c>if (saveData.xxx == null) saveData.xxx = new List&lt;&gt;()</c>
    /// 방어 코드가 통째로 필요 없어진다. 비교자를 <see cref="StringComparer.Ordinal"/> 로
    /// 고정한 것도 같이 유지된다.
    ///
    /// <b><see cref="SortedDictionary{TKey,TValue}"/> 인 이유.</b> 출력이 넣은 순서와 무관하게
    /// 항상 같다. 세이브 파일을 diff 로 볼 수 있고, "저장→로드→저장" 이 바이트까지 같은지
    /// 테스트할 수 있다.
    /// </summary>
    public sealed class SaveState
    {
        /// <summary>
        /// 이 빌드가 쓰는 스키마 버전.
        ///
        /// 올려야 하는 때: 필드의 <b>의미</b>가 바뀔 때. 필드를 <i>더하는</i> 것은 올리지 않아도
        /// 된다 — 옛 세이브에는 그 키가 없고 기본값이 들어간다.
        /// </summary>
        public const int CurrentVersion = 1;

        /// <summary>이 세이브가 쓰여질 때의 스키마 버전. 반드시 JSON 첫 필드로 나간다.</summary>
        public int Version { get; set; } = CurrentVersion;

        /// <summary>
        /// 광고제거권을 샀는가.
        ///
        /// <b>컨텐츠 저장분이 아니라 계정 단위의 권리라 위쪽에 따로 둔다.</b>
        /// 지금은 보상 라운드의 「바로 전액 받기」만 이것을 보지만,
        /// 상점·다른 광고 지점도 같은 값을 보게 된다.
        ///
        /// <b>상품·결제 연동은 아직 없다.</b> <c>IRewardedAdService</c> 가 SDK 가 0 줄인 채
        /// 포트를 먼저 둔 것과 같은 이유다 — 붙이는 날 바꿀 곳을 하나로 묶어 둔다.
        /// </summary>
        public bool AdFree { get; set; }

        /// <summary>
        /// 고기 멤버십 만료 시각과 무료 소탕 사용량. <c>AdFree</c> 와 같은 계정 권리라 소유자도 같다
        /// (<c>OJ.Save.EntitlementManager</c>). 소탕 사용량을 여기 두는 이유는 그 한도를 멤버십이
        /// 풀기 때문이다 — 한도와 그것을 푸는 권리를 다른 매니저가 들면 둘이 어긋난다.
        /// </summary>
        public MembershipSave Membership { get; } = new MembershipSave();

        /// <summary><c>PointType</c> 이름 → 보유량. (<c>OJ.Point.*</c>)</summary>
        public SortedDictionary<string, int> Points { get; } = NewIntMap();

        /// <summary><c>DiceType</c> 이름 → 레벨. (<c>OJ.Bullet.Level.*</c>)</summary>
        public SortedDictionary<string, int> DiceLevels { get; } = NewIntMap();

        /// <summary>
        /// 보유한 <c>DiceType</c> 이름 → 1. (다이스 언락)
        ///
        /// <b>기본 다이스는 여기 오지 않는다.</b> "기본 5종은 처음부터 쓸 수 있어 해금 대상이
        /// 아니다"는 규칙이 이미 코드에 있고(<c>TowerProgressManager.IsDiceUnlocked</c>,
        /// <c>TowerDatabase.Validate</c>), 세이브에 또 적으면 정본이 셋이 된다.
        /// 덤으로 <b>세이브가 비거나 깨져도 기본 5종은 살아 있다</b> — 게임이 시작 불가 상태로
        /// 떨어지지 않는다.
        ///
        /// 값이 항상 1인데 <c>List&lt;string&gt;</c> 이 아닌 이유는 위 클래스 주석의
        /// <see cref="SortedDictionary{TKey,TValue}"/> 절 그대로다 — 출력이 넣은 순서와 무관하게
        /// 항상 같아야 "저장→로드→저장이 바이트까지 같은지"를 테스트할 수 있다.
        ///
        /// <b>버전은 올리지 않는다.</b> 필드를 <i>더하는</i> 것이라 옛 세이브에는 이 키가 없고,
        /// 그 상태는 "아직 아무것도 언락하지 않은 사람"과 정확히 같다.
        /// </summary>
        public SortedDictionary<string, int> OwnedDice { get; } = NewIntMap();

        /// <summary>유물. (<c>OJ.Relic.Save</c>)</summary>
        public RelicSave Relics { get; } = new RelicSave();

        /// <summary>장비·보석. (<c>OJ.Equipment.Save</c>)</summary>
        public EquipmentSave Equipment { get; } = new EquipmentSave();

        /// <summary>스테이지 진행도·보상. (<c>OJ.Stage.Progress</c> 외 2개)</summary>
        public StageSave Stage { get; } = new StageSave();

        /// <summary>
        /// 무한의 탑 진행도·해금·편성.
        ///
        /// <b>버전을 올리지 않았다.</b> 위 <see cref="CurrentVersion"/> 주석이 적어 둔 규칙
        /// 그대로다 — 필드를 <i>더하는</i> 것은 옛 세이브에 그 키가 없을 뿐이고 기본값이
        /// 들어간다. 여기서는 "탑을 한 번도 안 해 본 사람"과 정확히 같은 상태다.
        /// </summary>
        public TowerSave Tower { get; } = new TowerSave();

        /// <summary>방치 보상 타이머. (<c>OJ.IdleReward.*</c>)</summary>
        public IdleSave Idle { get; } = new IdleSave();

        /// <summary>
        /// 상점 일일 구매 기록. (<c>OJ.Shop.*</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> <see cref="CurrentVersion"/> 주석의 규칙대로 필드를
        /// <i>더하는</i> 것이라, 옛 세이브에는 이 키가 없고 그 상태는 "오늘 아무것도 안 산 사람"과
        /// 정확히 같다.
        /// </summary>
        public ShopSave Shop { get; } = new ShopSave();

        /// <summary>
        /// 핀볼의 특수 핀 게이지. (<c>OJ.Pinball.*</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> <see cref="CurrentVersion"/> 주석의 규칙대로 필드를
        /// <i>더하는</i> 것이라, 옛 세이브에는 이 키가 없고 그 상태는 "핀볼을 한 번도 안 해 본
        /// 사람"과 정확히 같다.
        /// </summary>
        public PinballSave Pinball { get; } = new PinballSave();

        /// <summary>
        /// 핀볼 보상 라운드(주사위 족보)의 진행분. (<c>OJ.Pinball.BonusDiceManager</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> <see cref="CurrentVersion"/> 주석의 규칙대로 필드를
        /// <i>더하는</i> 것이라, 예전 세이브에는 이 키가 없고 그 상태는 "보상 라운드를
        /// 한 번도 안 열어 본 사람"과 정확히 같다.
        /// </summary>
        public BonusDiceSave BonusDice { get; } = new BonusDiceSave();

        /// <summary>
        /// 일일 미션·업적. (<c>OJ.Mission.MissionManager</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> <see cref="CurrentVersion"/> 주석의 규칙대로 필드를
        /// <i>더하는</i> 것이라, 예전 세이브에는 이 키가 없고 그 상태는 "오늘 아무것도 안 한
        /// 신규 유저"와 정확히 같다. <b>업적의 누적 카운트는 소급되지 않는다</b> — 카운터가
        /// 없던 시절의 플레이는 셀 방법이 없고, 그 사실이 이 한 줄에 적혀 있어야 한다.
        /// </summary>
        public MissionSave Missions { get; } = new MissionSave();

        /// <summary>
        /// 시즌 패스. (<c>OJ.SeasonPass.SeasonPassManager</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> <see cref="CurrentVersion"/> 주석의 규칙대로 필드를
        /// <i>더하는</i> 것이라, 예전 세이브에는 이 키가 없고 그 상태는 "이번 시즌을 아직
        /// 시작하지 않은 사람"과 정확히 같다.
        /// </summary>
        public SeasonPassSave SeasonPass { get; } = new SeasonPassSave();

        /// <summary>
        /// 특별한 7일 출석. (<c>OJ.Shop.SpecialSevenDaysManager</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> 필드를 <i>더하는</i> 것이라 예전 세이브에는 이 키가 없고,
        /// 그 상태는 "오늘 처음 들어온 사람"과 같다 — 시작일이 비어 있으면 앱을 켠 날이 1일차가 된다.
        /// </summary>
        public SpecialSevenDaysSave SpecialSevenDays { get; } = new SpecialSevenDaysSave();

        /// <summary>
        /// 튜토리얼 진행. (<c>OJ.Tutorial.TutorialProgressManager</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> 필드를 <i>더하는</i> 것이라 예전 세이브에는 이 키가 없고,
        /// 그 상태는 "튜토리얼을 아직 안 한 사람"과 같다. 이미 스테이지를 깬 세이브를
        /// 튜토리얼로 끌고 가지 않는 판단은 읽는 쪽(매니저)이 한다.
        /// </summary>
        public TutorialSave Tutorial { get; } = new TutorialSave();

        /// <summary>
        /// 컨텐츠 해금 연출을 봤는가. (<c>OJ.ContentUnlock.ContentUnlockManager</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> 필드를 <i>더하는</i> 것이라 예전 세이브에는 이 키가 없고,
        /// 그 상태는 <see cref="ContentUnlockSave.Initialized"/> 가 false 인 것으로 읽힌다 —
        /// 이미 스테이지를 깬 세이브에 연출이 쏟아지지 않게 하는 판단은 읽는 쪽(매니저)이 한다.
        /// </summary>
        public ContentUnlockSave ContentUnlock { get; } = new ContentUnlockSave();

        /// <summary>
        /// 시너지 프리셋·리롤 누적. (<c>OJ.Synergy.SynergyManager</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> 필드를 <i>더하는</i> 것이라 예전 세이브에는 이 키가 없고,
        /// 그 상태는 "시너지를 한 번도 안 굴려 본 사람"과 같다.
        /// </summary>
        public SynergySave Synergy { get; } = new SynergySave();

        /// <summary>
        /// 다이스 승급 저장분. (<c>OJ.Dice.PromotionManager</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> 필드를 <i>더하는</i> 것이라 예전 세이브에는 이 키가 없고,
        /// 그 상태는 "승급을 한 번도 안 해 본 사람"과 같다.
        /// </summary>
        public PromotionSave Promotion { get; } = new PromotionSave();

        /// <summary>
        /// 이벤트 미니게임(낚시·보물찾기·래프팅) 저장분. (<c>OJ.EventMinigame.EventMinigameManager</c>)
        ///
        /// <b>버전을 올리지 않았다.</b> 필드를 <i>더하는</i> 것이라 예전 세이브에는 이 키가 없고,
        /// 그 상태는 "이벤트를 한 번도 안 해 본 사람"과 같다.
        /// </summary>
        public EventMinigameSave EventMinigames { get; } = new EventMinigameSave();

        internal static SortedDictionary<string, int> NewIntMap()
        {
            // Ordinal 을 못 박는다. 기본 비교자는 문화권을 타서 정렬 순서가 기계마다 달라질 수 있다.
            return new SortedDictionary<string, int>(StringComparer.Ordinal);
        }
    }

    /// <summary>유물 저장분.</summary>
    public sealed class RelicSave
    {
        /// <summary>유물 해금 판정에 쓰는 누적 소환 횟수.</summary>
        public int SummonCount { get; set; }

        /// <summary><c>RelicId</c> 이름 → 레벨. 레벨 0 은 넣지 않는다.</summary>
        public SortedDictionary<string, int> Levels { get; } = SaveState.NewIntMap();
    }

    /// <summary>장비·보석 저장분.</summary>
    public sealed class EquipmentSave
    {
        /// <summary><c>EquipmentType</c> 이름 → 강화 레벨.</summary>
        public SortedDictionary<string, int> Levels { get; } = SaveState.NewIntMap();

        /// <summary>
        /// <c>EquipmentType</c> 이름 → 슬롯에 낀 보석 id 배열.
        ///
        /// <b>빈 슬롯은 빈 문자열로 남긴다. 빼지 않는다.</b> 위치가 곧 슬롯 번호라
        /// 하나를 빼면 뒤가 전부 한 칸씩 당겨져 다른 슬롯에 낀 것이 된다.
        /// </summary>
        public SortedDictionary<string, List<string>> GemSlots { get; }
            = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);

        /// <summary>보석 id → 보유 개수. 0 개는 넣지 않는다.</summary>
        public SortedDictionary<string, int> GemInventory { get; } = SaveState.NewIntMap();
    }

    /// <summary>스테이지 진행도 저장분. 원래 매니저 3개에 흩어져 있던 것이다.</summary>
    public sealed class StageSave
    {
        /// <summary>스테이지 선택 화면에서 마지막으로 고른 스테이지.</summary>
        public int SelectedIndex { get; set; } = 1;

        /// <summary>해금된 가장 높은 스테이지.</summary>
        public int HighestUnlockedIndex { get; set; } = 1;

        /// <summary>
        /// 스테이지 번호 → 기록.
        ///
        /// 키가 int 가 아니라 문자열인 것은 JSON 객체의 키가 원래 문자열이기 때문이다.
        /// int 키 딕셔너리로 두면 직렬화기마다 다르게 처리해 왕복이 깨질 수 있다.
        /// </summary>
        public SortedDictionary<string, StageRecordSave> Records { get; }
            = new SortedDictionary<string, StageRecordSave>(StringComparer.Ordinal);

        /// <summary>수령한 스테이지 보상 id. (<c>OJ.StageReward.Progress</c>)</summary>
        public List<string> ClaimedRewardIds { get; } = new List<string>();

        /// <summary>수령한 별 보상 인덱스. (<c>OJ.StageStar.Progress</c>)</summary>
        public List<int> ClaimedStarRewardIndices { get; } = new List<int>();
    }

    /// <summary>스테이지 1개의 기록.</summary>
    public sealed class StageRecordSave
    {
        /// <summary>수령한 보상 비트플래그.</summary>
        public int ClaimedRewardFlags { get; set; }

        /// <summary>최고 클리어 등급.</summary>
        public int BestClearGrade { get; set; }

        /// <summary>도달한 가장 높은 웨이브.</summary>
        public int BestClearedWave { get; set; }
    }

    /// <summary>
    /// 무한의 탑 저장분.
    ///
    /// <b>스테이지 저장분과 합치지 않는다.</b> 둘은 같은 "진행도" 로 보이지만 축이 다르다 —
    /// 스테이지는 웨이브 기록과 등급별 보상 플래그를 들고, 탑은 클리어 시간과 해금 목록을
    /// 든다. 합치면 한쪽에만 있는 필드가 다른 쪽 기록마다 빈칸으로 따라다니고, 무엇보다
    /// <b>둘 중 하나를 초기화할 방법이 없어진다</b>(기획서 9장의 "300층 이후 시즌제·초기화"가
    /// 열려 있는 항목이라 그 여지를 미리 없애면 안 된다).
    /// </summary>
    public sealed class TowerSave
    {
        /// <summary>클리어한 가장 높은 층. 0 이면 아직 1층도 못 깼다는 뜻이다.</summary>
        public int HighestClearedFloor { get; set; }

        // "선택한 층" 은 저장하지 않는다. 고를 것이 없기 때문이다 —
        // 도전 가능한 층은 언제나 HighestClearedFloor + 1 하나뿐이다(반복 없음).

        /// <summary>
        /// 층 번호 → 기록. 키가 문자열인 이유는 <see cref="StageSave.Records"/> 와 같다.
        /// <b>클리어한 층만 들어간다</b> — 300칸을 미리 만들어 두면 세이브가 이유 없이 커진다.
        /// </summary>
        public SortedDictionary<string, TowerFloorRecordSave> Records { get; }
            = new SortedDictionary<string, TowerFloorRecordSave>(StringComparer.Ordinal);

        // 해금 목록은 저장하지 않는다. <b>층 번호의 함수</b>이기 때문이다 —
        // "몇 층까지 깼는가" 하나에서 어떤 스페셜·신화가 열렸는지가 결정된다
        // (TowerProgressManager.IsDiceUnlocked). 따로 저장하면 정본이 둘이 되고,
        // 둘이 어긋났을 때(세이브 손상, 해금 사다리 수정) 어느 쪽이 맞는지
        // 판단할 근거가 없어진다.

        /// <summary>
        /// 마지막으로 출전한 편성. <c>"DiceType이름:성급"</c> 형태의 문자열이다.
        ///
        /// 기획서 5.5 "최근 편성 저장 — 직전 출전 편성을 자동 저장한다". 문자열인 것은
        /// <see cref="SaveState"/> 가 enum 을 볼 수 없기 때문이고, 그 제약이 여기서도 맞다 —
        /// 없어진 다이스 이름은 불러올 때 걸러지고 빈 슬롯으로 남는다.
        /// </summary>
        public List<string> LastLoadout { get; } = new List<string>();

        /// <summary>
        /// 빈 슬롯 안내를 이미 봤는가. 기획서 5.5 "빈 슬롯 안내는 최초 출전 시 1회만 노출".
        /// </summary>
        public bool EmptySlotNoticeShown { get; set; }

        /// <summary>
        /// 탑 봉인 이야기의 진행. 0 = 아직, 1 = 처음 봉인되는 장면을 봤다, 2 = 처음 풀리는 장면까지 봤다.
        /// (<c>TowerSealDirector</c>) 처음 장면만 길게 보여 주고 이후 반복은 짧게 하려는 구분이다.
        /// <b>버전을 올리지 않았다</b> — 필드를 더하는 것이라 옛 세이브는 "아직" 과 같다.
        /// </summary>
        public int SealStory { get; set; }

        /// <summary>탑 1층을 깬 뒤 "킹 썬더를 신화석으로 강화해 보라" 는 로비 안내를 봤는가. 필드 추가라 버전은 그대로다.</summary>
        public bool KingUpgradeGuideDone { get; set; }
    }

    /// <summary>층 하나의 기록.</summary>
    public sealed class TowerFloorRecordSave
    {
        /// <summary>
        /// 최고 기록(밀리초). <b>초가 아니라 밀리초인 것이 중요하다.</b> 화면에는
        /// "42.3초" 처럼 소수 한 자리로 나가는데(기획서 5.6), 초를 정수로 저장하면
        /// 그 소수가 저장 왕복에서 사라져 기록 갱신이 0.1초 단위로 뭉개진다.
        /// float 로 두지 않는 것은 왕복 비교가 정확해야 하기 때문이다.
        /// </summary>
        public int BestClearMilliseconds { get; set; }

        /// <summary>이 층을 클리어한 적이 있는가. 최초 클리어 보상 중복 지급을 막는 기준이다.</summary>
        public bool Cleared { get; set; }

        /// <summary>
        /// 실패했을 때 남은 적 체력의 비율(0~100). 기획서 5.6 의 "보스 체력 12% 잔여 ·
        /// 이전보다 6%p 개선" 이 이 값의 차이다. <b>실패도 진척으로 읽히게</b> 하려면
        /// 실패 기록도 남아야 한다.
        /// </summary>
        public int BestRemainingHpPercent { get; set; } = 100;
    }

    /// <summary>
    /// 방치 보상 저장분.
    ///
    /// <b>UTC tick 이다.</b> 로컬 시각으로 저장하면 시간대를 넘나들거나 서머타임이 바뀔 때
    /// 경과 시간이 음수가 되거나 몇 시간씩 뛴다. 기존 코드도 UTC 였고 그대로 유지한다.
    /// </summary>
    public sealed class IdleSave
    {
        /// <summary>자동 전투 누적 시작 시각(UTC tick).</summary>
        public long AutoBattleStartUtcTicks { get; set; }

        /// <summary>고기 축제 누적 시작 시각(UTC tick).</summary>
        public long MeatFestivalStartUtcTicks { get; set; }
    }

    /// <summary>
    /// 상점의 일일 구매 기록. 일일상점 SOLD·다이스석 한도·골드 누진이 <b>같은 표 하나</b>를 쓴다.
    ///
    /// <b>왜 셋을 안 나눴나.</b> 셋 다 "오늘 이것을 몇 번 샀나"라는 같은 질문이고, 리셋 시점도
    /// 같다. 표를 셋으로 나누면 리셋 코드가 셋이 되고, 그중 하나를 빠뜨리는 사고가
    /// <b>날짜가 바뀌는 순간에만</b> 드러난다 — 개발 중에 가장 안 밟히는 경로다.
    /// </summary>
    /// <summary>고기 멤버십과 무료 소탕 사용량. (<c>OJ.Save.EntitlementManager</c>)</summary>
    public sealed class MembershipSave
    {
        /// <summary>멤버십 만료 시각(UTC tick). 0 이면 산 적이 없다(<c>MembershipRules.NoExpiry</c>).</summary>
        public long ExpiryUtcTicks { get; set; }

        /// <summary>
        /// <see cref="SweepUsedCount"/> 가 어느 날짜의 것인가. <c>yyyy-MM-dd</c>, 로컬 날짜.
        /// 오늘과 다르면 사용량은 0 으로 읽힌다(<c>MembershipRules.UsedToday</c>).
        /// </summary>
        public string SweepUsageDate { get; set; } = string.Empty;

        /// <summary>그날 돈 소탕 횟수. 멤버십 중에 돈 것도 센다(만료 당일에 한도가 바로 맞물리도록).</summary>
        public int SweepUsedCount { get; set; }
    }

    public sealed class ShopSave
    {
        /// <summary>
        /// 이 기록이 어느 날짜의 것인가. <c>yyyy-MM-dd</c> 형식이며 빈 문자열이면 "기록 없음"이다.
        /// 오늘과 다르면 <see cref="DailyPurchaseCounts"/> 를 통째로 버린다.
        ///
        /// <b>날짜 문자열이지 tick 이 아니다.</b> 갱신 기준이 "하루가 지났다"(경과 시간)가 아니라
        /// "날짜가 바뀌었다"이기 때문이다. tick 으로 두면 23시에 산 사람이 다음 날 22시까지
        /// 못 사게 된다.
        /// </summary>
        public string DailyResetDate { get; set; } = string.Empty;

        /// <summary>
        /// 구매 키 → 오늘 구매 횟수. 키는 <c>OJ.Shop.ShopPurchaseManager</c> 가 만든다
        /// (<c>daily:3</c>, <c>stone:MythicStone</c>, <c>gold:0</c> 꼴).
        /// </summary>
        public SortedDictionary<string, int> DailyPurchaseCounts { get; }
            = new SortedDictionary<string, int>(StringComparer.Ordinal);
    }

    /// <summary>
    /// 핀볼의 특수 핀 게이지. 판을 넘어 누적되고, 임계치에 닿으면 보상이 나가며 0으로 돌아간다.
    ///
    /// <b>왜 태그마다 필드를 만들지 않았나.</b> 특수 핀은 판(<c>PinballBoard</c>)에서 태그로
    /// 정의되고 <b>기획이 태그를 늘리면 늘어난다</b>. 필드로 두면 태그를 추가할 때마다
    /// 이 클래스와 마이그레이션이 따라 붙어야 하는데, 표 하나면 아무것도 안 고쳐도 된다.
    /// <see cref="ShopSave.DailyPurchaseCounts"/> 와 같은 판단이다.
    /// </summary>
    public sealed class PinballSave
    {
        /// <summary>
        /// 특수 핀 태그 → 누적 적중 수. 키는 <c>OJ.Pinball.PinballManager</c> 가 만든다
        /// (<c>tag:1</c> 꼴).
        /// </summary>
        public SortedDictionary<string, int> SpecialHitCounts { get; }
            = new SortedDictionary<string, int>(StringComparer.Ordinal);
    }

    /// <summary>
    /// 핀볼 보상 라운드의 진행분.
    ///
    /// <b><see cref="PinballSave"/> 와 저장 자리를 반드시 갈라 둔다.</b> 보상판의 핀을
    /// 맞힌 것이 핀볼 게이지를 올리면, 보상 라운드가 끝나면서 또 보상 라운드를 여는
    /// 무한 루프가 된다. 이름까지 다르게 둔 것은 그 둘을 헷갈리지 않기 위해서다.
    ///
    /// <b>주사위 눈과 락 상태는 여기 없다.</b> 굴림은 저장하지 않고 샷을 할 때만 굳힌다 —
    /// 샷이 재화가 실제로 움직이는 유일한 순간이기 때문이다. 앱이 굴림 도중에 죽으면
    /// 그 사이클의 주사위만 다시 굴린다.
    /// </summary>
    public sealed class BonusDiceSave
    {
        /// <summary>라운드가 열려 있는가. 재접속 시 이어할지 판정하는 값이다.</summary>
        public bool InProgress { get; set; }

        /// <summary>
        /// 남은 사이클 수. 광고를 보면 여기에 1 이 더해지고 <b>그 즉시 저장된다</b> —
        /// 굴히기 전에 앱이 죽으면 "광고는 봤는데 기회가 없다"가 된다.
        /// </summary>
        public int RemainingCycles { get; set; }

        /// <summary>
        /// 보상 배율. 센터핀 게이지를 한 번 더 채울 때마다 1 씩 오른다.
        ///
        /// <b>핀볼 배율 때문에 필요하다.</b> x100 으로 쏘면 한 세션에 센터핀 게이지가
        /// 두세 번 차는데, 그것을 무시하면 크게 쏜 보람이 사라진다. 라운드를 여러 번 여는
        /// 대신 <i>한 판의 보상</i>을 그만큼 곱한다 — 같은 판을 세 번 하게 만들 이유가 없다.
        /// </summary>
        public int RewardMultiplier { get; set; } = 1;

        /// <summary>
        /// 특수 핀 태그 → <b>이번 라운드의</b> 누적 적중 수.
        /// 키는 <c>OJ.Pinball.BonusDiceManager</c> 가 만든다(<c>tag:1</c> 꼴).
        /// 라운드가 끝나면 비운다.
        /// </summary>
        public SortedDictionary<string, int> PinCounts { get; }
            = new SortedDictionary<string, int>(StringComparer.Ordinal);

        /// <summary>
        /// 핀마다 이번 라운드에 걸린 보상의 <b>추첨 결과</b>(보상 풀의 인덱스). 키는 <c>tag:1</c> 꼴이다.
        ///
        /// 라운드를 열 때 한 번 뽑아 굳힌다 — 앱이 죽었다 돌아와도 핀 위의 보상이 바뀌면 안 되기 때문이다.
        /// 필드를 <i>더하는</i> 것이라 버전은 올리지 않았다: 예전 세이브에는 이 키가 없고, 그 상태는
        /// "라운드가 안 열렸거나, 열렸어도 아직 안 뽑은" 것과 같다(매니저가 첫 조회에 뽑는다).
        /// 라운드가 끝나면 비운다.
        /// </summary>
        public SortedDictionary<string, int> PinDraws { get; }
            = new SortedDictionary<string, int>(StringComparer.Ordinal);
    }

    /// <summary>
    /// 일일 미션·업적 저장분.
    ///
    /// <b>카운터 표가 둘인 이유.</b> 같은 행동 하나가 일일과 업적 양쪽을 올리는데
    /// (보석 뽑기가 그렇다) 수명이 정반대다 — <see cref="DailyCounts"/> 는 자정에 통째로
    /// 비워지고 <see cref="TotalCounts"/> 는 영영 늘기만 한다. 한 표로 두면 리셋이
    /// 업적 진행도를 지우고, 그 사고는 <b>날짜가 바뀌는 순간에만</b> 드러난다.
    ///
    /// 키는 <c>OJ.Core.MissionRules.CounterKey</c> 가 만든다(<c>GemMerge:Rare</c> 꼴).
    /// 정수가 아니라 이름인 이유는 이 클래스의 다른 표들과 같다.
    /// </summary>
    public sealed class MissionSave
    {
        /// <summary>
        /// 아래 일일분이 어느 날짜의 것인가. <c>yyyy-MM-dd</c> 이며 빈 문자열이면 "기록 없음"이다.
        /// 형식과 기준(로컬 자정)을 <c>OJ.Shop.ShopPurchaseManager</c> 와 <b>같은 함수로</b>
        /// 맞춘다 — 둘이 다른 시각에 리셋되면 화면의 남은시간 표시가 둘 중 하나와 어긋난다.
        /// </summary>
        public string DailyResetDate { get; set; } = string.Empty;

        /// <summary>오늘치 카운터. 날짜가 바뀌면 통째로 버린다.</summary>
        public SortedDictionary<string, int> DailyCounts { get; } = SaveState.NewIntMap();

        /// <summary>
        /// 오늘 보상을 받은 일일 미션 id.
        ///
        /// <b>달성과 수령을 따로 적는다.</b> 달성은 카운터로 계산되지만 수령은 그렇지 않다 —
        /// 두 번 받는 것을 막을 근거가 이 목록뿐이다.
        /// </summary>
        public List<string> ClaimedDailyIds { get; } = new List<string>();

        /// <summary>오늘 보상을 받은 추가 보상 문턱(3·5·7·10 같은 값 그대로).</summary>
        public List<int> ClaimedDailyTiers { get; } = new List<int>();

        /// <summary>
        /// 누적 카운터. <b>절대 비우지 않는다</b> — 업적이 (10/100) 처럼 이어서 세는 근거다.
        /// </summary>
        public SortedDictionary<string, int> TotalCounts { get; } = SaveState.NewIntMap();

        /// <summary>보상을 받은 업적 id. 한 번 들어가면 빠지지 않는다.</summary>
        public List<string> ClaimedAchievementIds { get; } = new List<string>();
    }

    /// <summary>
    /// 시즌 패스 저장분.
    ///
    /// <b>전부 이번 시즌 몫이다.</b> <see cref="SeasonId"/> 가 달라지면 아래가 통째로
    /// 비워진다 — 포인트도, 수령 기록도, <b>유료 트랙 활성화도</b>. 패스는 시즌마다 다시
    /// 사는 상품이라 활성화가 넘어오면 한 번 사고 영원히 쓰는 것이 된다.
    ///
    /// <b>수령 기록이 트랙별로 둘인 이유.</b> 한 레벨에 무료·유료 보상이 따로 있고 따로
    /// 받는다. 한 목록에 섞으면 "3레벨을 받았다" 가 어느 쪽인지 알 수 없어, 유료를 산
    /// 사람이 무료를 다시 받거나 그 반대가 된다.
    /// </summary>
    public sealed class SeasonPassSave
    {
        /// <summary>
        /// 이 기록이 어느 시즌의 것인가. <c>yyyy-MM</c> 이며 빈 문자열이면 "기록 없음"이다.
        /// <c>OJ.Core.SeasonPassRules.SeasonId</c> 가 만든다.
        /// </summary>
        public string SeasonId { get; set; } = string.Empty;

        /// <summary>이번 시즌에 쓴 고기의 누적. 레벨은 이 값에서 계산한다(따로 저장하지 않는다).</summary>
        public int Points { get; set; }

        /// <summary>유료 트랙을 열었는가. 시즌이 바뀌면 false 로 돌아간다.</summary>
        public bool PremiumUnlocked { get; set; }

        /// <summary>보상을 받은 무료 트랙 레벨.</summary>
        public List<int> ClaimedFreeLevels { get; } = new List<int>();

        /// <summary>보상을 받은 유료 트랙 레벨.</summary>
        public List<int> ClaimedPremiumLevels { get; } = new List<int>();
    }

    /// <summary>특별한 7일 출석. (<c>OJ.Shop.SpecialSevenDaysManager</c>)</summary>
    public sealed class SpecialSevenDaysSave
    {
        /// <summary>
        /// 1일차인 날. <c>yyyy-MM-dd</c>, 로컬 날짜. 빈 문자열이면 아직 안 정해졌다 —
        /// 앱을 켜는 순간 오늘로 적힌다(<c>OJ.Core.SpecialSevenDaysRules</c>).
        /// </summary>
        public string StartDate { get; set; } = string.Empty;

        /// <summary>샀는가. 사기 전에도 출석은 쌓이고, 사는 순간 쌓인 날을 전부 받을 수 있게 된다.</summary>
        public bool Purchased { get; set; }

        /// <summary>받은 일차(1~7).</summary>
        public List<int> ClaimedDays { get; } = new List<int>();

        /// <summary>로비에서 창을 저절로 띄운 마지막 날. 하루 1회 규칙(기획서 ShopPackageDesign 2.3)이 본다.</summary>
        public string LastAutoOpenDate { get; set; } = string.Empty;
    }

    /// <summary>튜토리얼 진행. (<c>OJ.Tutorial.TutorialProgressManager</c>)</summary>
    public sealed class TutorialSave
    {
        /// <summary>인게임 첫 튜토리얼(Docs/IngameTutorialSteps.md)을 끝까지 마쳤는가.</summary>
        public bool InGameCompleted { get; set; }
    }

    /// <summary>컨텐츠 해금 연출 기록. (<c>OJ.ContentUnlock.ContentUnlockManager</c>, Docs/ContentUnlock.md)</summary>
    public sealed class ContentUnlockSave
    {
        /// <summary>
        /// 이 세이브가 연출 기록을 들고 있는가. 이 기능보다 먼저 생긴 세이브는 false 다 —
        /// 그때는 이미 열린 것을 본 것으로 채운다(<c>ContentUnlockRules.ShouldBackfill</c>).
        /// </summary>
        public bool Initialized { get; set; }

        /// <summary>
        /// 첫 판(튜토리얼이 아닌 판)이 끝났는가. 이겼든 졌든 몇 웨이브든 상관없다 — "한 번 죽고 나서" 열리는 가이드
        /// (<c>ContentUnlockDefinition.requiresRunEnded</c>)가 본다.
        /// </summary>
        public bool FirstRunEnded { get; set; }

        /// <summary>옛 시작 고기(30개)를 이미 줬는가. 2026-11 재설계로 고기 축제가 튜토리얼 직후로 돌아와 더는 주지 않는다 — 세이브 호환으로만 남긴다.</summary>
        public bool StarterMeatGranted { get; set; }

        /// <summary>첫 판에서 <b>졌는가</b>(이긴 것은 세지 않는다). 시너지 가이드와 시너지 입구 잠금이 본다.</summary>
        public bool FirstDefeated { get; set; }

        /// <summary>시너지 가이드를 마친 뒤의 첫 판에서 "두 번째 소환은 노멀" 을 이미 썼는가. 한 번만 쓴다.</summary>
        public bool SynergyOpeningSummonDone { get; set; }

        /// <summary>연출(또는 가이드)을 끝까지 본 컨텐츠. <c>ContentId</c> 이름, 오름차순.</summary>
        public List<string> Announced { get; } = new List<string>();
    }

    /// <summary>
    /// 다이스 승급 저장분.
    ///
    /// <b>큐는 1칸이다.</b> 등록한 다이스·목표 단계·등록 시각·진행도가 한 벌이고,
    /// 다른 다이스로 교체하면 이 한 벌이 통째로 새로 시작한다(진행도 초기화).
    /// </summary>
    public sealed class PromotionSave
    {
        /// <summary><c>DiceType</c> 이름 → 지금까지 오른 승급 단계(1~3). 안 오른 다이스는 키가 없다.</summary>
        public SortedDictionary<string, int> Tiers { get; } = SaveState.NewIntMap();

        /// <summary>큐에 올라 있는 <c>DiceType</c> 이름. 빈 문자열이면 큐가 비었다.</summary>
        public string QueuedDice { get; set; } = string.Empty;

        /// <summary>큐의 목표 단계(1~3). 큐가 비었으면 0.</summary>
        public int QueuedTargetTier { get; set; }

        /// <summary>등록 시각(UTC ticks). 교체 24시간 잠금의 기준이다.</summary>
        public long RegisteredUtcTicks { get; set; }

        /// <summary>미션 이름(<c>PromotionMission</c>) → 등록 뒤 쌓은 진행도. 큐가 바뀌면 비운다.</summary>
        public SortedDictionary<string, int> Progress { get; } = SaveState.NewIntMap();
    }

    /// <summary>
    /// 이벤트 미니게임 저장분. 이벤트는 3일마다 도니 <b>진행도는 한 회차의 것</b>이고, 회차가 바뀌면 비운다
    /// (<see cref="OccurrenceId"/> 가 달라진 것으로 안다). 낚시 도감 기록만 회차를 넘어 남는다.
    /// </summary>
    public sealed class EventMinigameSave
    {
        /// <summary>진행도가 어느 회차(<c>EventMinigameRules.OccurrenceId</c>)의 것인가. <see cref="int.MinValue"/> 면 기록 없음.</summary>
        public int OccurrenceId { get; set; } = int.MinValue;

        /// <summary>낚시 누적 점수.</summary>
        public long FishingScore { get; set; }

        /// <summary>떡밥으로 올라 있는 행운 단계(0~4). 시한(<see cref="FishingLuckUntilUtcTicks"/>)이 지나면 0 으로 읽는다.</summary>
        public int FishingLuckStacks { get; set; }

        public long FishingLuckUntilUtcTicks { get; set; }

        /// <summary>이미 받은 낚시 마일스톤 줄 수(앞에서부터). 점수가 넘었어도 보상 판에서 "받기"를 눌러야 오른다.</summary>
        public int FishingClaimed { get; set; }

        /// <summary>마지막 줄을 넘친 점수로 이미 받은 핀볼 발 수.</summary>
        public long FishingOverflowClaimed { get; set; }

        /// <summary>어종 id(등급 × 10 + 어종 번호) → 최고 무게(g). <b>회차가 바뀌어도 지우지 않는다.</b></summary>
        public SortedDictionary<string, int> FishingRecords { get; } = SaveState.NewIntMap();

        /// <summary>
        /// 보물찾기 지금 라운드(1부터). <b>기본값이 1 이다</b> — 0 으로 두면 로드 직후 상태(1)가 파일(0)과 달라
        /// 저장 자가 검사("ReadFrom 이 무언가를 빠뜨렸다")가 오류를 낸다.
        /// </summary>
        public int TreasureRound { get; set; } = 1;

        /// <summary>지금 들어가 있는 상자(0~3). 상자 고르는 화면이면 -1(기본값).</summary>
        public int TreasureCurrentBox { get; set; } = -1;

        /// <summary>상자 번호("0"~"3") → 그 상자의 진행. <b>손대지 않은 상자는 적지 않는다</b>(새 세이브와 로드 직후가 같게).</summary>
        public SortedDictionary<string, TreasureBoxSave> TreasureBoxes { get; }
            = new SortedDictionary<string, TreasureBoxSave>(StringComparer.Ordinal);

        /// <summary>래프팅 누적 거리(m).</summary>
        public long RaftingDistance { get; set; }

        /// <summary>이미 처리한 래프팅 마일스톤 줄 수(선택 대기 줄도 포함).</summary>
        public int RaftingClaimed { get; set; }

        /// <summary>고르기를 기다리는 3택1 줄 번호. 회차가 끝나면 첫 묶음으로 자동 지급된다.</summary>
        public List<int> RaftingPending { get; } = new List<int>();

        /// <summary>첫 입장 가이드를 끝까지 본 이벤트(<c>EventKind</c> 이름, 오름차순). <b>회차가 바뀌어도 지우지 않는다</b> — 계정에 한 번.</summary>
        public List<string> Guided { get; } = new List<string>();
    }

    /// <summary>보물찾기 상자 하나의 진행. 판은 시드와 판 번호(순번·페이즈)로 다시 만들고, 판 내용은 저장하지 않는다.</summary>
    public sealed class TreasureBoxSave
    {
        /// <summary>몇 번째로 시작한 상자인가(0~3). 난이도가 이것으로 정해진다.</summary>
        public int Rank { get; set; }

        /// <summary>깬 페이즈 수(0~3).</summary>
        public int Phases { get; set; }

        /// <summary>진행 중인 판이 있는가.</summary>
        public bool HasBoard { get; set; }

        public int BoardSeed { get; set; }

        /// <summary>진행 중인 판에서 이미 판 칸 번호(y × 가로 + x). 오름차순.</summary>
        public List<int> Revealed { get; } = new List<int>();
    }

    /// <summary>시너지 저장분.</summary>
    public sealed class SynergySave
    {
        /// <summary>전투에서 시너지가 발동한 누적 횟수(통합계 효과로 일어난 것은 빼고). 행동계 개방 조건이다.</summary>
        public int TotalFires { get; set; }

        /// <summary><c>SynergyCategory</c> 이름 → 계열 저장분.</summary>
        public SortedDictionary<string, SynergyCategorySave> Categories { get; }
            = new SortedDictionary<string, SynergyCategorySave>(StringComparer.Ordinal);
    }

    /// <summary>시너지 계열 하나.</summary>
    public sealed class SynergyCategorySave
    {
        /// <summary>장착한 프리셋 번호(0~3).</summary>
        public int EquippedPreset { get; set; }

        /// <summary>Best 보정 누적 — 마지막 Best 이후 이 계열에 쓴 티켓.</summary>
        public int BestSpent { get; set; }

        /// <summary>이 계열에서 리롤한 누적 횟수. 다이스계의 것이 전투계 개방 조건이다.</summary>
        public int Rerolls { get; set; }

        /// <summary>프리셋. 위치가 곧 프리셋 번호다.</summary>
        public List<SynergyPresetSave> Presets { get; } = new List<SynergyPresetSave>();
    }

    /// <summary>시너지 프리셋 하나 — 조건 1줄 + 효과 줄.</summary>
    public sealed class SynergyPresetSave
    {
        public SynergyLineSave Condition { get; set; } = new SynergyLineSave();

        /// <summary>효과 줄. 위치가 곧 줄 번호다. 빈 줄도 빼지 않는다.</summary>
        public List<SynergyLineSave> Effects { get; } = new List<SynergyLineSave>();
    }

    /// <summary>시너지 옵션 한 줄. 옵션·대상은 enum 이름이고, 빈 줄은 빈 문자열이다.</summary>
    public sealed class SynergyLineSave
    {
        public string Option { get; set; } = string.Empty;
        public string Target { get; set; } = string.Empty;
        public int Value { get; set; }
        public bool Locked { get; set; }
    }
}

using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Pinball;
using OJ.DI;
using OJ.Hunting;
using OJ.Point;
using OJ.UI;

namespace OJ.Pinball
{
    /// <summary>
    /// 핀볼 화면. 티켓을 내고 공을 한 개씩 굴린다.
    ///
    /// <b>세션.</b> 첫 발사로 세션이 열리고, 굴러가는 공이 하나라도 있으면 계속 이어진다.
    /// 세션 중에는 <see cref="PinballManager.MaxShotsPerSession"/> 발까지 더 쏠 수 있고,
    /// 마지막 공이 착지하면 획득 팝업이 뜬다. 그 팝업을 닫아야 세션이 완전히 끝난다.
    ///
    /// <b>배율은 세션이 잠근다.</b> 세션이 열리는 순간의 배율이 끝까지 간다. 중간에 올리게
    /// 두면 낮은 배율로 간 보고 좋아 보일 때만 올리는 것이 되어, 배율에 건 조건이 무의미해진다.
    ///
    /// <b>지급은 발사 순간이다.</b> 이 판은 뽑은 칸으로 가는 궤적을 재생할 뿐이라 결과가
    /// 발사할 때 이미 정해져 있다. 재생은 순수한 연출이고, 도중에 앱이 죽거나 화면을 나가도
    /// 티켓과 경품이 갈라지지 않는다. 팝업은 그 세션에 받은 것을 모아 보여 주는 요약이다.
    /// </summary>
    public class UIPinballPage : DialogBase
    {
        [Header("핀볼 판 — 구워진 프리팹을 자식으로 넣고 연결한다")]
        [SerializeField] private PinballPlayback playback;

        [Tooltip("착지 확률표(declaredProbability)와 칸 좌표를 여기서 꺼낸다.")]
        [SerializeField] private PinballBoardView boardView;

        [Header("UI")]
        [SerializeField] private Button launchButton;

        [Tooltip("배율 버튼들. 잠긴 것은 조건이, 열린 것은 배수가 찍힌다.")]
        [SerializeField] private List<MultiplierOption> multiplierOptions = new List<MultiplierOption>();

        [Tooltip("DialogBase 의 exitBtn 이 아니라 여기에 꽂는다 — 세션 중에는 막아야 한다.")]
        [SerializeField] private Button closeButton;

        [SerializeField] private TMP_Text ticketText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text sessionText;
        [SerializeField] private TMP_Text gaugeText;

        [Header("아트 — 시안의 HUD")]
        [Tooltip("상단 재화 칩. 칩마다 종류와 글자를 꽂는다.")]
        [SerializeField] private List<CurrencyChip> currencyChips = new List<CurrencyChip>();

        [Tooltip("하트 안의 숫자. 지금 열린 배율 단계(1~)가 찍힌다.")]
        [SerializeField] private TMP_Text levelText;

        [Tooltip("다음 배율 단계까지 보유 티켓이 얼마나 찼는지. Filled 이미지.")]
        [SerializeField] private Image levelGaugeFill;

        [SerializeField] private TMP_Text levelGaugeText;

        [Tooltip("발사 버튼 아래의 초록 막대. 보유 티켓이 한 발 값을 채웠는지 보여 준다.")]
        [SerializeField] private Image ticketGaugeFill;

        [SerializeField] private TMP_Text ticketGaugeText;

        [Tooltip("특수 핀의 링·막대 장식. 비어 있으면 글자만 갱신한다.")]
        [SerializeField] private List<SpecialSkin> specialSkins = new List<SpecialSkin>();

        [Tooltip("발사 버튼이 잠겼을 때 입힐 색. 시안에 잠긴 그림이 없어 색으로 대신한다.")]
        [SerializeField] private Color launchDisabledTint = new Color(0.45f, 0.45f, 0.5f, 1f);

        [Header("보상 라운드 — 휴릭 전환")]
        [Tooltip("양면을 다 가진 부모. 이것을 Y축으로 돌려 판을 뒤집는다.")]
        [SerializeField] private RectTransform boardPivot;

        [Tooltip("핀볼 면. 판과 발사·배율 UI 가 여기 들어간다.")]
        [SerializeField] private GameObject pinballSideRoot;

        [Tooltip("보상 면. 프리팩에서 Y축 180도로 놓여 있어야 뒤집었을 때 바로 보인다.")]
        [SerializeField] private GameObject bonusSideRoot;

        [SerializeField] private UIBonusDicePanel bonusPanel;

        [Tooltip("판 오른쪽에 뜨는 「보너스게임 가능」 안내. 세션이 끝나면 가운데로 이동한다.")]
        [SerializeField] private RectTransform bonusBanner;

        [SerializeField] private TMP_Text bonusBannerText;

        [Tooltip("안내가 가운데로 가는 시간(초). 이게 끝나야 판이 돌기 시작한다.")]
        [SerializeField] private float bannerMoveDuration = 0.5f;

        [Tooltip("배율이 오를 때 출렁이는 시간(초).")]
        [SerializeField] private float bannerPunchDuration = 0.35f;

        [Tooltip("판이 돌아가는 시간(초).")]
        [SerializeField] private float flipDuration = 0.55f;

        [Header("연출")]
        [Tooltip("쏠 때 스프링이 눌렸다 튕기고 공이 나오는 자리에 불꽃이 인다. 비어 있으면 이 연출만 빠진다.")]
        [SerializeField] private PinballSpringLauncher springLauncher;

        [Tooltip("드랍 연출이 떠오르는 높이(px).")]
        [SerializeField] private float dropRise = 90f;

        [Tooltip("드랍 연출이 사라지기까지의 시간(초).")]
        [SerializeField] private float dropDuration = 1.1f;

        /// <summary>핀 위 게이지 글자색. 흰 보상 수량과 구별되어야 한 눈에 읽힌다.</summary>
        private static readonly Color GaugeColor = new Color(1f, 0.84f, 0.38f, 1f);

        /// <summary>임박했을 때의 게이지 색. 평소 노랑에서 <b>주황</b>으로 넘어간다.</summary>
        private static readonly Color GaugeNearColor = new Color(1f, 0.42f, 0.20f, 1f);

        /// <summary>이 비율을 넘으면 임박으로 본다. <c>PinballRules.IsGaugeNearComplete</c> 참고.</summary>
        private const int GaugeNearPercent = 80;

        private const float GaugeFontSize = 30f; // 2026-12-01 사용자: 다이스·열쇠 핀 카운트가 작다 — 대박 핀(임박 30)과 같게.
        private const float GaugeNearFontSize = 30f;

        // 보상 아이콘 크기. 예전에는 44~52 였는데 <b>판 위에서 무엇이 걸렸는지 안 보였다</b> —
        // 핀볼은 "저 칸에 뭐가 있나"를 보고 쏘는 게임이라 아이콘이 안 읽히면 조준이 무의미해진다.
        private const float SpecialIconSize = 100f;
        private const float SpecialRowIconSize = 44f;
        private const float SpecialRowGap = 6f;
        private const float SpecialRowMaxTextWidth = 150f;
        private const float SpecialAmountFontSize = 28f;
        private const float SlotIconSize = 104f;
        private const float SlotAmountFontSize = 35f;
        private const float DropFxIconSize = 88f;

        /// <summary>배율 버튼 하나.</summary>
        [System.Serializable]
        public sealed class MultiplierOption
        {
            [Min(1)] public int multiplier = 1;
            public Button button;

            [Tooltip("배수(x10)가 찍힌다. 비워도 된다.")]
            public TMP_Text label;

            [Tooltip("잠겼을 때 필요한 보유 티켓이 찍힌다. 비워도 된다.")]
            public TMP_Text requirementLabel;

            [Tooltip("선택 중임을 보여줄 테두리·체크 등. 비워도 된다.")]
            public GameObject selectedMark;
        }

        /// <summary>상단 재화 칩 하나. 값은 <c>PointManager</c> 가 정본이다.</summary>
        [System.Serializable]
        public sealed class CurrencyChip
        {
            public PointType pointType;
            public TMP_Text text;

            [Tooltip("칩 왼쪽의 재화 아이콘. 그림은 재화 표(PointMetadataDatabase)에서 가져온다. 비워도 된다.")]
            public Image icon;
        }

        /// <summary>센터핀 상자 둘레의 막대 하나. 게이지가 <see cref="percent"/> 를 넘으면 켜진 그림으로 바뀐다.</summary>
        [System.Serializable]
        public sealed class ChestBar
        {
            public Image image;
            public Sprite normalSprite;
            public Sprite litSprite;
            [Range(1, 100)] public int percent = 25;
        }

        /// <summary>
        /// 특수 핀 하나의 게이지 장식. 같은 태그의 핀마다 하나씩 둔다.
        /// 링 채움은 게이지 비율을, 막대는 임계 비율을 넘었는지를 보여 준다.
        /// </summary>
        [System.Serializable]
        public sealed class SpecialSkin
        {
            [Tooltip("boardView.pegs 의 인덱스.")]
            public int pegIndex;

            public int tag;
            public Image ringFill;
            public List<ChestBar> bars = new List<ChestBar>();

            [Tooltip("핀 중심에서 게이지 글자까지 화면 px(위가 +).")]
            public float gaugeLabelY = -90f;

            [Tooltip("핀 중심에서 보상 줄(아이콘+수량)까지 화면 px(위가 +).")]
            public float rewardRowY = -130f;
        }

        /// <summary>다음 세션에 쓸 배율. 세션이 열리면 <see cref="sessionMultiplier"/> 로 굳는다.</summary>
        private int selectedMultiplier = 1;

        /// <summary>진행 중인 세션의 배율. 세션이 없으면 0.</summary>
        private int sessionMultiplier;

        /// <summary>이번 세션에 쏜 공 수.</summary>
        private int sessionShots;

        /// <summary>마지막 공이 착지해 팝업을 띄웠고, 아직 닫히지 않았다.</summary>
        private bool awaitingResult;

        /// <summary>이번 세션에 받은 것 전부. 팝업에 요약으로 넘긴다.</summary>
        private readonly List<PointRewardEntry> sessionRewards = new List<PointRewardEntry>();

        private readonly List<DropFx> activeFx = new List<DropFx>();
        private readonly Stack<DropFx> fxPool = new Stack<DropFx>();

        private RectTransform slotLabelRoot;
        private RectTransform fxRoot;

        /// <summary>판의 가로세로 배율을 되돌리는 값. 판 배율이 1 이면 (1,1,1).</summary>
        private Vector3 boardCounterScale = Vector3.one;
        private bool labelsBuilt;
        private bool closing;

        /// <summary>센터핀 게이지가 방금 다 찼다. <b>공이 전부 착지한 뒤에</b> 판을 돌린다.</summary>
        private bool pendingBonusRound;

        /// <summary>지금 보상 면이 앞에 있는가.</summary>
        private bool showingBonus;

        /// <summary>회전 진행도 0~1. 음수면 돌고 있지 않다.</summary>
        private float flipT = -1f;

        /// <summary>true 면 핀볼 → 보상 방향.</summary>
        private bool flipForward;

        /// <summary>안내가 프리팹에서 놓인 자리. 가운데로 갔다가 여기로 돌아온다.</summary>
        private Vector2 bannerHome;

        /// <summary>가운데로 가는 진행도 0~1. 음수면 움직이지 않는다.</summary>
        private float bannerMoveT = -1f;

        /// <summary>출렁임 진행도 0~1. 음수면 출렁이지 않는다.</summary>
        private float bannerPunchT = -1f;

        /// <summary>
        /// 특수 핀 위에 붙인 게이지 글자. 태그 하나에 핀이 여럿일 수 있어 목록이다
        /// (<c>Assets/Pinball/README.md</c>: "같은 값을 여러 핀에 주면 한 그룹").
        /// </summary>
        private readonly Dictionary<int, List<TMP_Text>> specialGaugeLabels =
            new Dictionary<int, List<TMP_Text>>();

        private static PinballManager Manager => PinballManager.Instance;

        /// <summary>세션이 열려 있는가 — 공이 굴러가거나 결과 팝업을 기다리는 중.</summary>
        public bool SessionOpen => sessionMultiplier > 0;

        /// <summary>
        /// 핀볼 첫 가이드가 켠다. 켜져 있으면 다음 한 발은 <b>센터핀을 맞히는 궤적</b>으로 쏘고 센터핀 게이지를 한 번만 더 맞으면
        /// 차게 채워 둔다 — 첫 판에 보상 라운드(대박)까지 보여 주려는 것이다. 쏘면 꺼진다. 가이드가 끊겨도 디렉터가 끈다.
        /// </summary>
        public static bool GuideBonusNextShot;

        /// <summary>가이드가 가리키는 발사 버튼.</summary>
        public Button LaunchButton => launchButton;

        /// <summary>보상 라운드 면을 보고 있는가(판이 돌아간 뒤).</summary>
        public bool ShowingBonus => showingBonus;

        private bool BallsInPlay => playback != null && playback.IsBusy;

        // ──────────────────────────────────────────────── 수명

        protected override void OnLoad()
        {
            HideMultiplierGauge();

            // 핀볼 발수가 모자랄 때 바로 살 수 있는 "충전" 버튼(발사 버튼 오른쪽). 하루 한도는 재화 상점과 같은 키로 센다.
            OJ.Shop.CurrencyPassPopup.AttachBeside(
                launchButton, OJ.Shop.ContentPass.Pinball, FontSource(),
                new Vector2(210f, 110f));

            // 발사는 onClick 이 아니라 꾹 누르기로 받는다 — 누르는 순간 한 발, 누르고 있으면 0.2초마다 한 발.
            // onClick 을 같이 걸면 뗄 때 한 발이 더 나간다(UIHoldRepeat 참고).
            if (launchButton != null)
            {
                launchHold = launchButton.GetComponent<UIHoldRepeat>();
                if (launchHold == null)
                    launchHold = launchButton.gameObject.AddComponent<UIHoldRepeat>();
                launchHold.Interval = LaunchRepeatInterval;
                launchHold.OnFire += OnLaunchClicked;
            }

            for (int i = 0; i < multiplierOptions.Count; i++)
            {
                MultiplierOption option = multiplierOptions[i];
                if (option == null || option.button == null)
                    continue;

                // 람다가 option 을 잡는다. 루프 변수를 직접 잡으면 전부 마지막 것이 된다.
                MultiplierOption captured = option;
                captured.button.onClick.AddListener(() => OnMultiplierClicked(captured.multiplier));
            }

            if (closeButton != null)
                closeButton.onClick.AddListener(OnCloseClicked);

            if (playback != null)
            {
                playback.OnSpecialHit += HandleSpecialHit;
                playback.OnLanded += HandleLanded;
                playback.OnAllLanded += HandleAllLanded;
            }
            else
            {
                Debug.LogError("[핀볼] PinballPlayback 이 연결되지 않았다. 화면이 열려도 공이 안 나간다.");
            }

            if (bonusPanel != null)
                bonusPanel.OnRoundFinished += HandleBonusRoundFinished;

            // 가운데로 보냈다가 되돌릴 자리다. 연출 중에 읽으면 이미 움직인 값이 잡힌다.
            if (bonusBanner != null)
                bannerHome = bonusBanner.anchoredPosition;

            // 백키도 닫기 버튼과 같은 판정을 받아야 한다. 이게 없으면 세션 도중에 백키로
            // 빠져나가 연출만 사라진다.
            BackKeyOverride = OnCloseClicked;
        }

        protected override void OnUnload()
        {
            if (launchHold != null)
                launchHold.OnFire -= OnLaunchClicked;

            // 배율 버튼은 람다로 달았으므로 개별 제거가 안 된다. 이 페이지 전용 버튼이라
            // 통째로 지워도 남의 리스너를 지울 일이 없다.
            for (int i = 0; i < multiplierOptions.Count; i++)
            {
                if (multiplierOptions[i] != null && multiplierOptions[i].button != null)
                    multiplierOptions[i].button.onClick.RemoveAllListeners();
            }

            if (closeButton != null)
                closeButton.onClick.RemoveListener(OnCloseClicked);

            if (playback != null)
            {
                playback.OnSpecialHit -= HandleSpecialHit;
                playback.OnLanded -= HandleLanded;
                playback.OnAllLanded -= HandleAllLanded;
            }

            if (bonusPanel != null)
                bonusPanel.OnRoundFinished -= HandleBonusRoundFinished;
        }

        protected override void OnEnter()
        {
            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged += HandlePointChanged;

            if (Manager != null)
                Manager.OnGaugeChanged += RefreshGauge;

            boardView?.ResetPegLights();
            BuildSlotLabels();
            ClampSelectedMultiplier();
            Refresh();

            // 보상 라운드가 진행 중인 채로 앱이 죽었을 수 있다. 그때는 전환 연출 없이
            // 곧장 보상 면으로 연다 — 유저는 이미 그 판에 있었고, 판이 새로 돌아가면
            // 무엇 때문에 돌았는지 알 수 없다.
            if (BonusDiceManager.Instance != null && BonusDiceManager.Instance.InProgress)
                SnapToBonusSide();
            else
                SnapToPinballSide();
        }

        protected override void OnExit()
        {
            // 여기까지 오면 세션은 이미 닫혀 있다(OnCloseClicked 가 막는다). 그래도 안전망을
            // 둔다 — 다른 경로로 창이 닫힐 수 있고, 그때 남은 게이지 변화가 사라지면 안 된다.
            if (BallsInPlay)
            {
                closing = true;
                playback.StopAll(true);
                closing = false;
            }

            EndSession();
            ClearAllFx();
            Manager?.ClearLandingQueues();

            // 라운드 상태는 건드리지 않는다. 저장된 것이 정본이고, 다음에 들어오면 이어한다.
            if (bonusPanel != null)
                bonusPanel.ClosePanel();

            pendingBonusRound = false;
            flipT = -1f;

            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged -= HandlePointChanged;

            if (Manager != null)
                Manager.OnGaugeChanged -= RefreshGauge;
        }

        // ──────────────────────────────────────────────── 배율

        private void OnMultiplierClicked(int multiplier)
        {
            if (SessionOpen)
            {
                Debug.Log("[핀볼] 세션이 끝나야 배율을 바꿀 수 있습니다.");
                return;
            }

            PinballManager manager = Manager;
            if (manager == null || !manager.IsMultiplierUnlocked(multiplier))
            {
                int required = manager != null ? manager.RequiredTicketsFor(multiplier) : -1;
                Debug.Log("[핀볼] x" + multiplier + " 은(는) 티켓 " + required + "장부터 쓸 수 있습니다.");
                return;
            }

            selectedMultiplier = multiplier;
            Refresh();
        }

        /// <summary>
        /// 티켓이 줄어 고른 배율이 잠기면 쓸 수 있는 가장 높은 것으로 내린다.
        /// 잠긴 배율을 고른 채로 두면 발사 버튼이 이유 없이 잠긴 것처럼 보인다.
        /// </summary>
        private void ClampSelectedMultiplier()
        {
            PinballManager manager = Manager;
            if (manager == null || SessionOpen)
                return;

            if (manager.IsMultiplierUnlocked(selectedMultiplier))
                return;

            IReadOnlyList<PinballMultiplierTier> tiers = manager.MultiplierTiers;
            int best = 1;

            if (tiers != null)
            {
                for (int i = 0; i < tiers.Count; i++)
                {
                    PinballMultiplierTier tier = tiers[i];
                    if (tier == null || tier.multiplier <= best)
                        continue;

                    if (manager.IsMultiplierUnlocked(tier.multiplier))
                        best = tier.multiplier;
                }
            }

            selectedMultiplier = best;
        }

        // ──────────────────────────────────────────────── 발사

        /// <summary>발사 버튼을 꾹 누르고 있을 때 연속 발사 간격(초).</summary>
        private const float LaunchRepeatInterval = 0.2f;

        private UIHoldRepeat launchHold;

        private void OnLaunchClicked()
        {
            PinballManager manager = Manager;
            if (manager == null || playback == null)
            {
                Debug.LogError("[핀볼] 매니저나 재생기가 없어 발사하지 못한다.");
                return;
            }

            if (awaitingResult)
            {
                Debug.Log("[핀볼] 결과를 확인한 뒤에 다시 쏠 수 있습니다.");
                return;
            }

            int multiplier = SessionOpen ? sessionMultiplier : selectedMultiplier;

            if (SessionOpen && sessionShots >= manager.MaxShotsPerSession)
            {
                Debug.Log("[핀볼] 이번 세션에 쏠 수 있는 " + manager.MaxShotsPerSession +
                          "발을 다 썼습니다. 굴러가는 공이 멈추면 다시 쏠 수 있습니다.");
                return;
            }

            if (!manager.CanShoot(multiplier))
            {
                // 공용 토스트가 프로젝트에 없다(UIShopPage.Report 와 같은 사정).
                // 버튼이 이미 잠겨 있어 여기 닿는 것은 드물다.
                Debug.Log("[핀볼] 티켓이 모자랍니다.");
                Refresh();
                return;
            }

            // 첫 가이드의 한 발은 센터핀을 맞히는 궤적으로 정하고 게이지를 한 번 남기고 채워 둔다(대박 연출).
            int forcedSlot = -1;
            uint forcedSeed = 0u;
            if (GuideBonusNextShot && playback != null
                && playback.TryFindSeedHittingTag(BonusTriggerTag, out forcedSlot, out forcedSeed))
            {
                manager.PrimeGauge(BonusTriggerTag, multiplier);
            }
            else
            {
                forcedSlot = -1;
            }

            GuideBonusNextShot = false;

            // 여기서 티켓이 빠지고 칸 경품이 들어오고 저장까지 끝난다.
            IReadOnlyList<PointRewardEntry> granted =
                manager.TryShoot(DeclaredProbability(), multiplier, out int slot, forcedSlot);

            if (granted == null)
                return;

            // 새 세션의 첫 공이다. 지난 세션에서 맞아 불이 들어온 핀을 끈다 — 공이 아직 안 나갔으니 지금이 안전하다.
            if (!SessionOpen)
                boardView?.ResetPegLights();

            // 시드 풀이 비면 -1 이고 아무것도 발사되지 않는다. 지급은 이미 끝났으므로
            // 유저가 손해 보지는 않지만, 공이 안 보이는 것은 사고라 로그를 남긴다.
            int launched = forcedSlot >= 0 ? playback.PlayForSeed(slot, forcedSeed) : playback.PlayForSlot(slot);
            if (launched < 0)
                Debug.LogError("[핀볼] " + slot + "번 칸의 궤적을 재생하지 못했다. 지급은 끝났다.");
            else
                springLauncher?.Fire();

            if (!SessionOpen)
            {
                sessionMultiplier = multiplier;
                sessionShots = 0;
                sessionRewards.Clear();
            }

            sessionShots++;
            sessionRewards.AddRange(granted);
            Refresh();
        }

        private IReadOnlyList<float> DeclaredProbability()
        {
            if (boardView == null || boardView.board == null)
            {
                Debug.LogError("[핀볼] 보드가 연결되지 않아 확률표를 읽지 못한다. " +
                               "UIPinballPage 의 Board View 를 확인할 것.");
                return null;
            }

            return boardView.board.declaredProbability;
        }

        private void OnCloseClicked()
        {
            if (SessionOpen)
            {
                Debug.Log("[핀볼] 세션이 끝나야 나갈 수 있습니다.");
                return;
            }

            // 판이 도는 중에 나가면 어느 면으로 끝났는지가 어긋난다. 회전은 짧으니 기다린다.
            if (flipT >= 0f)
                return;

            Exit();
        }

        // ──────────────────────────────────────────────── 콜백

        /// <summary>
        /// 공 하나가 칸에 닿았다. <b>지급은 발사 때 이미 끝났으므로 여기서는 보여주기만 한다.</b>
        /// </summary>
        private void HandleLanded(int ballId, int slot)
        {
            PinballManager manager = Manager;
            if (manager == null)
                return;

            int multiplier = sessionMultiplier > 0 ? sessionMultiplier : 1;
            SpawnDropFx(SlotAnchored(slot), manager.ConsumeLandingRewards(slot, multiplier));
        }

        private void HandleSpecialHit(int ballId, int pegIndex, int tag, int hitsForThisBall)
        {
            PinballManager manager = Manager;
            if (manager == null)
                return;

            int multiplier = sessionMultiplier > 0 ? sessionMultiplier : 1;
            IReadOnlyList<PointRewardEntry> rewards =
                manager.ResolveSpecialHit(tag, multiplier, out int completions);

            // 센터핀은 경품표에 보상을 걸지 않는다 — 보상이 곧 보상 라운드다. 그래서
            // rewards 가 비어 있고, "방금 다 찼다"는 completions 로만 알 수 있다.
            //
            // <b>라운드를 여기서 바로 연다.</b> 화면 전환은 공이 다 착지한 뒤로 미루지만,
            // "기회가 생겼다"는 사실 자체는 지금 저장돼야 한다 — 전환을 기다리는 사이에
            // 유저가 창을 닫거나 앱이 죽으면, 게이지는 이미 0 으로 돌아갔는데 라운드는
            // 열린 적이 없는 상태가 되어 <b>한 판이 통째로 사라진다.</b>
            if (completions > 0 && tag == BonusTriggerTag)
            {
                BonusDiceManager bonus = BonusDiceManager.Instance;
                if (bonus != null)
                {
                    // 배율로 쏘면 한 세션에 게이지가 두세 번 찬다. 그때마다 라운드를 새로 여는
                    // 대신 <b>한 판의 보상 배율</b>을 올린다 — 같은 판을 세 번 하게 만들 이유가 없다.
                    for (int i = 0; i < completions; i++)
                    {
                        if (!bonus.StartRound())
                            bonus.AddRewardMultiplier();
                    }

                    pendingBonusRound = true;
                    bannerPunchT = 0f;      // 숫자가 올랐다는 것이 눈에 띄어야 한다
                    RefreshBonusBanner();
                }
            }

            if (rewards.Count == 0)
                return;     // 게이지만 올랐다. OnGaugeChanged 가 표시를 갱신한다.

            sessionRewards.AddRange(rewards);
            SpawnDropFx(PegAnchored(pegIndex), rewards);
        }

        private void HandleAllLanded()
        {
            PinballManager manager = Manager;
            if (manager != null)
                manager.FlushSave();

            if (!SessionOpen)
            {
                // 세션 없이 온 콜백(StopAll 등). 정리만 하고 끝낸다.
                Refresh();
                return;
            }

            if (sessionRewards.Count == 0)
            {
                EndSession();
                Refresh();
                TryEnterBonusRound();
                return;
            }

            List<PointRewardEntry> merged = PointRewardUtility.MergeRewards(sessionRewards);
            awaitingResult = true;
            Refresh();

            ShowResult(merged);
        }

        private void HandlePointChanged(PointType pointType, int amount)
        {
            if (pointType != PointType.PinballTicket)
            {
                RefreshChips();
                return;
            }

            ClampSelectedMultiplier();
            Refresh();
        }

        private void ShowResult(IReadOnlyList<PointRewardEntry> rewards)
        {
            if (closing)
            {
                Debug.Log("[핀볼] 화면을 닫으며 마감했다 — " +
                          PointRewardUtility.BuildRewardSummary(rewards));
                EndSession();
                return;
            }

            // 결과창·스테이지 보상·상점이 쓰는 UIRewardResultDialog 를 그대로 쓴다.
            // 핀볼만 자기 팝업을 만들면 같은 재화가 화면마다 다른 모양으로 뜬다.
            UIRewardResultDialog dialog = GameContainer.UI?.Get<UIRewardResultDialog>();
            if (dialog == null)
            {
                Debug.LogError("[핀볼] UIRewardResultDialog 를 못 열었다. 지급은 이미 끝났다 — " +
                               PointRewardUtility.BuildRewardSummary(rewards));
                EndSession();
                Refresh();
                return;
            }

            // 팝업을 닫아야 세션이 끝난다. 그래야 "결과를 보고 배율을 다시 고른다"는
            // 순서가 지켜진다.
            dialog.Open(rewards, "핀볼 보상을 획득했습니다.", HandleResultClosed);
        }

        private void HandleResultClosed()
        {
            EndSession();
            Refresh();
            TryEnterBonusRound();
        }

        private void EndSession()
        {
            sessionMultiplier = 0;
            sessionShots = 0;
            awaitingResult = false;
            sessionRewards.Clear();
            ClampSelectedMultiplier();
        }

        // ──────────────────────────────────────────────── 보상 라운드

        /// <summary>보상 라운드를 여는 센터핀의 태그. 수치표가 정본이다.</summary>
        private static int BonusTriggerTag => BonusDiceDatabaseProvider.GetDatabase().pinballTriggerTag;

        /// <summary>
        /// 센터핀 게이지가 찼다면 판을 돌려 보상 라운드로 들어간다.
        ///
        /// <b>세션이 완전히 끝난 뒤에만 부른다.</b> 공이 굴러가는 중이나 결과 팝업이 떠 있는
        /// 동안 판이 돌아가면 무엇 때문에 돌았는지 안 보이고, 핀볼 쪽 연출도 잘린다.
        /// </summary>
        private void TryEnterBonusRound()
        {
            if (!pendingBonusRound || showingBonus || flipT >= 0f || closing)
                return;

            if (bonusPanel == null)
            {
                Debug.LogError(
                    "[핀볼] 센터핀 게이지가 찼지만 UIBonusDicePanel 이 연결되지 않았다. " +
                    "보상 라운드를 열지 못한다 — 프리팹 배선을 확인할 것.");
                pendingBonusRound = false;
                return;
            }

            pendingBonusRound = false;

            // 라운드는 게이지가 찰 때 이미 열렸다. 여기서는 보여 주기만 하면 된다 —
            // 패널의 BeginRound 도 이미 진행 중이면 아무것도 하지 않는다.
            //
            // <b>판을 곧장 뒤집지 않는다.</b> 세션이 끝나자마자 판이 돌아가면 왜 도는지
            // 알 수 없다. 안내를 가운데로 보내 "이것 때문이다"를 먼저 보여 준 뒤에 뒤집는다.
            if (bonusBanner == null)
            {
                StartFlip(true);
                return;
            }

            bannerPunchT = -1f;
            bannerMoveT = 0f;
        }

        private void HandleBonusRoundFinished()
        {
            if (!showingBonus)
                return;

            StartFlip(false);
        }

        /// <summary>판을 돌리기 시작한다. <paramref name="toBonus"/> 가 true 면 핀볼 → 보상.</summary>
        private void StartFlip(bool toBonus)
        {
            flipForward = toBonus;
            flipT = 0f;

            if (toBonus)
            {
                // 판이 반쯤 돌았을 때 보상 면이 앞으로 나온다. 라운드는 다 돌고 나서 연다 —
                // 주사위가 굴러가는 것을 돌아가는 판 위에서 보여 줄 이유가 없다.
                if (playback != null && playback.IsBusy)
                    playback.StopAll();
            }
        }

        /// <summary>
        /// 회전을 한 프레임 진행한다.
        ///
        /// <b>UniTask 가 아니라 <c>Update</c> 로 한 이유.</b> 화면이 회전 도중에 닫힐 수 있고,
        /// 그때 await 가 살아 있으면 파괴된 <c>RectTransform</c> 을 만지게 된다.
        /// 이 파일은 이미 드랍 연출 때문에 <c>Update</c> 를 돌고 있어 새 비용도 없다.
        /// </summary>
        private void TickFlip()
        {
            if (flipT < 0f)
                return;

            float duration = Mathf.Max(0.05f, flipDuration);
            flipT += Time.deltaTime / duration;

            bool done = flipT >= 1f;
            float t = done ? 1f : flipT;

            ApplyFlip(t);

            if (!done)
                return;

            flipT = -1f;
            showingBonus = flipForward;

            if (flipForward)
                bonusPanel?.BeginRound();
            else
                OnFlippedBackToPinball();
        }

        private void OnFlippedBackToPinball()
        {
            bonusPanel?.ClosePanel();
            ClampSelectedMultiplier();
            Refresh();
        }

        /// <summary>
        /// 각도와 면 표시를 <paramref name="t"/>(0~1)에 맞춘다.
        ///
        /// <b>절반에서 면을 바꾼다.</b> uGUI 는 뒷면을 가리지 않아 두 면이 겹쳐 보이므로,
        /// 90도를 넘는 순간 앞에 올 쪽만 켠다. 그래야 카드가 뒤집히는 것처럼 읽힌다.
        /// </summary>
        private void ApplyFlip(float t)
        {
            float eased = t * t * (3f - 2f * t);     // smoothstep. 시작과 끝이 부드럽다
            float angle = flipForward ? Mathf.Lerp(0f, 180f, eased) : Mathf.Lerp(180f, 0f, eased);

            if (boardPivot != null)
                boardPivot.localRotation = Quaternion.Euler(0f, angle, 0f);

            SetSide(flipForward ? t >= 0.5f : t < 0.5f);
        }

        private void SnapToBonusSide()
        {
            flipT = -1f;
            showingBonus = true;
            pendingBonusRound = false;

            if (boardPivot != null)
                boardPivot.localRotation = Quaternion.Euler(0f, 180f, 0f);

            SetSide(true);
            bonusPanel?.BeginRound();
        }

        private void SnapToPinballSide()
        {
            flipT = -1f;
            showingBonus = false;

            if (boardPivot != null)
                boardPivot.localRotation = Quaternion.identity;

            SetSide(false);
        }

        /// <summary>
        /// 안내를 지금 상태에 맞춰 그린다. 라운드가 열려 있고 아직 핀볼 면일 때만 보인다.
        /// </summary>
        private void RefreshBonusBanner()
        {
            if (bonusBanner == null)
                return;

            BonusDiceManager bonus = BonusDiceManager.Instance;
            bool show = !showingBonus && bonus != null && bonus.InProgress;

            bonusBanner.gameObject.SetActive(show);
            if (!show || bonusBannerText == null)
                return;

            int multiplier = bonus.RewardMultiplier;
            bonusBannerText.text = multiplier > 1
                ? "보너스게임 가능 x" + multiplier
                : "보너스게임 가능";
        }

        /// <summary>
        /// 안내의 출렁임과 가운데 이동을 한 프레임 진행한다.
        ///
        /// <b>이동이 끝나야 판이 돈다.</b> 두 연출이 겹치면 무엇 때문에 뒤집혔는지 안 읽힌다.
        /// </summary>
        private void TickBanner()
        {
            if (bonusBanner == null)
                return;

            if (bannerPunchT >= 0f)
            {
                bannerPunchT += Time.deltaTime / Mathf.Max(0.05f, bannerPunchDuration);

                if (bannerPunchT >= 1f)
                {
                    bannerPunchT = -1f;
                    bonusBanner.localScale = Vector3.one;
                }
                else
                {
                    // 한 번 크게 부풀었다 돌아온다. 사인 한 조각이면 충분하다.
                    float punch = 1f + 0.35f * Mathf.Sin(bannerPunchT * Mathf.PI);
                    bonusBanner.localScale = new Vector3(punch, punch, 1f);
                }
            }

            if (bannerMoveT < 0f)
                return;

            bannerMoveT += Time.deltaTime / Mathf.Max(0.05f, bannerMoveDuration);

            bool done = bannerMoveT >= 1f;
            float t = done ? 1f : bannerMoveT;
            float eased = t * t * (3f - 2f * t);

            bonusBanner.anchoredPosition = Vector2.Lerp(bannerHome, Vector2.zero, eased);

            float scale = Mathf.Lerp(1f, 1.4f, eased);
            bonusBanner.localScale = new Vector3(scale, scale, 1f);

            if (!done)
                return;

            // 제자리로 돌려놓고 감춘다. 다음 라운드에서 같은 자리에서 다시 시작해야 한다.
            bannerMoveT = -1f;
            bonusBanner.anchoredPosition = bannerHome;
            bonusBanner.localScale = Vector3.one;
            bonusBanner.gameObject.SetActive(false);

            StartFlip(true);
        }

        private void SetSide(bool bonus)
        {
            if (pinballSideRoot != null)
                pinballSideRoot.SetActive(!bonus);

            if (bonusSideRoot != null)
                bonusSideRoot.SetActive(bonus);
        }

        // ──────────────────────────────────────────────── 칸 경품 표시

        /// <summary>
        /// 칸마다 경품 아이콘과 수량을 붙인다.
        ///
        /// <b>판의 자식으로 만든다.</b> <c>PinballBoardView.SlotCenter</c> 가 판 루트 기준
        /// anchored 좌표를 주므로, 같은 부모 아래에서는 그 값을 그대로 쓸 수 있다.
        ///
        /// <b>배수는 여기 곱하지 않는다.</b> 칸에 적힌 것은 기본 경품이고, 배율은 화면 위쪽에
        /// 따로 보인다. 칸 숫자까지 같이 흔들리면 무엇이 기준인지 읽기 어려워진다.
        /// </summary>
        private void BuildSlotLabels()
        {
            if (labelsBuilt)
                return;

            PinballManager manager = Manager;
            if (manager == null || boardView == null)
                return;

            // 판이 가로세로 다른 비율로 늘어나 있으면(아트 판) 글자와 아이콘이 찌그러진다.
            // 라벨 묶음(holder)에 역배율을 걸어 그 안의 단위를 화면 px 로 되돌린다.
            Vector3 boardScale = boardView.transform.localScale;
            boardCounterScale = new Vector3(
                Mathf.Abs(boardScale.x) > 0.0001f ? 1f / boardScale.x : 1f,
                Mathf.Abs(boardScale.y) > 0.0001f ? 1f / boardScale.y : 1f,
                1f);

            slotLabelRoot = NewChild("SlotRewards", boardView.transform);

            int count = manager.SlotCount;
            for (int slot = 0; slot < count; slot++)
                BuildOneSlotLabel(manager, slot);

            BuildSpecialLabels(manager);

            // 연출은 라벨 위에 떠야 한다. 마지막에 만들어 형제 순서를 뒤로 보낸다.
            fxRoot = NewChild("DropFx", boardView.transform);

            labelsBuilt = true;
        }

        /// <summary>
        /// 특수 핀 위에 그 핀의 보상과 누적 카운트를 붙인다.
        ///
        /// <b>핀마다 하나씩 붙인다.</b> 같은 태그를 여러 핀에 줄 수 있고, 그때 한 곳에만
        /// 적으면 나머지 핀은 평범한 핀처럼 보인다 — 유저가 어디를 노려야 하는지 모른다.
        /// </summary>
        private void BuildSpecialLabels(PinballManager manager)
        {
            specialGaugeLabels.Clear();
            ComputeHitChances();

            if (boardView.board == null || boardView.board.pegs == null || boardView.pegs == null)
                return;

            RectTransform root = NewChild("SpecialRewards", boardView.transform);

            Peg[] pegs = boardView.board.pegs;
            int limit = Mathf.Min(pegs.Length, boardView.pegs.Length);

            for (int i = 0; i < limit; i++)
            {
                int tag = pegs[i].specialTag;
                if (tag == 0)
                    continue;

                PinballSpecialReward rule = manager.GetSpecialReward(tag);
                if (rule == null)
                {
                    // 판에는 특수 핀인데 경품표에 없다. 게이지도 안 오르는 태그라
                    // 라벨을 붙이면 받을 수 없는 보상을 광고하는 셈이 된다.
                    continue;
                }

                BuildOneSpecialLabel(root, i, tag, rule);
            }
        }

        private void BuildOneSpecialLabel(
            RectTransform root, int pegIndex, int tag, PinballSpecialReward rule)
        {
            RectTransform holder = NewHolder("Peg_" + pegIndex + "_Tag" + tag, root);
            holder.anchoredPosition = PegAnchored(pegIndex);

            SpecialSkin skin = FindSkin(pegIndex);
            bool hasReward = rule.rewards != null && rule.rewards.Count > 0;

            if (skin != null)
            {
                // 아트 판(2026-12-01 사용자 요청): 링 안의 별·달 문양을 치우고 그 자리에 <b>보상 아이콘</b>을 크게 둔다.
                // 링 아래는 게이지, 그 아래는 "맞을 확률". 무엇을 몇 % 로 주는지는 핀을 누르면 뜨는 창이 말한다.
                HidePegGlyph(pegIndex);

                if (hasReward)
                {
                    RectTransform iconRect = NewChild("Icon", holder);
                    var image = iconRect.gameObject.AddComponent<Image>();
                    image.sprite = PointRewardUtility.GetPointIcon(rule.rewards[0].pointType);
                    RandomDiceIconCycle.Attach(image, rule.rewards.ConvertAll(r => r.pointType)); // 랜덤 카피는 후보 다이스를 0.7초마다 바꿔 보인다.
                    image.raycastTarget = false;
                    image.preserveAspect = true;
                    iconRect.sizeDelta = new Vector2(SpecialCenterIconSize, SpecialCenterIconSize) * OJ.UI.SpriteVisibleScale.Of(image.sprite); // 투명 여백이 큰 그림도 같은 크기로 보이게.
                    iconRect.anchoredPosition = Vector2.zero;
                }

                TMP_Text skinGauge = NewLabel("Gauge", holder, string.Empty, GaugeFontSize);
                skinGauge.color = GaugeColor;
                skinGauge.rectTransform.sizeDelta = new Vector2(160f, 40f);
                // 대박 핀(상자, 보상 대신 보너스 라운드)의 적중 카운트는 상자 바로 밑에 붙인다(2026-12-01 사용자 요청 —
                // 프리팹 값은 아래 아치 판 밑이라 상자와 떨어져 보였다). 맞을 확률은 판에 늘 적지 않고 누르면 뜨는 창에서만 보인다.
                float gaugeY = hasReward ? skin.gaugeLabelY : ChestGaugeNearY;
                skinGauge.rectTransform.anchoredPosition = new Vector2(0f, gaugeY);
                RegisterGaugeLabel(tag, skinGauge);

                AddTapArea(holder, new Vector2(SpecialTapSize, SpecialTapSize), Vector2.zero, () => ShowPinInfo(tag));
                return;
            }

            // 핀 반지름이 30px 안팎이라 그 위로 올려야 핀을 가리지 않는다.
            if (hasReward)
            {
                // 보상 글자가 여러 줄(랜덤 1종 핀의 확률 표기)이면 게이지와 아이콘을 안 가리게 위로 민다.
                string rewardText = BuildSpecialRewardText(rule);
                int extraLines = CountLines(rewardText);

                Sprite icon = PointRewardUtility.GetPointIcon(rule.rewards[0].pointType);
                if (icon != null)
                {
                    RectTransform iconRect = NewChild("Icon", holder);
                    var image = iconRect.gameObject.AddComponent<Image>();
                    image.sprite = icon;
                    RandomDiceIconCycle.Attach(image, rule.rewards.ConvertAll(r => r.pointType)); // 랜덤 카피는 후보 다이스를 0.7초마다 바꿔 보인다.
                    image.raycastTarget = false;
                    image.preserveAspect = true;
                    iconRect.sizeDelta = new Vector2(SpecialIconSize, SpecialIconSize) * OJ.UI.SpriteVisibleScale.Of(image.sprite); // 투명 여백이 큰 그림도 같은 크기로 보이게.
                    iconRect.anchoredPosition = new Vector2(0f, 98f + extraLines * 40f);
                }

                TMP_Text amount = NewLabel("Amount", holder, rewardText, 26f);
                amount.rectTransform.sizeDelta = new Vector2(180f, 50f + extraLines * 34f);
                amount.rectTransform.anchoredPosition = new Vector2(0f, 50f + extraLines * 22f);
            }

            // 누적 카운트. 실시간으로 차야 하므로 참조를 들고 있는다.
            TMP_Text gauge = NewLabel("Gauge", holder, string.Empty, GaugeFontSize);
            gauge.color = GaugeColor;
            gauge.rectTransform.sizeDelta = new Vector2(140f, 40f);
            gauge.rectTransform.anchoredPosition = new Vector2(0f, hasReward ? 20f : 48f);
            RegisterGaugeLabel(tag, gauge);

            AddTapArea(holder, new Vector2(SpecialTapSize, SpecialTapSize), Vector2.zero, () => ShowPinInfo(tag));
        }

        private SpecialSkin FindSkin(int pegIndex)
        {
            for (int i = 0; i < specialSkins.Count; i++)
            {
                if (specialSkins[i] != null && specialSkins[i].pegIndex == pegIndex)
                    return specialSkins[i];
            }

            return null;
        }

        private static int CountLines(string text)
        {
            int extra = 0;
            for (int c = 0; c < text.Length; c++)
            {
                if (text[c] == '\n')
                    extra++;
            }

            return extra;
        }

        private void RegisterGaugeLabel(int tag, TMP_Text gauge)
        {

            if (!specialGaugeLabels.TryGetValue(tag, out List<TMP_Text> labels))
            {
                labels = new List<TMP_Text>();
                specialGaugeLabels[tag] = labels;
            }

            labels.Add(gauge);
        }

        private static bool HasWeights(PinballSpecialReward rule)
        {
            for (int i = 0; i < rule.rewards.Count; i++)
            {
                if (rule.rewards[i].chancePercent > 0)
                    return true;
            }

            return false;
        }

        /// <summary>핀 위에 확률과 함께 적는 짧은 이름. 모르는 종류는 빈 문자열(수량으로 대신 적는다).</summary>
        private static string ShortRewardName(PointType type)
        {
            switch (type)
            {
                case PointType.RandomRareKingCopy: return "레어"; // 유저에게 보이는 등급은 일반/레어 둘뿐이다(킹은 등급이 아니다).
                case PointType.RandomBasicCopy: return "일반";
                default: return string.Empty;
            }
        }

        private static string BuildSpecialRewardText(PinballSpecialReward rule)
        {
            var builder = new StringBuilder();

            // 랜덤 1종 핀은 목록을 그대로 세로로 쌓으면 "100" 이 다섯 줄 나온다.
            // 나올 수 있는 <b>금액</b>만 추려서 한 줄로 보여 준다 — 종류는 아이콘이 말하고,
            // 여기서 유저가 알고 싶은 것은 "얼마짜리가 걸렸나"다.
            if (rule.pickOneAtRandom && HasWeights(rule))
            {
                for (int i = 0; i < rule.rewards.Count; i++)
                {
                    if (i > 0)
                        builder.Append('\n');

                    PinballReward reward = rule.rewards[i];
                    string name = ShortRewardName(reward.pointType);
                    builder.Append(name.Length > 0 ? name : reward.amount.ToString("N0"))
                           .Append(' ').Append(reward.chancePercent).Append('%');
                }

                return builder.ToString();
            }

            if (rule.pickOneAtRandom)
            {
                var shown = new List<int>();
                for (int i = 0; i < rule.rewards.Count; i++)
                {
                    int amount = rule.rewards[i].amount;
                    if (!shown.Contains(amount))
                        shown.Add(amount);
                }

                shown.Sort();
                for (int i = 0; i < shown.Count; i++)
                {
                    if (i > 0)
                        builder.Append(" / ");

                    builder.Append(shown[i].ToString("N0"));
                }

                return builder.ToString();
            }

            for (int i = 0; i < rule.rewards.Count; i++)
            {
                if (i > 0)
                    builder.Append('\n');

                builder.Append(rule.rewards[i].amount.ToString("N0"));
            }

            return builder.ToString();
        }

        private void BuildOneSlotLabel(PinballManager manager, int slot)
        {
            IReadOnlyList<PinballReward> rewards = manager.GetSlotRewards(slot);
            if (rewards == null || rewards.Count == 0)
                return;

            RectTransform holder = NewHolder("Slot_" + slot, slotLabelRoot);
            holder.anchoredPosition = SlotAnchored(slot);

            // 칸을 누르면 경품과 "이 칸에 떨어질 확률"을 창으로 보여 준다(2026-12-01 사용자 요청 — 확률은 판 위에 적지 않고 창에서만).
            int slotIndex = slot;
            AddTapArea(holder, SlotTapSize, Vector2.zero, () => ShowSlotInfo(slotIndex));

            // 경품이 둘 이상이면 한 줄에 하나씩(작은 아이콘 + 수량, 확률이 있으면 "·24%").
            // 예전엔 아이콘 하나에 숫자만 세로로 쌓아서 어느 숫자가 무엇인지 알 수 없었다.
            if (rewards.Count > 1)
            {
                BuildCompactSlotRows(holder, rewards);
                return;
            }

            Sprite icon = PointRewardUtility.GetPointIcon(rewards[0].pointType);
            if (icon != null)
            {
                RectTransform iconRect = NewChild("Icon", holder);
                var image = iconRect.gameObject.AddComponent<Image>();
                image.sprite = icon;
                RandomDiceIconCycle.Attach(image, rewards[0].pointType); // 랜덤 카피는 후보 다이스를 0.7초마다 바꿔 보인다.
                image.raycastTarget = false;
                image.preserveAspect = true;
                iconRect.sizeDelta = new Vector2(SlotIconSize, SlotIconSize) * OJ.UI.SpriteVisibleScale.Of(image.sprite); // 투명 여백이 큰 그림도 같은 크기로 보이게.
                iconRect.anchoredPosition = new Vector2(0f, 24f);
            }
            else
            {
                // 그림이 아직 없는 재화(시너지 티켓·이벤트 재화)는 아이콘 자리에 이름을 적는다 — 숫자만 있으면 무엇인지 모른다.
                TMP_Text nameLabel = NewLabel("Name", holder, IconlessName(rewards[0].pointType), 28f);
                nameLabel.rectTransform.sizeDelta = new Vector2(120f, 44f);
                nameLabel.rectTransform.anchoredPosition = new Vector2(0f, 24f);
            }

            TMP_Text amount = NewLabel("Amount", holder, BuildSlotText(rewards), SlotAmountFontSize);
            amount.rectTransform.sizeDelta = new Vector2(124f, 60f);
            amount.rectTransform.anchoredPosition = new Vector2(0f, -48f);
        }

        private const float SlotRowHeight = 50f;
        private const float SlotRowIconSize = 54f; // 2026-12-01 사용자: 보상 아이콘이 너무 작다 — 크게.

        private void BuildCompactSlotRows(RectTransform holder, IReadOnlyList<PinballReward> rewards)
        {
            int count = rewards.Count;
            float top = (count - 1) * 0.5f * SlotRowHeight;

            for (int i = 0; i < count; i++)
            {
                float y = top - i * SlotRowHeight;
                PinballReward reward = rewards[i];

                Sprite icon = PointRewardUtility.GetPointIcon(reward.pointType);
                if (icon != null)
                {
                    RectTransform iconRect = NewChild("Icon" + i, holder);
                    var image = iconRect.gameObject.AddComponent<Image>();
                    image.sprite = icon;
                    RandomDiceIconCycle.Attach(image, reward.pointType); // 랜덤 카피는 후보 다이스를 0.7초마다 바꿔 보인다.
                    image.raycastTarget = false;
                    image.preserveAspect = true;
                    iconRect.sizeDelta = new Vector2(SlotRowIconSize, SlotRowIconSize) * OJ.UI.SpriteVisibleScale.Of(image.sprite); // 투명 여백이 큰 그림도 같은 크기로 보이게.
                    iconRect.anchoredPosition = new Vector2(-36f, y);
                }
                else
                {
                    // 그림이 아직 없는 재화(시너지 티켓·이벤트 재화)는 아이콘 자리에 짧은 이름을 적는다 —
                    // 숫자만 두 줄 있으면 어느 줄이 무엇인지 알 수 없다.
                    TMP_Text nameLabel = NewLabel("Name" + i, holder, IconlessName(reward.pointType), 16f);
                    nameLabel.rectTransform.sizeDelta = new Vector2(54f, 40f);
                    nameLabel.rectTransform.anchoredPosition = new Vector2(-42f, y);
                }

                string text = reward.amount.ToString("N0");
                if (!reward.IsGuaranteed)
                    text += "(" + reward.chancePercent + "%)";

                TMP_Text amount = NewLabel("Amount" + i, holder, text, i == 0 ? 30f : 24f);
                amount.rectTransform.sizeDelta = new Vector2(92f, 40f);
                amount.rectTransform.anchoredPosition = new Vector2(24f, y);
            }
        }

        /// <summary>아이콘 대신 적는 짧은 이름. 칸이 좁아 세 글자 안쪽으로.</summary>
        private static string IconlessName(PointType pointType)
        {
            switch (pointType)
            {
                case PointType.SynergyTicket: return "시너지";
                case PointType.OpenEventCurrency:
                case PointType.EventCurrency1:
                case PointType.EventCurrency2:
                case PointType.EventCurrency3: return "이벤트";
                default: return PointRewardUtility.GetPointName(pointType);
            }
        }

        private static string BuildSlotText(IReadOnlyList<PinballReward> rewards)
        {
            var builder = new StringBuilder();
            for (int i = 0; i < rewards.Count; i++)
            {
                if (i > 0)
                    builder.Append('\n');

                builder.Append(rewards[i].amount.ToString("N0"));
            }

            return builder.ToString();
        }

        private Vector2 SlotAnchored(int slot)
        {
            return boardView != null ? boardView.SlotCenter(slot) : Vector2.zero;
        }

        private Vector2 PegAnchored(int pegIndex)
        {
            if (boardView == null || boardView.pegs == null ||
                pegIndex < 0 || pegIndex >= boardView.pegs.Length || boardView.pegs[pegIndex] == null)
            {
                return Vector2.zero;
            }

            return boardView.pegs[pegIndex].anchoredPosition;
        }

        // ──────────────────────────────────────────────── 드랍 연출

        /// <summary>경품 하나가 떠오르며 사라지는 연출. 아이콘 + 수량.</summary>
        private sealed class DropFx
        {
            public RectTransform root;
            public Image icon;
            public TMP_Text label;
            public CanvasGroup group;
            public Vector2 origin;
            public float clock;
        }

        private void SpawnDropFx(Vector2 anchored, IReadOnlyList<PointRewardEntry> rewards)
        {
            if (fxRoot == null || rewards == null)
                return;

            for (int i = 0; i < rewards.Count; i++)
            {
                DropFx fx = fxPool.Count > 0 ? fxPool.Pop() : CreateFx();

                Sprite sprite = PointRewardUtility.GetPointIcon(rewards[i].PointType);
                fx.icon.sprite = sprite;
                // 아이콘이 없으면 흰 사각형이 뜬다. 꺼서 글자만 남긴다.
                fx.icon.enabled = sprite != null;
                fx.icon.rectTransform.sizeDelta = Vector2.one * DropFxIconSize * OJ.UI.SpriteVisibleScale.Of(sprite);

                fx.label.text = "+" + rewards[i].Amount.ToString("N0");

                // 같은 자리에서 여러 개가 겹치지 않게 조금씩 벌린다.
                fx.origin = anchored + new Vector2(0f, i * 34f * boardCounterScale.y);
                fx.clock = 0f;
                fx.root.anchoredPosition = fx.origin;
                fx.group.alpha = 1f;
                fx.root.gameObject.SetActive(true);

                activeFx.Add(fx);
            }
        }

        private DropFx CreateFx()
        {
            RectTransform root = NewHolder("Fx", fxRoot);

            var fx = new DropFx
            {
                root = root,
                group = root.gameObject.AddComponent<CanvasGroup>(),
            };

            RectTransform iconRect = NewChild("Icon", root);
            fx.icon = iconRect.gameObject.AddComponent<Image>();
            fx.icon.raycastTarget = false;
            fx.icon.preserveAspect = true;
            iconRect.sizeDelta = new Vector2(DropFxIconSize, DropFxIconSize);
            iconRect.anchoredPosition = new Vector2(-46f, 0f);

            fx.label = NewLabel("Amount", root, string.Empty, 34f);
            fx.label.rectTransform.sizeDelta = new Vector2(200f, 50f);
            fx.label.rectTransform.anchoredPosition = new Vector2(42f, 0f);

            fx.group.blocksRaycasts = false;
            fx.group.interactable = false;
            return fx;
        }

        private void Update()
        {
            TickFlip();
            TickBanner();

            if (activeFx.Count == 0)
                return;

            float duration = Mathf.Max(0.05f, dropDuration);

            // 뒤에서부터 도는 이유는 다 끝난 것을 목록에서 빼기 때문이다.
            for (int i = activeFx.Count - 1; i >= 0; i--)
            {
                DropFx fx = activeFx[i];
                fx.clock += Time.deltaTime;

                float t = Mathf.Clamp01(fx.clock / duration);
                fx.root.anchoredPosition = fx.origin + new Vector2(0f, dropRise * t * boardCounterScale.y);

                // 처음 20% 는 또렷하게 두고 그 뒤로 사라진다. 바로 흐려지면 뭘 받았는지 못 읽는다.
                fx.group.alpha = t < 0.2f ? 1f : 1f - Mathf.InverseLerp(0.2f, 1f, t);

                if (t < 1f)
                    continue;

                activeFx.RemoveAt(i);
                Release(fx);
            }
        }

        private void ClearAllFx()
        {
            for (int i = 0; i < activeFx.Count; i++)
                Release(activeFx[i]);

            activeFx.Clear();
        }

        private void Release(DropFx fx)
        {
            if (fx.root != null)
                fx.root.gameObject.SetActive(false);

            fxPool.Push(fx);
        }

        // ──────────────────────────────────────────────── 갱신

        private void Refresh()
        {
            PinballManager manager = Manager;
            int multiplier = SessionOpen ? sessionMultiplier : selectedMultiplier;

            if (ticketText != null)
                ticketText.text = manager != null ? manager.TicketCount.ToString("N0") : "0";

            if (costText != null)
                costText.text = manager != null ? manager.ShotCost(multiplier).ToString("N0") : "1";

            if (sessionText != null)
            {
                int max = manager != null ? manager.MaxShotsPerSession : 0;
                sessionText.text = SessionOpen ? sessionShots + " / " + max : string.Empty;
            }

            RefreshLaunchButton(manager, multiplier);
            RefreshMultiplierButtons(manager, multiplier);
            RefreshChips();
            RefreshLevelGauge(manager);
            RefreshTicketGauge(manager, multiplier);

            // 세션 중에는 나갈 수 없다. 지급은 이미 끝났지만 연출은 끝까지 보여준다.
            if (closeButton != null)
                closeButton.interactable = !SessionOpen;

            RefreshGauge();

            RefreshBonusBanner();
        }

        private void RefreshLaunchButton(PinballManager manager, int multiplier)
        {
            if (launchButton == null)
                return;

            bool sessionFull = SessionOpen && manager != null && sessionShots >= manager.MaxShotsPerSession;

            // 굴러가는 공이 있어도 잠그지 않는다 — 세션을 이어 가는 것이 이 컨텐츠의 재미다.
            // 잠기는 것은 셋뿐: 결과 대기 중, 세션 발사 수를 다 씀, 티켓 부족.
            bool canShoot = manager != null && !awaitingResult && !sessionFull && manager.CanShoot(multiplier);
            launchButton.interactable = canShoot;

            // 시안에 잠긴 버튼 그림이 없다. SpriteSwap 은 비활성 그림이 비면 평소 그림을 그대로 보여 주므로 색으로 구별한다.
            if (launchButton.targetGraphic != null)
                launchButton.targetGraphic.color = canShoot ? Color.white : launchDisabledTint;
        }

        private void RefreshChips()
        {
            PointManager points = PointManager.Instance;
            if (points == null)
                return;

            for (int i = 0; i < currencyChips.Count; i++)
            {
                CurrencyChip chip = currencyChips[i];
                if (chip == null)
                    continue;

                if (chip.text != null)
                    chip.text.text = points.Get(chip.pointType).ToString("N0");

                if (chip.icon != null && chip.icon.sprite == null)
                    chip.icon.sprite = PointRewardUtility.GetPointIcon(chip.pointType);
            }
        }

        /// <summary>
        /// 상단 배율 해금 게이지(하트 숫자·막대·"MAX"·티켓 공)를 끈다(2026-12-01 사용자: "의미 없어 보인다, 꺼").
        /// 배율 해금 자체는 그대로다 — 아래 x1~x100 버튼이 열림/잠김을 보여 준다. 프리팹을 다시 굽지 않으려고 이름으로 찾아 끈다.
        /// </summary>
        private void HideMultiplierGauge()
        {
            Transform side = levelText != null ? levelText.transform.parent : null;
            if (side == null)
                return;

            foreach (string name in new[] { "LevelGaugeBg", "LevelGaugeFill", "LevelGaugeText", "LevelHeart", "LevelText", "LevelOrb" })
            {
                Transform t = side.Find(name);
                if (t != null)
                    t.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 열린 배율 단계(하트 숫자)와, 다음 단계까지 보유 티켓이 얼마나 찼는지(막대).
        /// 배율은 티켓을 쓰는 게 아니라 <b>들고 있는 양</b>으로 열리므로 이 막대가 곧 "다음 배율까지"다.
        /// </summary>
        private void RefreshLevelGauge(PinballManager manager)
        {
            if (levelText == null && levelGaugeFill == null && levelGaugeText == null)
                return;

            int level = 1;
            int nextRequired = 0;
            int tickets = manager != null ? manager.TicketCount : 0;

            IReadOnlyList<PinballMultiplierTier> tiers = manager != null ? manager.MultiplierTiers : null;
            if (tiers != null)
            {
                level = 0;
                for (int i = 0; i < tiers.Count; i++)
                {
                    PinballMultiplierTier tier = tiers[i];
                    if (tier == null)
                        continue;

                    if (manager.IsMultiplierUnlocked(tier.multiplier))
                        level++;
                    else if (nextRequired <= 0)
                        nextRequired = manager.RequiredTicketsFor(tier.multiplier);
                }

                level = Mathf.Max(1, level);
            }

            if (levelText != null)
                levelText.text = level.ToString();

            if (levelGaugeFill != null)
                levelGaugeFill.fillAmount = nextRequired > 0 ? Mathf.Clamp01(tickets / (float)nextRequired) : 1f;

            if (levelGaugeText != null)
            {
                levelGaugeText.text = nextRequired > 0
                    ? tickets.ToString("N0") + "/" + nextRequired.ToString("N0")
                    : "MAX";
            }
        }

        /// <summary>발사 버튼 아래 막대. 보유 티켓이 이번 한 발 값을 채웠으면 가득 찬다.</summary>
        private void RefreshTicketGauge(PinballManager manager, int multiplier)
        {
            int tickets = manager != null ? manager.TicketCount : 0;
            int cost = manager != null ? Mathf.Max(1, manager.ShotCost(multiplier)) : 1;

            if (ticketGaugeFill != null)
                ticketGaugeFill.fillAmount = Mathf.Clamp01(tickets / (float)cost);

            if (ticketGaugeText != null)
                ticketGaugeText.text = tickets.ToString("N0") + "/" + cost.ToString("N0");
        }

        private void RefreshMultiplierButtons(PinballManager manager, int activeMultiplier)
        {
            for (int i = 0; i < multiplierOptions.Count; i++)
            {
                MultiplierOption option = multiplierOptions[i];
                if (option == null)
                    continue;

                bool unlocked = manager != null && manager.IsMultiplierUnlocked(option.multiplier);

                // 세션 중에는 전부 잠긴다. 배율은 세션이 끝나야 바꿀 수 있다.
                if (option.button != null)
                    option.button.interactable = unlocked && !SessionOpen;

                if (option.label != null)
                    option.label.text = "x" + option.multiplier;

                if (option.requirementLabel != null)
                {
                    int required = manager != null ? manager.RequiredTicketsFor(option.multiplier) : -1;
                    // 열린 배율에 조건을 계속 띄우면 무엇이 잠긴 것인지 구별이 안 된다.
                    option.requirementLabel.text = unlocked || required <= 0
                        ? string.Empty
                        : required.ToString("N0") + "장";
                }

                if (option.selectedMark != null)
                    option.selectedMark.SetActive(option.multiplier == activeMultiplier);
            }
        }

        private void RefreshGauge()
        {
            PinballManager manager = Manager;

            RefreshGaugeSummary(manager);
            RefreshGaugeOnPegs(manager);
        }

        /// <summary>화면 위쪽의 한 줄 요약.</summary>
        private void RefreshGaugeSummary(PinballManager manager)
        {
            if (gaugeText == null)
                return;

            if (manager == null)
            {
                gaugeText.text = string.Empty;
                return;
            }

            IReadOnlyList<PinballSpecialReward> rules = manager.SpecialRewards;
            if (rules == null || rules.Count == 0)
            {
                gaugeText.text = string.Empty;
                return;
            }

            var builder = new StringBuilder();
            for (int i = 0; i < rules.Count; i++)
            {
                PinballSpecialReward rule = rules[i];
                if (rule == null)
                    continue;

                if (builder.Length > 0)
                    builder.Append("   ");

                string label = string.IsNullOrWhiteSpace(rule.label)
                    ? "특수 핀 " + rule.tag
                    : rule.label;

                builder.Append(label).Append(' ')
                       .Append(manager.GetGauge(rule.tag)).Append(" / ").Append(rule.requiredHits);
            }

            gaugeText.text = builder.ToString();
        }

        /// <summary>핀 위에 붙은 누적 카운트.</summary>
        private void RefreshGaugeOnPegs(PinballManager manager)
        {
            RefreshSkins(manager);

            if (manager == null || specialGaugeLabels.Count == 0)
                return;

            foreach (KeyValuePair<int, List<TMP_Text>> pair in specialGaugeLabels)
            {
                PinballSpecialReward rule = manager.GetSpecialReward(pair.Key);
                if (rule == null)
                    continue;

                int gauge = manager.GetGauge(pair.Key);
                string text = gauge + " / " + rule.requiredHits;

                // 임박하면 색·굵기·크기가 같이 바뀐다. Base 핀볼의 최상위 기대는 재화가
                // 아니라 이 게이지가 여는 보상 라운드라(정책 1.55), 숫자만으로는 그 임박이
                // 읽히지 않는다. 셋을 같이 바꾸는 것은 색만으로는 작은 글자에서 잘 안 보여서다.
                bool near = PinballRules.IsGaugeNearComplete(gauge, rule.requiredHits, GaugeNearPercent);

                List<TMP_Text> labels = pair.Value;
                for (int i = 0; i < labels.Count; i++)
                {
                    if (labels[i] == null)
                        continue;

                    labels[i].text = text;
                    labels[i].color = near ? GaugeNearColor : GaugeColor;
                    labels[i].fontStyle = near ? FontStyles.Bold : FontStyles.Normal;
                    labels[i].fontSize = near ? GaugeNearFontSize : GaugeFontSize;
                }
            }
        }

        /// <summary>링 채움과 상자 막대를 게이지 비율에 맞춘다.</summary>
        private void RefreshSkins(PinballManager manager)
        {
            for (int i = 0; i < specialSkins.Count; i++)
            {
                SpecialSkin skin = specialSkins[i];
                if (skin == null)
                    continue;

                PinballSpecialReward rule = manager != null ? manager.GetSpecialReward(skin.tag) : null;
                float ratio = 0f;
                if (rule != null && rule.requiredHits > 0)
                    ratio = Mathf.Clamp01(manager.GetGauge(skin.tag) / (float)rule.requiredHits);

                if (skin.ringFill != null)
                    skin.ringFill.fillAmount = ratio;

                int percent = Mathf.RoundToInt(ratio * 100f);
                for (int b = 0; b < skin.bars.Count; b++)
                {
                    ChestBar bar = skin.bars[b];
                    if (bar == null || bar.image == null)
                        continue;

                    bool lit = percent >= bar.percent && bar.litSprite != null;
                    bar.image.sprite = lit ? bar.litSprite : bar.normalSprite;
                }
            }
        }

        // ──────────────────────────────────────────────── 적중 확률 · 보상 안내 (2026-12-01)

        private const float SpecialCenterIconSize = 128f; // 링(140)을 거의 채운다.
        private const float SpecialTapSize = 170f;
        /// <summary>상자 핀 중심에서 적중 카운트까지(화면 px). 상자 그림 바로 아래.</summary>
        private const float ChestGaugeNearY = -62f;
        private static readonly Vector2 SlotTapSize = new Vector2(124f, 170f);

        /// <summary>태그별 "공 한 발이 그 핀을 한 번이라도 맞힐 확률". 궤적 표에서 계산한다(<see cref="PinballRules.AnyHitChance"/>).</summary>
        private readonly Dictionary<int, float> hitChanceByTag = new Dictionary<int, float>();

        private void ComputeHitChances()
        {
            hitChanceByTag.Clear();

            SeedTable table = playback != null ? playback.Table : null;
            PinballBoard board = boardView != null ? boardView.board : null;
            if (table == null || board == null || table.pools == null)
                return;

            var masks = new List<int[]>(table.pools.Length);
            for (int i = 0; i < table.pools.Length; i++)
                masks.Add(table.pools[i] != null ? table.pools[i].hitMask : null);

            // 비트 번호 = 판에 쓰인 특수 태그를 오름차순으로 늘어놓은 순번(PinballBoard.SpecialTags).
            List<int> tags = board.SpecialTags();
            for (int bit = 0; bit < tags.Count; bit++)
                hitChanceByTag[tags[bit]] = PinballRules.AnyHitChance(board.declaredProbability, masks, bit);
        }

        private float HitChance(int tag)
        {
            return hitChanceByTag.TryGetValue(tag, out float chance) ? chance : 0f;
        }

        private float SlotHitChance(int slot)
        {
            return PinballRules.SlotChance(DeclaredProbability(), slot);
        }

        private static string FormatPercent(float chance01)
        {
            float percent = chance01 * 100f;
            return percent > 0f && percent < 1f
                ? percent.ToString("0.0") + "%"
                : Mathf.RoundToInt(percent) + "%";
        }

        /// <summary>아트 판 링 안의 별·달 문양(프리팹의 "Icon")을 끈다. 그 자리에 보상 아이콘이 앉는다.</summary>
        private void HidePegGlyph(int pegIndex)
        {
            if (boardView == null || boardView.pegs == null || pegIndex < 0 || pegIndex >= boardView.pegs.Length)
                return;

            RectTransform peg = boardView.pegs[pegIndex];
            Transform glyph = peg != null ? peg.Find("Icon") : null;
            if (glyph != null)
                glyph.gameObject.SetActive(false);
        }

        /// <summary>눌러서 안내 창을 여는 투명한 자리. 그림을 가리지 않고 클릭만 받는다.</summary>
        private static void AddTapArea(RectTransform holder, Vector2 size, Vector2 position, System.Action onTap)
        {
            RectTransform area = NewChild("Tap", holder);
            area.sizeDelta = size;
            area.anchoredPosition = position;
            var image = area.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            var button = area.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => onTap());
        }

        private void ShowPinInfo(int tag)
        {
            PinballManager manager = Manager;
            PinballSpecialReward rule = manager != null ? manager.GetSpecialReward(tag) : null;
            if (rule == null)
                return;

            string header = "공 1발이 이 핀에 맞을 확률 <color=#FFE27A>" + FormatPercent(HitChance(tag)) + "</color>\n"
                + rule.requiredHits.ToString("N0") + "번 맞히면 보상  (지금 " + manager.GetGauge(tag).ToString("N0")
                + " / " + rule.requiredHits.ToString("N0") + ")";

            var rows = new List<UIPinballInfoPopup.Row>();
            if (rule.rewards == null || rule.rewards.Count == 0)
                header += "\n<color=#7FE3FF>가득 차면 보너스 라운드가 열려요</color>";
            else
                AddRewardRows(rows, rule.rewards, rule.pickOneAtRandom && rule.rewards.Count > 1);

            OpenInfo(string.IsNullOrEmpty(rule.label) ? "보상 핀" : rule.label, header, rows);
        }

        private void ShowSlotInfo(int slot)
        {
            PinballManager manager = Manager;
            IReadOnlyList<PinballReward> rewards = manager != null ? manager.GetSlotRewards(slot) : null;
            if (rewards == null || rewards.Count == 0)
                return;

            var rows = new List<UIPinballInfoPopup.Row>();
            AddRewardRows(rows, rewards, false);
            OpenInfo((slot + 1) + "번 칸",
                "공이 이 칸에 떨어질 확률 <color=#FFE27A>" + FormatPercent(SlotHitChance(slot)) + "</color>", rows);
        }

        /// <summary>
        /// 보상 줄. 가중치 줄(<paramref name="weights"/>)은 "그중 하나가 나올 확률", 아니면 확률이 있는 줄만 "n%" (없으면 확정).
        /// </summary>
        private static void AddRewardRows(List<UIPinballInfoPopup.Row> rows, IReadOnlyList<PinballReward> rewards, bool weights)
        {
            int totalWeight = 0;
            if (weights)
            {
                for (int i = 0; i < rewards.Count; i++)
                    totalWeight += Mathf.Max(0, rewards[i].chancePercent);
            }

            for (int i = 0; i < rewards.Count && rows.Count < UIPinballInfoPopup.MaxRows; i++)
            {
                PinballReward reward = rewards[i];
                string value = weights && totalWeight > 0
                    ? Mathf.RoundToInt(100f * reward.chancePercent / totalWeight) + "%"
                    : reward.IsGuaranteed ? "확정" : reward.chancePercent + "%";

                rows.Add(new UIPinballInfoPopup.Row(new[] { reward.pointType },
                    PointRewardUtility.GetPointName(reward.pointType) + "  x" + reward.amount.ToString("N0"), value));
            }
        }

        private static void OpenInfo(string title, string header, IReadOnlyList<UIPinballInfoPopup.Row> rows)
        {
            UIPinballInfoPopup popup = GameContainer.UI?.Get<UIPinballInfoPopup>();
            if (popup != null)
                popup.Open(title, header, rows);
        }

        // ──────────────────────────────────────────────── 조립 헬퍼

        /// <summary>판 배율을 되돌린 묶음. 자식의 좌표·크기는 화면 px 로 쓴다.</summary>
        private RectTransform NewHolder(string name, Transform parent)
        {
            RectTransform rect = NewChild(name, parent);
            rect.localScale = boardCounterScale;
            return rect;
        }

        private static RectTransform NewChild(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);

            // 판의 자식들과 같은 규약이어야 SlotCenter 좌표가 그대로 맞는다.
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        /// <summary>
        /// 글자를 만든다. 폰트는 <see cref="gaugeText"/> 에서 빌려 온다 —
        /// 화면이 이미 쓰고 있는 폰트라 한글이 반드시 나오고, 새 참조를 늘리지 않아도 된다.
        /// </summary>
        private TMP_Text NewLabel(string name, Transform parent, string text, float size)
        {
            RectTransform rect = NewChild(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();

            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.color = Color.white;

            TMP_FontAsset font = FontSource();
            if (font != null)
                label.font = font;

            return label;
        }

        /// <summary>이 화면이 이미 쓰는 글자 하나에서 폰트를 빌린다. 아트 판은 요약 글자(gaugeText)를 두지 않는다.</summary>
        private TMP_FontAsset FontSource()
        {
            TMP_Text[] candidates = { gaugeText, levelGaugeText, ticketGaugeText, ticketText, levelText, costText };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i] != null && candidates[i].font != null)
                    return candidates[i].font;
            }

            return null;
        }
    }
}

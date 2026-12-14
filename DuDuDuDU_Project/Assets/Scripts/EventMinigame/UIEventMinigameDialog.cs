using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.DI;
using OJ.Hunting;
using Cysharp.Threading.Tasks;
using OJ.Point;
using OJ.Tutorial;
using OJ.UI;

namespace OJ.EventMinigame
{
    /// <summary>
    /// 이벤트 화면 셋의 공통 몸통. 제목·남은 시간·보유 재화·한 줄 상태·마일스톤 목록과, 열고 닫을 때의 구독을 든다.
    /// 게임별 영역(게이지, 판, 룰렛)은 하위 클래스가 <see cref="RefreshPlay"/> 와 <see cref="RefreshList"/> 에서 그린다.
    ///
    /// <b>이벤트가 닫히면(회차가 넘어가면) 화면이 열린 채로 남을 수 있다.</b> 그때 플레이 버튼을 막는 것은 하위 클래스의
    /// <see cref="IsOpenNow"/> 확인이고, 매니저가 한 번 더 막는다 — 화면이 빠뜨려도 재화는 나가지 않는다.
    /// </summary>
    public abstract class UIEventMinigameDialog : DialogBase
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text currencyText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private GameObject listRoot;
        [SerializeField] private RectTransform listContent;
        [SerializeField] private UIEventMilestoneRow rowTemplate;
        [SerializeField] private Button rewardButton;
        [SerializeField] private Button sheetCloseButton;

        /// <summary>킷 버튼 그림 넷(주 행동 / 보조 / 선택됨 / 대박). 굽을 때 채워서 런타임에 그림만 바꿔 끼운다.</summary>
        [SerializeField] private Sprite spritePrimary;
        [SerializeField] private Sprite spriteSecondary;
        [SerializeField] private Sprite spritePositive;
        [SerializeField] private Sprite spriteDanger;

        private readonly List<UIEventMilestoneRow> rows = new List<UIEventMilestoneRow>();
        private GameObject rewardDot;
        private float nextHeaderRefresh;
        private int sheetFocusOverride = -1;

        /// <summary>이 화면이 맡은 이벤트.</summary>
        protected abstract EventKind Kind { get; }

        protected static DateTime UtcNow
        {
            get { return EventMinigameClock.UtcNow; }
        }

        protected EventMinigameManager Manager
        {
            get { return EventMinigameManager.Instance; }
        }

        /// <summary>지금 이 이벤트가 열려 있는가.</summary>
        protected bool IsOpenNow
        {
            get { return Manager != null && Manager.IsOpen(Kind, UtcNow); }
        }

        protected PointType CurrencyType
        {
            get { return EventMinigameRules.CurrencyOf(Kind); }
        }

        protected int HeldCurrency
        {
            get { return PointManager.Instance != null ? PointManager.Instance.Get(CurrencyType) : 0; }
        }

        protected TMP_Text StatusText
        {
            get { return statusText; }
        }

        // 굽기 전용 접근자(UIEventMinigameFactory).
        internal TMP_Text TitleText { get { return titleText; } }
        internal TMP_Text TimerText { get { return timerText; } }
        internal TMP_Text CurrencyText { get { return currencyText; } }
        internal TMP_Text StatusTextInternal { get { return statusText; } }
        internal void SetTitle(TMP_Text value) { titleText = value; }
        internal void SetTimer(TMP_Text value) { timerText = value; }
        internal void SetCurrency(TMP_Text value) { currencyText = value; }
        internal void SetStatus(TMP_Text value) { statusText = value; }

        internal void SetRewardButton(Button value) { rewardButton = value; }
        internal void SetSheetClose(Button value) { sheetCloseButton = value; }

        internal void SetButtonSprites(Sprite primary, Sprite secondary, Sprite positive, Sprite danger)
        {
            spritePrimary = primary;
            spriteSecondary = secondary;
            spritePositive = positive;
            spriteDanger = danger;
        }

        /// <summary>킷 버튼 그림. 버튼 상태(선택·활성)가 바뀔 때 <c>Image.sprite</c> 에 끼운다.</summary>
        protected Sprite ButtonSprite(EventButtonKind kind)
        {
            switch (kind)
            {
                case EventButtonKind.Secondary: return spriteSecondary;
                case EventButtonKind.Positive: return spritePositive;
                case EventButtonKind.Danger: return spriteDanger;
                default: return spritePrimary;
            }
        }

        internal void SetList(GameObject root, RectTransform content, UIEventMilestoneRow template)
        {
            listRoot = root;
            listContent = content;
            rowTemplate = template;
        }

        protected override void OnLoad()
        {
            UseBackBtn = true;

            if (rowTemplate != null)
                rowTemplate.gameObject.SetActive(false);

            if (rewardButton != null)
                rewardButton.onClick.AddListener(OpenRewardSheet);

            if (sheetCloseButton != null)
                sheetCloseButton.onClick.AddListener(CloseRewardSheet);

            if (listRoot != null)
                listRoot.SetActive(false);

            OnLoadPlay();
        }

        /// <summary>보상 목록 판을 연다. 열 때 목록을 다시 그리고 <see cref="SheetFocusRow"/> 줄이 위에 오게 스크롤한다.</summary>
        protected void OpenRewardSheet()
        {
            if (listRoot == null)
                return;

            listRoot.SetActive(true);
            RefreshList();

            int row = sheetFocusOverride >= 0 ? sheetFocusOverride : SheetFocusRow();
            sheetFocusOverride = -1;
            ScrollListTo(row);
        }

        protected void CloseRewardSheet()
        {
            if (listRoot != null)
                listRoot.SetActive(false);
        }

        /// <summary>다음에 보상 판을 열 때 위로 올릴 줄(예: 고르지 않은 3택1 상자). 한 번만 쓰인다.</summary>
        protected void FocusSheetOn(int row)
        {
            sheetFocusOverride = row;
        }

        /// <summary>보상 판을 열 때 위에 보일 줄. 기본은 맨 위.</summary>
        protected virtual int SheetFocusRow()
        {
            return 0;
        }

        /// <summary>하위 클래스가 버튼 연결 같은 한 번짜리 준비를 한다.</summary>
        protected virtual void OnLoadPlay()
        {
        }

        protected override void OnEnter()
        {
            EventMinigameManager manager = Manager;
            if (manager != null)
            {
                manager.Tick(UtcNow);
                manager.OnChanged += RefreshAll;
            }

            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged += OnPointChanged;

            nextHeaderRefresh = 0f;
            CloseRewardSheet();
            RefreshAll();
            OnOpened();

            if (!guideRunning && IsOpenNow && manager != null && !manager.IsGuided(Kind))
                FirstEntryGuideAsync().Forget();
        }

        // ── 첫 입장 가이드(이벤트마다 계정에 한 번) ─────────────────────────

        /// <summary>가이드가 가리키는 주 행동(낚시 던지기·보물 칸·래프팅 돌리기).</summary>
        protected abstract RectTransform GuideActionTarget { get; }

        /// <summary>주 행동을 가리키며 하는 말.</summary>
        protected abstract string GuideActionTalk { get; }

        /// <summary>주 행동 한 번에 드는 재화. 모자라면 가이드가 그만큼 얹어 둔다.</summary>
        protected abstract int GuideActionCost { get; }

        /// <summary>주 행동의 연출이 아직 도는가(낚시 릴 감기·룰렛·곡괭이). 끝나야 보상 목록으로 넘어간다.</summary>
        protected virtual bool GuideBusy => false;

        private bool guideRunning;

        /// <summary>
        /// 이벤트에 처음 들어왔을 때(2026-11 해금 재설계): 재화를 써서 주 행동을 한 번 하게 하고 → 보상 목록을 눌러 보게 한다.
        /// 끝까지 보면 <see cref="EventMinigameManager.MarkGuided"/>. 도중에 화면을 닫으면 다음 입장에 처음부터 다시 나온다.
        /// </summary>
        private async UniTaskVoid FirstEntryGuideAsync()
        {
            guideRunning = true;
            UITutorialOverlay overlay = null;
            var token = this.GetCancellationTokenOnDestroy();
            try
            {
                // 첫 그리기와 레이아웃이 자리를 잡은 뒤에 잰다.
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                await UniTask.Yield(PlayerLoopTiming.Update, token);

                overlay = GameContainer.UI?.Get<UITutorialOverlay>();
                RectTransform action = GuideActionTarget;
                if (overlay == null || action == null || rewardButton == null || !_isEnter)
                    return;

                // 재화가 없으면 해 볼 수가 없다. 한 번치가 모자라면 얹어 둔다.
                int lack = GuideActionCost - HeldCurrency;
                if (lack > 0)
                    PointManager.Instance?.Add(CurrencyType, lack);

                overlay.Enter();

                // 1) 재화를 써서 주 행동을 한 번 — 재화가 줄면 한 것이다. 연출(낚시 릴 감기 등)은 막지 않고 끝까지 하게 둔다.
                int before = HeldCurrency;
                overlay.SetDim(action);
                overlay.SetFinger(action);
                overlay.SetTalk(GuideActionTalk);
                await UniTask.WaitUntil(() => HeldCurrency < before || !_isEnter, PlayerLoopTiming.Update, token);
                if (!_isEnter)
                    return;

                overlay.SetFinger(null);
                overlay.SetTalk(null);
                overlay.ClearDim();
                await UniTask.WaitUntil(() => !GuideBusy || !_isEnter, PlayerLoopTiming.Update, token);
                float settle = Time.unscaledTime + 0.6f;
                await UniTask.WaitUntil(() => Time.unscaledTime >= settle || !_isEnter, PlayerLoopTiming.Update, token);
                if (!_isEnter)
                    return;

                // 2) 보상 목록을 눌러 보게 한다.
                var rewardRect = rewardButton.transform as RectTransform;
                overlay.SetDim(rewardRect);
                overlay.SetFinger(rewardRect);
                overlay.SetTalk("모으면 받는 보상은\n여기서 볼 수 있어요. 눌러 보세요!");
                await UniTask.WaitUntil(() => (listRoot != null && listRoot.activeSelf) || !_isEnter, PlayerLoopTiming.Update, token);
                if (!_isEnter)
                    return;

                overlay.SetFinger(null);
                overlay.SetDim();
                overlay.SetTalk("많이 모을수록 보상이 커져요.\n이벤트가 끝나기 전에 받아 가요!", tapToContinue: true, UITutorialOverlay.TalkPlacement.Top);
                await UniTask.WaitUntil(overlay.ConsumeTap, PlayerLoopTiming.Update, token);

                Manager?.MarkGuided(Kind);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                guideRunning = false;
                if (overlay != null)
                {
                    overlay.ClearAll();
                    overlay.Exit();
                }
            }
        }

        protected override void OnExit()
        {
            if (Manager != null)
                Manager.OnChanged -= RefreshAll;

            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged -= OnPointChanged;
        }

        /// <summary>열린 직후 한 번(첫 그리기 뒤).</summary>
        protected virtual void OnOpened()
        {
        }

        private void OnPointChanged(PointType type, int value)
        {
            if (type == CurrencyType)
                RefreshHeader();
        }

        protected virtual void Update()
        {
            if (!_isEnter)
                return;

            if (Time.unscaledTime >= nextHeaderRefresh)
            {
                nextHeaderRefresh = Time.unscaledTime + 1f;
                RefreshHeader();
            }

            OnFrame();
        }

        /// <summary>열려 있는 동안 매 프레임(게이지 표식 같은 연출).</summary>
        protected virtual void OnFrame()
        {
        }

        protected void RefreshAll()
        {
            if (!_isEnter)
                return;

            RefreshHeader();
            RefreshPlay();
            RefreshList();
        }

        protected void RefreshHeader()
        {
            if (titleText != null)
                titleText.text = TitleLabel;

            DateTime now = UtcNow;
            if (timerText != null)
            {
                timerText.text = IsOpenNow
                    ? "종료까지 " + EventMinigameText.Remaining(EventMinigameRules.OccurrenceEndUtc(now) - now)
                    : "이벤트가 끝났어요";
            }

            if (currencyText != null)
                currencyText.text = CurrencyLabel;
        }

        /// <summary>게임별 영역을 다시 그린다.</summary>
        protected abstract void RefreshPlay();

        /// <summary>마일스톤 목록을 다시 그린다(목록이 있는 화면만).</summary>
        protected virtual void RefreshList()
        {
        }

        /// <summary>보상 버튼의 레드닷(받을 보상이 있을 때). 처음 켤 때 코드로 만든다.</summary>
        protected void SetRewardDot(bool on)
        {
            if (rewardButton != null)
                UpgradeRedDot.Set(ref rewardDot, rewardButton.transform, on, 40f);
        }

        protected void SetStatus(string text)
        {
            if (statusText != null)
                statusText.text = text ?? string.Empty;
        }

        /// <summary>줄을 <paramref name="count"/> 개로 맞춰 돌려준다(모자라면 템플릿을 복제한다).</summary>
        protected List<UIEventMilestoneRow> EnsureRows(int count)
        {
            while (rows.Count < count)
            {
                UIEventMilestoneRow row = Instantiate(rowTemplate, listContent);
                row.gameObject.SetActive(true);
                rows.Add(row);
            }

            for (int i = 0; i < rows.Count; i++)
                rows[i].gameObject.SetActive(i < count);

            return rows;
        }

        /// <summary>
        /// 다음에 열리는 줄이 목록 위쪽에 오게 스크롤한다. <b>줄을 바꾼 뒤 한 번만</b> 부른다 —
        /// 유저가 올려 본 스크롤을 매 갱신마다 되돌리면 목록을 못 읽는다.
        /// </summary>
        protected void ScrollListTo(int rowIndex)
        {
            if (listContent == null)
                return;

            LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);

            var viewport = listContent.parent as RectTransform;
            float viewportHeight = viewport != null ? viewport.rect.height : 0f;
            float maxScroll = Mathf.Max(0f, listContent.rect.height - viewportHeight);
            float rowStep = RowStep;

            Vector2 position = listContent.anchoredPosition;
            position.y = Mathf.Clamp(rowIndex * rowStep - rowStep, 0f, maxScroll);
            listContent.anchoredPosition = position;
        }

        /// <summary>보상 목록의 줄 간격(줄 높이 + 사이). 자기 줄을 쓰는 화면이 바꾼다.</summary>
        protected virtual float RowStep
        {
            get { return UIEventMilestoneRow.RowSize.y + 6f; }
        }

        /// <summary>제목 판의 글자.</summary>
        protected virtual string TitleLabel
        {
            get { return EventMinigameText.EventName(Kind); }
        }

        /// <summary>보유 재화 글자.</summary>
        protected virtual string CurrencyLabel
        {
            get { return EventMinigameText.CurrencyName(Kind) + " " + EventMinigameText.Number(HeldCurrency) + "개"; }
        }

        /// <summary>지급 팝업. 비어 있으면 띄우지 않고 <paramref name="onClose"/> 를 바로 부른다(닫힌 뒤에 이어 할 일이 있을 때).</summary>
        protected void ShowRewards(IReadOnlyList<PointRewardEntry> rewards, string message, Action onClose = null)
        {
            if (rewards == null || rewards.Count == 0)
            {
                if (onClose != null)
                    onClose();
                return;
            }

            UIRewardResultDialog dialog = GameContainer.UI != null ? GameContainer.UI.Get<UIRewardResultDialog>() : null;
            if (dialog == null)
            {
                Debug.LogError("[이벤트] 보상 창을 열지 못했다. DialogCatalog 에 UIRewardResultDialog 가 등재됐는지 확인할 것.");
                if (onClose != null)
                    onClose();
                return;
            }

            dialog.Open(rewards, message, onClose);
        }
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using OJ.DI;
using OJ.UI;

namespace OJ.Hunting
{
    /// <summary>
    /// 전투 화면 왼쪽에 상시로 떠 있는 <b>실시간 기여도</b> 패널.
    /// 본편과 무한의 탑이 같이 쓴다.
    ///
    /// <b>아이콘과 막대뿐이다.</b> 전투 중에 곁눈으로 보는 것이라 읽어야 하는 글자가
    /// 있으면 시선을 뺏긴다 — 어느 다이스인지는 아이콘이, 얼마나 때렸는지는 막대 길이가
    /// 말한다. 정확한 숫자가 필요한 자리는 결과 화면이다.
    ///
    /// <b>왜 다이얼로그인가.</b> 상시 UI 라면 씬에 놓는 것이 자연스럽지만, 그러려면
    /// <c>BattleScene.unity</c> 를 편집해야 한다(AGENTS 절대 규칙 3).
    /// <c>UIService</c> 는 자기 캔버스를 런타임에 만들어 주므로 씬을 한 글자도
    /// 안 건드리고 같은 자리에 띄울 수 있다 — <c>UIBountyBanner</c> 와 같은 판단이다.
    ///
    /// <b>루트를 화면 전체로 늘리지 않는다.</b> 늘리면 그 위의 <c>GraphicRaycaster</c> 가
    /// 보드 클릭을 통째로 먹는다. 패널 크기만큼만 차지해야 아래 다이스 조작이 살아 있다.
    ///
    /// <b>접으면 그 자리에 여는 버튼이 남는다.</b> 완전히 사라지게 두면 다시 볼 방법이
    /// 없어지고, 그러면 "닫기" 가 아니라 "영영 끄기" 가 된다.
    /// </summary>
    public class UIDamageContributionPanel : DialogBase
    {
        /// <summary>
        /// 미리 구워 두는 줄 수. 때린 다이스가 더 많으면 실행 중에 늘린다. <b>판은 자라지 않는다</b> —
        /// 왼쪽을 다 덮으면 전투가 안 보인다. 넘치는 줄은 판 안에서 스크롤해서 본다(사용자 지시 2026-12-24).
        /// </summary>
        private const int BakedRows = 5;

        /// <summary>
        /// 다시 그리는 주기(초).
        ///
        /// <b>매 타격마다 그리지 않는다.</b> 트래커는 타격마다 이벤트를 울리는데
        /// 그 빈도가 초당 수십 번이라, 그때마다 여덟 줄을 다시 채우면 전투 중에
        /// 프레임을 깎는다. 사람 눈에는 0.2초 간격이면 충분히 "실시간" 이다.
        /// </summary>
        private const float RefreshInterval = 0.2f;

        [Inject] private IBattleRefs battle;

        [Header("펼친 모습")]
        [SerializeField] private GameObject expandedRoot;
        [SerializeField] private Button collapseArea;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text emptyText;
        [SerializeField] private List<UIContributionRow> rows = new List<UIContributionRow>();
        [SerializeField] private RectTransform rowContent;

        [Header("접힌 모습")]
        [SerializeField] private GameObject collapsedRoot;
        [SerializeField] private Button openButton;

        /// <summary>
        /// 접어 둔 상태를 <b>세션 동안</b> 기억한다.
        ///
        /// <c>static</c> 인 것이 요점이다. 이 창은 씬이 바뀔 때마다 새로 만들어지므로
        /// (<c>UIService</c> 가 씬과 함께 캐시를 버린다) 인스턴스 필드로 두면
        /// <b>전투를 시작할 때마다 다시 펼쳐진다</b> — 한 번 닫은 사람에게는 그게 고장이다.
        ///
        /// <b>세이브에는 넣지 않았다.</b> 앱을 껐다 켜면 다시 보이는데, 그 정도가
        /// 이 값의 무게에 맞다 — 세이브 형식을 UI 취향 하나 때문에 바꾸지 않는다.
        /// </summary>
        private static bool collapsedInSession;

        private readonly List<DiceDamageShare> shareBuffer = new List<DiceDamageShare>();

        private DamageContributionTracker subscribed;
        private bool dirty;
        private float refreshTimer;

        protected override void OnLoad()
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(Collapse);

            // 패널 영역을 눌러도 접힌다. 작은 X 만으로는 손가락으로 맞추기 어렵고,
            // 이 패널에는 <b>누를 것이 따로 없어서</b> 영역 전체를 닫기 버튼으로 써도
            // 잃는 조작이 없다.
            if (collapseArea != null)
                collapseArea.onClick.AddListener(Collapse);

            if (openButton != null)
                openButton.onClick.AddListener(Expand);
        }

        protected override void OnDestroy()
        {
            if (closeButton != null)
                closeButton.onClick.RemoveListener(Collapse);

            if (collapseArea != null)
                collapseArea.onClick.RemoveListener(Collapse);

            if (openButton != null)
                openButton.onClick.RemoveListener(Expand);

            Unsubscribe();
            base.OnDestroy();
        }

        protected override void OnEnter()
        {
            Subscribe();
            ApplyCollapsed(collapsedInSession);
            dirty = true;
            refreshTimer = 0f;
            Refresh();
        }

        protected override void OnExit()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            DamageContributionTracker tracker = battle != null ? battle.Contribution : null;
            if (tracker == null)
            {
                // <b>조용히 넘어가지 않는다.</b> 이 창이 뜨는 곳은 전투 씬뿐이고 거기서
                // 창구가 비어 있으면 그것은 사고다. 그냥 지나가면 증상이
                // "막대가 하나도 안 나온다" 로만 보이고, 원인이 배선이라는 것을
                // 화면에서는 알 수 없다.
                Debug.LogError("[기여도] 추적기가 없다. 배틀 스코프가 Contribution 을 " +
                               "채웠는지 볼 것 — 이 창은 전투 씬에서만 떠야 한다.");
                return;
            }

            if (subscribed == tracker)
                return;

            Unsubscribe();
            tracker.OnChanged += MarkDirty;
            subscribed = tracker;
        }

        private void Unsubscribe()
        {
            if (subscribed == null)
                return;

            subscribed.OnChanged -= MarkDirty;
            subscribed = null;
        }

        /// <summary>
        /// 타격이 있었다는 표시만 남긴다. 실제로 다시 그리는 것은
        /// <see cref="Update"/> 가 주기마다 한다 — 위 <see cref="RefreshInterval"/> 참조.
        /// </summary>
        private void MarkDirty()
        {
            dirty = true;
        }

        private void Update()
        {
            if (!isEnter || collapsedInSession || !dirty)
                return;

            // 실제 시간으로 잰다. 배속(x2/x3)에서 갱신이 같이 빨라질 이유가 없고,
            // 오히려 배속일수록 그리는 횟수를 줄이는 편이 맞다.
            refreshTimer += Time.unscaledDeltaTime;
            if (refreshTimer < RefreshInterval)
                return;

            refreshTimer = 0f;
            dirty = false;
            Refresh();
        }

        // ── 접기 / 펼치기 ───────────────────────────────────────────────

        private void Collapse()
        {
            collapsedInSession = true;
            ApplyCollapsed(true);
        }

        private void Expand()
        {
            collapsedInSession = false;
            ApplyCollapsed(false);

            // 접혀 있는 동안 들어온 피해가 있으므로 즉시 다시 그린다.
            // 주기를 기다리면 여는 순간 <b>지난 내용</b>이 한 번 보인다.
            dirty = false;
            refreshTimer = 0f;
            Refresh();
        }

        private void ApplyCollapsed(bool collapsed)
        {
            if (expandedRoot != null)
                expandedRoot.SetActive(!collapsed);

            if (collapsedRoot != null)
                collapsedRoot.SetActive(collapsed);
        }

        // ── 그리기 ──────────────────────────────────────────────────────

        private void Refresh()
        {
            DamageContributionTracker tracker = battle != null ? battle.Contribution : null;
            if (tracker == null)
                return;

            tracker.FillShares(shareBuffer);

            if (emptyText != null)
                emptyText.gameObject.SetActive(shareBuffer.Count == 0);

            while (rows.Count < shareBuffer.Count && rows.Count > 0 && rows[0] != null && rowContent != null)
            {
                UIContributionRow added = Instantiate(rows[0], rowContent);
                PlaceRow((RectTransform)added.transform, rows.Count);
                rows.Add(added);
            }

            if (rowContent != null)
                rowContent.sizeDelta = new Vector2(rowContent.sizeDelta.x, shareBuffer.Count * RowPitch);

            for (int i = 0; i < rows.Count; i++)
            {
                UIContributionRow row = rows[i];
                if (row == null)
                    continue;

                if (i < shareBuffer.Count)
                    row.Bind(shareBuffer[i]);
                else
                    row.Hide();
            }
        }

        // ──────────────────────────────────────────────────────────────
        // 아래는 에디터 굽기 전용. 런타임에 부르지 않는다.
        // 값을 아는 것은 코드이므로 인스펙터에 좌표를 옮겨 적지 않는다.
        // ──────────────────────────────────────────────────────────────

        // 시안 Art/Layout/Ingame_NewLayour.png · Art/0PSD/인게임관련.psd (2026-10-27).
        // 판 Merge_Bg x2 보이는 276x358(레이어 불투명도 158), 제목 26pt, 접기 버튼 BigBox 961b55,
        // 줄 간격 60 · 아이콘 54 · 막대 158x34. 좌표는 패널 가운데 기준(위가 +).

        private const string PanelSpritePath = "Art/Ingame/Merge_Bg";
        private const string CloseSpritePath = "Art/Upgrade/Ui_Popup_BigBox";

        /// <summary>판 색 — 흰색에 PSD 레이어 불투명도 158. 뒤의 전투가 비쳐 보인다.</summary>
        private static readonly Color PanelColor = new Color(1f, 1f, 1f, 158f / 255f);
        private static readonly Color CloseColor = UIColor(0x961b55);
        private static readonly Color MutedText = new Color(0.70f, 0.76f, 0.88f, 1f);

        private const float PanelWidth = 276f;
        private const float PanelHeight = 358f;

        /// <summary>Merge_Bg(32) 의 투명 여백 7px x2 — 그림은 보이는 판보다 이만큼 크다.</summary>
        private const float PanelSpriteMargin = 28f;

        /// <summary>패널 왼쪽 끝(1080 폭 기준). 시안 x 31.</summary>
        private const float LeftMargin = 31f;

        /// <summary>
        /// 패널 <b>윗선</b>이 화면 아래에서 캔버스 단위로 얼마 위인가.
        ///
        /// <b>시안(위 끝 y 153)이 아니라 예전 높이(y 250)를 지킨다.</b> 몬스터를 쏘기 시작하는 높이
        /// (<see cref="OJ.Core.EngageLine"/>)가 이 선을 따라가므로, 시안대로 올리면 교전선이 100px 위로 올라가
        /// 전투 밸런스가 바뀐다. 또 시안 높이는 웨이브 이벤트 트랙(y 34~224)과 겹친다.
        /// 다이스 보드가 아래에 붙어 있으므로 패널도 아래를 기준으로 삼는다 — 22:9 에서도 보드와의 간격이 같다.
        /// </summary>
        private const float TopFromBottom = 1670f;

        private const float RowPitch = 60f;

        /// <summary>목록 아래 끝과 판 아랫선 사이.</summary>
        private const float ListBottomMargin = 12f;

        /// <summary>첫 줄 가운데가 패널 윗선에서 얼마 아래인가(시안 248 − 153).</summary>
        private const float FirstRowFromTop = 95f;

        /// <summary>에디터 굽기 전용.</summary>
        public static UIDamageContributionPanel Create(Transform parent, TMP_FontAsset font)
        {
            GameObject root = CreateRect("UIDamageContributionPanel", parent);
            RectTransform rootRect = root.GetComponent<RectTransform>();

            // <b>화면 전체로 늘리지 않는다.</b> 늘리면 이 캔버스의 레이캐스터가
            // 보드 클릭을 통째로 먹는다. 왼쪽 가장자리에 붙여 패널 크기만 차지한다.
            rootRect.anchorMin = new Vector2(0f, 0f);
            rootRect.anchorMax = new Vector2(0f, 0f);
            rootRect.pivot = new Vector2(0f, 1f);
            rootRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            rootRect.anchoredPosition = new Vector2(LeftMargin, TopFromBottom);

            GameObject view = CreateRect("DialogView", root.transform);
            RectTransform viewRect = view.GetComponent<RectTransform>();
            Stretch(viewRect);

            var panel = root.AddComponent<UIDamageContributionPanel>();
            panel.dialogView = view;

            // 백키로 닫지 않는다. 전투 중 백키는 다른 뜻이고(일시정지·창 닫기),
            // 이 패널은 접기 버튼이 따로 있다.
            panel.UseBackBtn = false;

            BuildExpanded(panel, view.transform, font);
            BuildCollapsed(panel, view.transform, font);

            // 굽는 시점의 기본 모습은 <b>펼침</b>이다. 처음 켠 사람에게는 보여야 한다.
            panel.ApplyCollapsed(false);

            return panel;
        }

        /// <summary>
        /// 패널 윗선이 화면 아래에서 캔버스 단위로 얼마 위인가. 몬스터를 쏘기 시작하는
        /// 높이(<see cref="OJ.Core.EngageLine"/>)가 이 선을 따라간다 — 패널 크기나 자리를 바꾸면
        /// 교전선도 같이 움직여야 하므로 숫자를 따로 적지 않고 같은 상수에서 읽는다.
        /// </summary>
        public static float TopFromScreenBottom => TopFromBottom;

        private static void BuildExpanded(
            UIDamageContributionPanel panel, Transform parent, TMP_FontAsset font)
        {
            GameObject expanded = CreateRect("Expanded", parent);
            Stretch(expanded.GetComponent<RectTransform>());
            panel.expandedRoot = expanded;

            // 배경이 곧 "영역을 누르면 접힌다" 의 그 영역이다. 반투명이라 뒤의 전투가 비친다 —
            // 왼쪽을 완전히 막으면 몬스터가 안 보인다.
            Image background = Sliced("Background", expanded.transform, PanelSpritePath, 2f, PanelColor);
            SetRect(background.rectTransform,
                new Vector2(PanelWidth + PanelSpriteMargin, PanelHeight + PanelSpriteMargin), Vector2.zero);

            panel.collapseArea = background.gameObject.AddComponent<Button>();
            panel.collapseArea.targetGraphic = background;
            panel.collapseArea.transition = Selectable.Transition.None;

            float top = PanelHeight * 0.5f;
            float left = -PanelWidth * 0.5f;

            // 제목 — 시안 왼쪽 끝 61(패널 +30), 가운데 y 194(윗선 −41).
            TMP_Text title = CreateText("Title", expanded.transform, "피해 기여도", 26f,
                TextAlignmentOptions.Left, Color.white, font);
            SetRect(title.rectTransform, new Vector2(170f, 40f), new Vector2(left + 30f + 85f, top - 41f));

            // 접기 버튼 — BigBox 961b55 보이는 52x46, 가운데 (263, 192). 영역 전체가 이미 접기지만
            // <b>접을 수 있다는 사실</b>을 알리는 것이 이 버튼의 일이다. 글자 대신 흰 막대를 그린다 —
            // BM HANNA 에는 "×" 가 없어 빈칸으로 찍힌다(Tools/ui/PORTING.md).
            Image close = Sliced("CloseButton", expanded.transform, CloseSpritePath, 2f, CloseColor);
            SetRect(close.rectTransform, new Vector2(52f, 46f), new Vector2(left + 232f, top - 39f));

            panel.closeButton = close.gameObject.AddComponent<Button>();
            panel.closeButton.targetGraphic = close;

            Image minus = CreateImage("Minus", close.transform, Color.white);
            SetRect(minus.rectTransform, new Vector2(23f, 10f), Vector2.zero);
            minus.raycastTarget = false;
            Outline minusEdge = minus.gameObject.AddComponent<Outline>();
            minusEdge.effectColor = Color.black;
            minusEdge.effectDistance = new Vector2(2f, -2f);

            float firstRowY = top - FirstRowFromTop;
            var rowSize = new Vector2(PanelWidth, RowPitch);

            panel.emptyText = CreateText("Empty", expanded.transform, "아직 피해 없음", 24f,
                TextAlignmentOptions.Center, MutedText, font);
            SetRect(panel.emptyText.rectTransform, rowSize, new Vector2(0f, firstRowY));

            // 줄은 스크롤 안에 산다. ScrollRect 를 배경 버튼이 아니라 그 <b>부모</b>에 붙인다 — 같은 오브젝트면
            // 끌고 난 뒤에도 클릭으로 쳐서, 스크롤할 때마다 판이 접힌다.
            float listTop = FirstRowFromTop - RowPitch * 0.5f;
            RectTransform viewport = CreateRect("Viewport", expanded.transform).GetComponent<RectTransform>();
            Stretch(viewport);
            viewport.offsetMin = new Vector2(0f, ListBottomMargin);
            viewport.offsetMax = new Vector2(0f, -listTop);
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = CreateRect("Content", viewport).GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            panel.rowContent = content;

            for (int i = 0; i < BakedRows; i++)
            {
                UIContributionRow row = UIContributionRow.Create(content, rowSize, Vector2.zero);
                PlaceRow((RectTransform)row.transform, i);
                panel.rows.Add(row);
            }

            // 넘칠 때만 나오는 얇은 막대 — 아래에 더 있다는 표시다.
            Image track = CreateImage("Scrollbar", expanded.transform, new Color(0f, 0f, 0f, 0.5f));
            track.raycastTarget = false;
            RectTransform trackRect = track.rectTransform;
            trackRect.anchorMin = new Vector2(1f, 0f);
            trackRect.anchorMax = new Vector2(1f, 1f);
            trackRect.pivot = new Vector2(1f, 0.5f);
            trackRect.offsetMin = new Vector2(-12f, ListBottomMargin);
            trackRect.offsetMax = new Vector2(-6f, -listTop);

            Image handle = CreateImage("Handle", track.transform, UIColor(0xc3c4e2));
            handle.raycastTarget = false;
            Stretch(handle.rectTransform);

            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = handle.rectTransform;
            bar.transition = Selectable.Transition.None;
            bar.interactable = false;

            var scroll = expanded.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private static void PlaceRow(RectTransform row, int index)
        {
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 0.5f);
            row.sizeDelta = new Vector2(PanelWidth, RowPitch);
            row.anchoredPosition = new Vector2(0f, -(index + 0.5f) * RowPitch);
        }

        private static void BuildCollapsed(
            UIDamageContributionPanel panel, Transform parent, TMP_FontAsset font)
        {
            const float ButtonWidth = 180f;
            const float ButtonHeight = 60f;

            GameObject collapsed = CreateRect("Collapsed", parent);
            RectTransform collapsedRect = collapsed.GetComponent<RectTransform>();

            // 펼친 패널의 <b>맨 윗줄 자리</b>에 놓는다. 접었다 폈을 때 버튼과 패널이
            // 같은 곳에서 나타나고 사라져야 "그 자리에 있던 것" 으로 읽힌다.
            collapsedRect.anchorMin = new Vector2(0f, 1f);
            collapsedRect.anchorMax = new Vector2(0f, 1f);
            collapsedRect.pivot = new Vector2(0f, 1f);
            collapsedRect.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            collapsedRect.anchoredPosition = Vector2.zero;

            panel.collapsedRoot = collapsed;

            // 펼친 판과 같은 그림 — 접힌 것이 같은 패널이라는 게 보이게.
            Image background = Sliced("Background", collapsed.transform, PanelSpritePath, 2f, PanelColor);
            SetRect(background.rectTransform,
                new Vector2(ButtonWidth + PanelSpriteMargin, ButtonHeight + PanelSpriteMargin), Vector2.zero);

            panel.openButton = background.gameObject.AddComponent<Button>();
            panel.openButton.targetGraphic = background;

            TMP_Text label = CreateText("Label", collapsed.transform, "기여도 확인", 26f,
                TextAlignmentOptions.Center, Color.white, font);
            Stretch(label.rectTransform);
        }

        /// <summary>9슬라이스 그림. 테두리는 스프라이트 .meta 의 것, 여기서는 배율만 준다. 그림이 없으면 멈춘다.</summary>
        private static Image Sliced(string name, Transform parent, string path, float pixelScale, Color color)
        {
            Sprite sprite = Resources.Load<Sprite>(path);
            if (sprite == null)
                throw new System.InvalidOperationException("[기여도 굽기] 스프라이트가 없다: Resources/" + path);

            Image image = CreateImage(name, parent, color);
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / pixelScale;
            return image;
        }

        internal static Color UIColor(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        // ── 조립 도구 ───────────────────────────────────────────────────
        //
        // <c>UITowerUIFactory</c> 를 쓰지 않는다. 저것은 <c>OJ.Tower</c> 의 internal 이고,
        // 본편 전투 UI 가 탑 어셈블리 내부에 손을 뻗는 것은 방향이 거꾸로다.
        // 필요한 것이 넷뿐이라 여기 둔다. <c>UIContributionRow</c> 도 이것을 쓴다.

        private const int UILayer = 5;

        internal static GameObject CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UILayer;
            go.transform.SetParent(parent, false);
            return go;
        }

        internal static Image CreateImage(string name, Transform parent, Color color)
        {
            Image image = CreateRect(name, parent).AddComponent<Image>();
            image.color = color;
            return image;
        }

        internal static TMP_Text CreateText(
            string name, Transform parent, string text, float size,
            TextAlignmentOptions align, Color color, TMP_FontAsset font)
        {
            TextMeshProUGUI label = CreateRect(name, parent).AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = align;
            label.color = color;
            label.font = font;

            // 글자는 클릭을 먹지 않는다. 켜 두면 글자 위를 눌렀을 때 배경의
            // "눌러서 접기" 가 안 먹는 자리가 생긴다.
            label.raycastTarget = false;
            return label;
        }

        internal static void SetRect(RectTransform rect, Vector2 size, Vector2 position)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}

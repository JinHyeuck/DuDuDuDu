using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.DI;
using OJ.Point;
using OJ.UI;

namespace OJ.Dice
{
    public class UIDiceGrowthPage : DialogBase
    {
        [SerializeField] private Transform listRoot;
        [SerializeField] private UIDiceGrowthItem itemPrefab;

        [SerializeField] private DiceType[] diceTypesToShow = new DiceType[]
        {
            DiceType.Normal,
            DiceType.Tornado,
            DiceType.KingNormal,
            DiceType.Fire,
            DiceType.ArmorBreak,
            DiceType.KingFire,
            DiceType.Ice,
            DiceType.Wind,
            DiceType.KingIce,
            DiceType.Thunder,
            DiceType.Time,
            DiceType.KingThunder,
            DiceType.Poison,
            DiceType.Stun,
            DiceType.KingPoison,
        };

        /// <summary>승급 탭 대기 목록의 순서. 레어 → 킹 → 기본(기본은 1단계뿐이라 뒤로).</summary>
        public static readonly DiceType[] PromotionOrder =
        {
            DiceType.Tornado, DiceType.Stun, DiceType.ArmorBreak, DiceType.Wind, DiceType.Time,
            DiceType.KingNormal, DiceType.KingFire, DiceType.KingIce, DiceType.KingThunder, DiceType.KingPoison,
            DiceType.Normal, DiceType.Fire, DiceType.Ice, DiceType.Thunder, DiceType.Poison,
        };

        private readonly List<UIDiceGrowthItem> items = new List<UIDiceGrowthItem>();
        protected override void OnEnter()
        {
            BuildIfNeeded();
            BuildTabsIfNeeded();
            ApplyTab();
            SortItems();
            RefreshAll();

            if (PromotionManager.Instance != null)
                PromotionManager.Instance.OnChanged += ResortAndRefresh;

            if (DiceLevelManager.Instance != null)
                DiceLevelManager.Instance.OnDiceLevelChanged += OnDiceLevelChanged;
            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged += OnPointChanged;

            // 구매 직후 목록이 그 자리에서 바뀌어야 한다. 안 걸면 팝업을 닫아도
            // 자물쇠가 그대로 남아 "샀는데 아무 일도 없었다"로 보인다.
            if (DiceOwnershipManager.Instance != null)
                DiceOwnershipManager.Instance.OnOwnershipChanged += OnOwnershipChanged;

            PlayListAppear();
        }

        /// <summary>칸을 위에서 아래로 차례로 들여보낸다.</summary>
        private void PlayListAppear()
        {
            if (items.Count == 0)
                return;

            float gap = UIAppear.StepFor(items.Count);

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null)
                    UIAppear.Play(items[i], gap * i);
            }
        }

        protected override void OnExit()
        {
            if (PromotionManager.Instance != null)
                PromotionManager.Instance.OnChanged -= ResortAndRefresh;

            if (DiceLevelManager.Instance != null)
                DiceLevelManager.Instance.OnDiceLevelChanged -= OnDiceLevelChanged;
            if (PointManager.Instance != null)
                PointManager.Instance.OnPointChanged -= OnPointChanged;

            if (DiceOwnershipManager.Instance != null)
                DiceOwnershipManager.Instance.OnOwnershipChanged -= OnOwnershipChanged;
        }

        private void BuildIfNeeded()
        {
            if (itemPrefab == null || listRoot == null || items.Count > 0)
                return;


            //foreach (DiceType diceType in System.Enum.GetValues(typeof(DiceType)))
            foreach (DiceType diceType in diceTypesToShow)
            {
                if (diceType == DiceType.Max)
                    continue;

                UIDiceGrowthItem item = Instantiate(itemPrefab, listRoot);
                item.Bind(diceType, OnClickItem);
                items.Add(item);
            }
        }

        public void RefreshAll()
        {
            for (int i = 0; i < items.Count; i++)
                items[i].Refresh();

            RefreshTabDot();
            if (promotionTab != null && promotionTab.isActiveAndEnabled)
                promotionTab.Refresh();
        }

        /// <summary>정렬을 다시 하고 그린다. 보유·승급 단계가 바뀐 때 쓴다.</summary>
        private void ResortAndRefresh()
        {
            SortItems();
            RefreshAll();
        }

        /// <summary>
        /// 목록 순서: 획득 유무 → 레어리티 → 승급 단계 → 레벨 (전부 큰 쪽이 앞, <see cref="DiceListSortRules"/>).
        /// <b>레벨이 오를 때마다 다시 정렬하지 않는다</b> — 연타로 올리는 중에 카드가 손가락 밑에서 빠져나가면 안 된다.
        /// 그래서 화면을 열 때와 보유·승급이 바뀔 때만 정렬한다. 같은 키는 <see cref="diceTypesToShow"/> 의 배치 순서를 따른다.
        /// </summary>
        private void SortItems()
        {
            if (items.Count == 0)
                return;

            DiceOwnershipManager ownership = DiceOwnershipManager.Instance;
            DiceLevelManager levels = DiceLevelManager.Instance;
            PromotionManager promotion = PromotionManager.Instance;

            var keys = new Dictionary<UIDiceGrowthItem, long>(items.Count);
            var order = new Dictionary<UIDiceGrowthItem, int>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                DiceType type = items[i].DiceType;
                bool owned = ownership == null || ownership.IsOwned(type);
                bool rare = !DiceEvolution.IsOwnedFromStart(type);
                int tier = promotion != null ? promotion.GetTier(type) : 0;
                int level = levels != null ? levels.GetLevel(type) : 1;

                keys[items[i]] = OJ.Core.DiceListSortRules.SortKey(owned, rare, tier, level);
                order[items[i]] = System.Array.IndexOf(diceTypesToShow, type);
            }

            items.Sort((a, b) =>
            {
                int byKey = keys[b].CompareTo(keys[a]);
                return byKey != 0 ? byKey : order[a].CompareTo(order[b]);
            });

            for (int i = 0; i < items.Count; i++)
                items[i].transform.SetSiblingIndex(i);
        }

        // ── [다이스 | 승급] 탭 (2026-12-01 사용자 스케치) ─────────────────
        // 프리팹을 다시 굽지 않으려고 코드로 붙인다. 탭 바는 제목과 목록 칸 사이에 끼우고(칸 위쪽을 그만큼 내린다),
        // 승급 탭 내용은 같은 칸 안에 깔아 칸 배경을 같이 쓴다 — 탭을 바꾸면 스크롤 목록과 승급 내용만 서로 바뀐다.

        private enum PageTab { Dice, Promotion }

        /// <summary>마지막으로 본 탭. 앱이 켜져 있는 동안 기억한다.</summary>
        private static PageTab currentTab = PageTab.Dice;

        private const float TabBarHeight = 92f;

        private static readonly Color TabOnTextColor = new Color32(0xFF, 0xE2, 0x3F, 0xFF);
        private static readonly Color TabOffTextColor = new Color32(0x9A, 0x9B, 0xBC, 0xFF);
        private static readonly Color TabOffIconColor = new Color(0.55f, 0.55f, 0.65f, 1f);

        private RectTransform fxLayer;

        /// <summary>레벨업 연출이 뜨는 층. 목록 칸의 마스크 밖, 이 화면의 맨 위다. 누르는 것을 막지 않는다.</summary>
        public RectTransform FxLayer
        {
            get
            {
                if (fxLayer != null || listRoot == null)
                    return fxLayer;

                ScrollRect scroll = listRoot.GetComponentInParent<ScrollRect>(true);
                Transform group = scroll != null ? scroll.transform.parent.parent : transform;
                var go = new GameObject("FxLayer", typeof(RectTransform));
                go.layer = group.gameObject.layer;
                fxLayer = (RectTransform)go.transform;
                fxLayer.SetParent(group, false);
                fxLayer.anchorMin = Vector2.zero;
                fxLayer.anchorMax = Vector2.one;
                fxLayer.offsetMin = fxLayer.offsetMax = Vector2.zero;
                return fxLayer;
            }
        }

        /// <summary>터질 때 흔들리는 것: 목록 칸.</summary>
        public RectTransform FxShakeTarget
        {
            get
            {
                ScrollRect scroll = listRoot != null ? listRoot.GetComponentInParent<ScrollRect>(true) : null;
                return scroll != null ? scroll.transform.parent as RectTransform : null;
            }
        }

        private GameObject scrollView;
        private Image diceTabImage;
        private Image promotionTabImage;
        private Image diceTabIcon;
        private Image promotionTabIcon;
        private Image diceTabFrame;
        private Image promotionTabFrame;
        private TMP_Text diceTabText;
        private TMP_Text promotionTabText;
        private GameObject promotionTabDot;
        private UIDicePromotionTab promotionTab;

        private void BuildTabsIfNeeded()
        {
            if (diceTabImage != null || listRoot == null)
                return;

            ScrollRect scroll = listRoot.GetComponentInParent<ScrollRect>(true);
            RectTransform panel = scroll != null ? scroll.transform.parent as RectTransform : null;
            RectTransform group = panel != null ? panel.parent as RectTransform : null;
            if (panel == null || group == null)
                return;

            scrollView = scroll.gameObject;

            TMP_Text sample = group.GetComponentInChildren<TMP_Text>(true);
            TMP_FontAsset font = sample != null ? sample.font : null;

            // 목록 칸의 위쪽을 탭 바 높이만큼 내리고, 그 자리에 탭 바를 놓는다.
            float panelTop = panel.offsetMax.y;
            panel.offsetMax = new Vector2(panel.offsetMax.x, panelTop - (TabBarHeight - 20f));

            var bar = new GameObject("PageTabs", typeof(RectTransform));
            bar.layer = group.gameObject.layer;
            var barRect = (RectTransform)bar.transform;
            barRect.SetParent(group, false);
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.offsetMin = new Vector2(panel.offsetMin.x, panelTop + 20f - TabBarHeight);
            barRect.offsetMax = new Vector2(panel.offsetMax.x, panelTop + 20f);

            diceTabImage = CreateTab(barRect, "DiceTab", "다이스", "Gem/Gem_SelectTicket", 118f, 0f, 0.5f, font, out diceTabText, out diceTabIcon, out diceTabFrame, () => SetTab(PageTab.Dice));
            promotionTabImage = CreateTab(barRect, "PromotionTab", "승급", "Upgrade/Icon_Levelup", 96f, 0.5f, 1f, font, out promotionTabText, out promotionTabIcon, out promotionTabFrame, () => SetTab(PageTab.Promotion));

            promotionTab = UIDicePromotionTab.Create(panel, font, itemPrefab, listRoot.GetComponent<GridLayoutGroup>());
            promotionTab.gameObject.SetActive(false);
        }

        private Image CreateTab(RectTransform parent, string name, string label, string iconPath, float iconSize, float from, float to,
            TMP_FontAsset font, out TMP_Text text, out Image icon, out Image frame, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(from, 0f);
            rect.anchorMax = new Vector2(to, 1f);
            rect.offsetMin = new Vector2(from > 0f ? 4f : 0f, 0f);
            rect.offsetMax = new Vector2(to < 1f ? -4f : 0f, 0f);

            var image = go.GetComponent<Image>();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.25f;

            // 고른 탭에만 켜지는 노란 테두리.
            frame = NewTabImage("Selected", rect, "InfinityMode/Infinity_Popup_Bg_Selcet");
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 0.25f;
            frame.color = TabOnTextColor;
            frame.rectTransform.anchorMin = Vector2.zero;
            frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.offsetMin = frame.rectTransform.offsetMax = Vector2.zero;

            icon = NewTabImage("Icon", rect, iconPath);
            icon.preserveAspect = true;
            icon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            icon.rectTransform.anchoredPosition = new Vector2(-88f, 2f);

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = go.layer;
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(48f, 4f);
            textRect.offsetMax = Vector2.zero;
            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            if (font != null)
                tmp.font = font;
            tmp.fontSize = 40f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            tmp.text = label;
            text = tmp;
            return image;
        }

        private static Image NewTabImage(string name, Transform parent, string art)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = OJ.Bounty.UIBountyUIFactory.LoadSprite(art);
            image.raycastTarget = false;
            return image;
        }

        private static void PaintTab(Image plate, Image frame, Image icon, TMP_Text text, bool on)
        {
            plate.sprite = OJ.Bounty.UIBountyUIFactory.LoadSprite(on
                ? "InfinityMode/Infinity_Popup_Bg_Light" : "InfinityMode/Infinity_Popup_Bg_Dark");
            frame.enabled = on;
            icon.color = on ? Color.white : TabOffIconColor;
            text.color = on ? TabOnTextColor : TabOffTextColor;
        }

        private void SetTab(PageTab tab)
        {
            if (currentTab == tab)
                return;

            currentTab = tab;
            ApplyTab();
            RefreshAll();
        }

        private void ApplyTab()
        {
            if (diceTabImage == null)
                return;

            bool dice = currentTab == PageTab.Dice;
            PaintTab(diceTabImage, diceTabFrame, diceTabIcon, diceTabText, dice);
            PaintTab(promotionTabImage, promotionTabFrame, promotionTabIcon, promotionTabText, !dice);

            if (scrollView != null)
                scrollView.SetActive(dice);
            if (promotionTab != null)
                promotionTab.gameObject.SetActive(!dice);
        }

        /// <summary>승급 탭 빨간 점: 지금 승급을 시작할 수 있는 다이스가 있다.</summary>
        private void RefreshTabDot()
        {
            if (promotionTabImage == null)
                return;

            bool any = false;
            PromotionManager manager = PromotionManager.Instance;
            if (manager != null)
            {
                System.DateTime now = System.DateTime.UtcNow;
                foreach (DiceType dice in PromotionOrder)
                {
                    bool owned = DiceOwnershipManager.Instance == null || DiceOwnershipManager.Instance.IsOwned(dice);
                    if (owned && manager.CanRegister(dice, now) == OJ.Core.PromotionRegisterResult.Ok)
                    {
                        any = true;
                        break;
                    }
                }
            }

            OJ.UI.UpgradeRedDot.Set(ref promotionTabDot, promotionTabImage.transform, any, 40f);
        }

        /// <summary>
        /// 카탈로그에서 꺼내 띄운다. (10.4)
        ///
        /// 예전에는 씬 인스턴스를 <c>[SerializeField]</c> 로 직접 가리켰고, 그 참조가 비면
        /// <b>아무 로그 없이</b> 아무 일도 일어나지 않았다 — 다이스를 눌렀는데 창이 안 뜨는
        /// 것이 배선 사고인지 기획인지 구분할 방법이 없었다.
        /// <see cref="UIService"/> 는 못 열면 사유를 로그로 남긴다.
        ///
        /// <c>Show</c> 가 아니라 <c>Get</c> 인 이유는 <c>Open</c> 이 어떤 다이스인지 받아
        /// 넣은 뒤 스스로 <c>Enter</c> 를 부르기 때문이다.
        /// </summary>
        private void OnClickItem(DiceType diceType)
        {
            // <b>보유든 미보유든 창은 하나다.</b> 예전에는 미보유일 때 언락 팝업을 따로
            // 겹쳐 띄웠는데, 그러면 "얼마나 센가"(이 창)와 "어떻게 얻나"(팝업)가 갈라져
            // 유저가 둘을 나란히 못 본다. 상세창의 비용 칸이 해금 비용으로 바뀌어 끼워지고,
            // 강화 버튼이 구매 버튼이 된다 — UIDiceGrowthDetailPanel.RefreshCostSection 참조.
            UIDiceGrowthDetailPanel detailPanel = GameContainer.UI?.Get<UIDiceGrowthDetailPanel>();
            if (detailPanel != null)
                detailPanel.Open(diceType, RefreshAll);
        }

        private void OnOwnershipChanged(DiceType diceType)
        {
            ResortAndRefresh();
        }

        private void OnDiceLevelChanged(DiceType diceType, int level)
        {
            RefreshAll();
        }

        private void OnPointChanged(PointType pointType, int value)
        {
            RefreshAll();
        }

    }
}

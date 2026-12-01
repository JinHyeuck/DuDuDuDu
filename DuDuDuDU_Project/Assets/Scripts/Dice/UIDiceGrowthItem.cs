using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using OJ.Point;

namespace OJ.Dice
{
    public class UIDiceGrowthItem : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image bgImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private GameObject canUpgradeDot;

        /// <summary>코드로 만든 눈에 띄는 레드닷(<see cref="OJ.UI.UpgradeRedDot"/>). 프리팹의 <c>canUpgradeDot</c> 와 별개다.</summary>
        private GameObject upgradeRedDot;

        /// <summary>
        /// 미보유일 때 덮는 것(딤 + 자물쇠 + 언락 안내). <b>비어 있어도 동작은 맞다</b> —
        /// 아래 Refresh 가 강화 정보를 끄는 것으로 이미 구별이 되고, 이 참조는 그 위에
        /// 얹는 표시일 뿐이다. 프리팹을 굽기 전에도 화면이 거짓말을 하지 않아야 한다.
        /// </summary>
        [SerializeField] private GameObject lockedRoot;

        // 아래 셋은 <see cref="lockedRoot"/> 의 자식이라 보유하면 부모가 꺼지면서 같이 사라진다.
        // 따로 껐다 켤 필요가 없다.

        /// <summary>언락 재화 아이콘. 어떤 재화가 필요한지는 그림이 제일 빨리 말한다.</summary>
        [SerializeField] private Image unlockCostIcon;

        /// <summary>"보유 / 가격". <b>가격만 적으면</b> 얼마나 남았는지를 유저가 계산해야 한다.</summary>
        [SerializeField] private TMP_Text unlockCostText;

        /// <summary>컨텐츠 해금 조건 한 줄. 칸이 좁아 짧은 형태를 쓴다.</summary>
        [SerializeField] private TMP_Text unlockConditionText;
        [SerializeField] private Image scrollCountFillImage;
        [SerializeField] private TMP_Text scrollCountText;

        private DiceType diceType;
        private System.Action<DiceType> onClick;

        /// <summary>
        /// 켜져 있으면 레벨업 가능한 카드도 눌렀을 때 바로 올리지 않고 정보 창을 연다.
        /// 해금 가이드(<c>LobbyUnlockDirector</c>)가 "카드 → 정보 창 → 강화 버튼" 순서를 짚는 동안 켠다.
        /// </summary>
        public static bool QuickLevelUpSuspended;

        // ── 2026-12-01: 목록에서 바로 레벨업 / 바로 승급 (레퍼런스 흐름, 사용자 요청) ──
        // 레벨업할 수 있는 카드는 바탕을 강조색으로 숨 쉬게 하고, 누르면 정보 창 없이 그 자리에서 1레벨 오른다.
        // 정보 창은 왼쪽 위 "i" 버튼으로 연다. 승급 등록이 가능하면 오른쪽 위에 "승급" 버튼이 뜬다.
        private static readonly Color UpgradeGlowColor = new Color32(0x2F, 0x9E, 0x55, 0xFF);

        private Color baseBgColor = Color.white;
        private bool canUpgradeNow;
        private Button infoButton;
        private Button promoteButton;
        private float punchStart = -1f;
        private const float PunchSeconds = 0.22f;

        /// <summary>오른쪽 위 "승급" 버튼(등록 가능할 때만 보인다). 가이드가 짚는다.</summary>
        public Button PromoteButton => promoteButton;

        /// <summary>
        /// 승급 탭의 대기 목록용 카드. 켜면 누를 때 늘 콜백(승급 창)을 부르고, 레벨업 바탕색·모서리 버튼을 쓰지 않는다 —
        /// 다이스 탭과 같은 카드 모양을 그대로 쓰되 그 탭의 동작은 빼기 위해서다.
        /// </summary>
        public bool PromotionMode
        {
            get => promotionMode;
            set { promotionMode = value; Refresh(); }
        }

        private bool promotionMode;

        public DiceType DiceType => diceType;

        /// <summary>해금 가이드가 "눌렀는가" 를 듣는다(<c>LobbyUnlockDirector</c> 의 다이스 강화 가이드).</summary>
        public Button Button => button;

        private void Awake()
        {
            if (button != null)
                button.onClick.AddListener(HandleClick);

            if (bgImage != null)
                baseBgColor = bgImage.color;

            BuildCornerButtons();
        }

        private void Update()
        {
            if (bgImage != null && canUpgradeNow)
            {
                float t = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                bgImage.color = Color.Lerp(UpgradeGlowColor, Color.Lerp(UpgradeGlowColor, Color.white, 0.35f), t * 0.6f);
            }

            if (punchStart >= 0f && levelText != null)
            {
                float t = (Time.unscaledTime - punchStart) / PunchSeconds;
                if (t >= 1f)
                {
                    punchStart = -1f;
                    levelText.transform.localScale = Vector3.one;
                }
                else
                {
                    levelText.transform.localScale = Vector3.one * (1f + 0.4f * Mathf.Sin(t * Mathf.PI));
                }
            }
        }

        private void OnDestroy()
        {
            if (button != null)
                button.onClick.RemoveListener(HandleClick);
        }

        public void Bind(DiceType type, System.Action<DiceType> clickCallback)
        {
            diceType = type;
            onClick = clickCallback;
            Refresh();
        }

        public void Refresh()
        {
            var meta = DiceMetaDataProvider.GetMeta(diceType);
            int level = DiceLevelManager.Instance != null ? DiceLevelManager.Instance.GetLevel(diceType) : 1;

            // 계열 배경색은 보유 여부와 무관하다. 미보유 칸도 위에 딤이 깔릴 뿐
            // 바탕색 자체는 같은 계열이면 같아야 칸이 흔들리지 않는다.
            if (TryGetBackgroundColor(diceType, out Color bgColor))
                baseBgColor = bgColor;

            canUpgradeNow = false;
            if (bgImage != null)
                bgImage.color = baseBgColor;

            // 보유하지 않았으면 강화 정보를 전부 끈다. 레벨과 스크롤 진행도는 <b>보유한 뒤에나
            // 뜻이 있는 숫자</b>인데, 미보유 칸에 그대로 두면 "이미 쓰고 있는 다이스" 로 읽힌다.
            // 레벨 자체는 지우지 않는다 — 언락 전에 올려 둔 레벨은 실재하고, 그것을 버리는 것은
            // DiceLevelManager 주석이 말하는 되돌릴 수 없는 손실이다.
            DiceOwnershipManager ownership = DiceOwnershipManager.Instance;
            bool owned = ownership == null || ownership.IsOwned(diceType);

            if (lockedRoot != null)
                lockedRoot.SetActive(!owned);

            if (infoButton != null)
                infoButton.gameObject.SetActive(!promotionMode);

            if (!owned)
            {
                if (iconImage != null)
                    iconImage.sprite = DiceMetaDataProvider.GetIcon(diceType);

                if (nameText != null)
                    nameText.SetText(meta != null && !string.IsNullOrEmpty(meta.displayName) ? meta.displayName : diceType.ToString());

                // 강화 줄은 비운다. 딤 밑에 깔려 어차피 안 읽히는데 값이 남아 있으면
                // <b>미보유 안내와 겹쳐 보인다</b>.
                if (levelText != null)
                    levelText.SetText(string.Empty);

                if (scrollCountText != null)
                    scrollCountText.SetText(string.Empty);

                if (scrollCountFillImage != null)
                    scrollCountFillImage.fillAmount = 0f;

                if (canUpgradeDot != null)
                    canUpgradeDot.SetActive(false);

                OJ.UI.UpgradeRedDot.Set(ref upgradeRedDot, transform, false);
                SetPromoteButton(false);
                RefreshUnlockInfo();
                return;
            }

            if (iconImage != null)
                iconImage.sprite = DiceMetaDataProvider.GetIcon(diceType);

            if (nameText != null)
                nameText.SetText(meta != null && !string.IsNullOrEmpty(meta.displayName) ? meta.displayName : diceType.ToString());

            if (levelText != null)
                levelText.SetText("Lv.{0}", level);

            var cost = DiceLevelManager.Instance != null
                ? DiceLevelManager.Instance.GetNextUpgradeCost(diceType)
                : DiceMetaDataProvider.GetUpgradeCost(diceType, level);

            PointType scrollType = PointManager.ToScrollType(diceType);
            int ownedScroll = PointManager.Instance != null ? PointManager.Instance.Get(scrollType) : 0;
            int requiredScroll = Mathf.Max(0, cost.scrollCost);

            // <b>보유/필요 순서다.</b> 재화 표기는 프로젝트 전체가 이 순서를 쓴다 —
            // 앞이 "지금 얼마 있나", 뒤가 "얼마가 드는가".
            if (scrollCountText != null)
                scrollCountText.SetText("{0}/{1}", ownedScroll, requiredScroll);

            if (scrollCountFillImage != null)
            {
                float fill = requiredScroll <= 0 ? 1f : Mathf.Clamp01((float)ownedScroll / requiredScroll);
                scrollCountFillImage.fillAmount = fill;
            }

            {
                int ownedGold = PointManager.Instance != null ? PointManager.Instance.Get(PointType.Gold) : 0;
                bool canUpgrade = OJ.Core.UpgradeAffordability.CanUpgrade(
                    DiceLevelManager.Instance != null && DiceLevelManager.Instance.IsMaxLevel(diceType),
                    ownedGold, ownedScroll, cost.goldCost, requiredScroll);

                // 빨간 점 대신 바탕색이 "올릴 수 있다"를 말한다(둘 다 켜면 같은 말을 두 번 한다). 하단 탭 배지는 그대로다.
                if (canUpgradeDot != null)
                    canUpgradeDot.SetActive(false);

                OJ.UI.UpgradeRedDot.Set(ref upgradeRedDot, transform, false);
                canUpgradeNow = canUpgrade && !promotionMode;
                if (bgImage != null && !canUpgradeNow)
                    bgImage.color = baseBgColor;
            }

            PromotionManager promotion = PromotionManager.Instance;
            SetPromoteButton(!promotionMode && promotion != null
                && promotion.CanRegister(diceType, System.DateTime.UtcNow) == OJ.Core.PromotionRegisterResult.Ok);
        }

        private void SetPromoteButton(bool on)
        {
            if (promoteButton != null && promoteButton.gameObject.activeSelf != on)
                promoteButton.gameObject.SetActive(on);
        }

        /// <summary>왼쪽 위 "i"(정보 창)와 오른쪽 위 "승급"(등록 확인 창). 프리팹을 다시 굽지 않으려고 코드로 붙인다.</summary>
        private void BuildCornerButtons()
        {
            if (infoButton != null)
                return;

            TMP_FontAsset font = nameText != null ? nameText.font : null;

            // 칸 그림(bgImage)은 둘레에 투명 여백이 있고 줄끼리 47px 겹친다 — 칸 모서리가 아니라 초록 바탕 안쪽에 앉힌다.
            infoButton = CreateCornerButton("InfoButton", "i", new Vector2(0f, 1f), new Vector2(54f, -56f),
                new Vector2(46f, 46f), new Color(0.10f, 0.14f, 0.30f, 0.92f), 34f, font);
            infoButton.onClick.AddListener(() => onClick?.Invoke(diceType));

            promoteButton = CreateCornerButton("PromoteButton", "승급", new Vector2(1f, 1f), new Vector2(-72f, -54f),
                new Vector2(104f, 52f), new Color(0.95f, 0.62f, 0.16f, 1f), 30f, font);
            promoteButton.onClick.AddListener(() => OJ.DI.GameContainer.UI?.Get<UIPromotionPopup>()?.Open(diceType, Refresh));
            promoteButton.gameObject.SetActive(false);
        }

        private Button CreateCornerButton(string name, string label, Vector2 anchor, Vector2 position, Vector2 size,
            Color color, float fontSize, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            rect.SetAsLastSibling();

            var image = go.GetComponent<Image>();
            image.color = color;
            var result = go.GetComponent<Button>();
            result.targetGraphic = image;

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = go.layer;
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            var text = textGo.GetComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = label;
            return result;
        }

        /// <summary>
        /// 자물쇠 아래에 필요 재화와 해금 조건을 적는다.
        ///
        /// <b>여기서 값을 다시 계산하지 않는다.</b> 가격은 <c>DiceUnlockDatabase</c>,
        /// 재화 종류는 <c>PointManager.ToScrollType</c>, 조건 문구는 <c>DiceUnlockText</c> 가
        /// 정본이다 — 칸이 자기 식을 하나 더 가지면 팝업과 다른 말을 하게 된다.
        /// </summary>
        private void RefreshUnlockInfo()
        {
            DiceUnlockDefinition definition = DiceUnlockDatabaseProvider.Database.Get(diceType);

            if (unlockCostIcon != null || unlockCostText != null)
            {
                PointType currency = DiceOwnershipManager.GetPriceCurrency(diceType);
                int price = definition != null ? definition.price : 0;
                int owned = PointManager.Instance != null ? PointManager.Instance.Get(currency) : 0;

                if (unlockCostIcon != null)
                    unlockCostIcon.sprite = PointRewardUtility.GetPointIcon(currency);

                if (unlockCostText != null)
                    unlockCostText.SetText("{0}/{1}", owned, price);
            }

            if (unlockConditionText != null)
            {
                string sources = DiceUnlockText.DescribeShortSources(definition);
                unlockConditionText.SetText(string.IsNullOrEmpty(sources) ? "재화로만 열림" : sources);
            }
        }

        /// <summary>
        /// 다이스 계열별 바탕색. 100번대(<see cref="DiceType.Tornado"/>·Stun·ArmorBreak·Wind·Time)와
        /// 200번대(<see cref="DiceType.KingNormal"/> 이하 킹 계열)만 지정색을 쓰고,
        /// 기본 원소(0번대)는 프리팹에 찍힌 색을 그대로 둔다(<c>false</c> 반환).
        /// </summary>
        private static bool TryGetBackgroundColor(DiceType type, out Color color)
        {
            int id = (int)type;

            if (id >= (int)DiceType.Tornado && id < (int)DiceType.KingNormal)
            {
                color = new Color32(0x24, 0x43, 0x82, 0xFF);
                return true;
            }

            if (id >= (int)DiceType.KingNormal && id < (int)DiceType.Max)
            {
                color = new Color32(0x62, 0x29, 0x6C, 0xFF);
                return true;
            }

            color = default;
            return false;
        }

        /// <summary>
        /// 레벨업할 수 있으면 그 자리에서 1레벨 올린다(연타 가능). 아니면 정보 창을 연다.
        /// 가이드가 정보 창 순서를 짚는 동안(<see cref="QuickLevelUpSuspended"/>)은 늘 정보 창이다.
        /// </summary>
        private void HandleClick()
        {
            if (!promotionMode && canUpgradeNow && !QuickLevelUpSuspended && DiceLevelManager.Instance != null
                && DiceLevelManager.Instance.TryLevelUp(diceType))
            {
                punchStart = Time.unscaledTime;
                Refresh();
                return;
            }

            onClick?.Invoke(diceType);
        }

    }
}

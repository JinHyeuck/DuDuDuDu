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
        // 레벨업할 수 없는 카드를 누르면 정보 창이 열린다(왼쪽 위 "i" 버튼은 2026-12-10 에 없앴다).
        // 승급 등록이 가능하면 오른쪽 위에 "승급" 버튼이 뜬다.
        private static readonly Color UpgradeGlowColor = new Color32(0x2F, 0x9E, 0x55, 0xFF);

        private Color baseBgColor = Color.white;
        private bool canUpgradeNow;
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

        /// <summary>
        /// 오른쪽 위 "승급"(등록 확인 창). 프리팹을 다시 굽지 않으려고 코드로 붙인다.
        /// 카드가 한 줄 4개용으로 줄어(<c>CardScale</c>) 버튼도 같은 비율로 줄인다.
        /// </summary>
        private void BuildCornerButtons()
        {
            if (promoteButton != null)
                return;

            TMP_FontAsset font = nameText != null ? nameText.font : null;

            promoteButton = CreateCornerButton("PromoteButton", "승급", new Vector2(1f, 1f),
                new Vector2(-72f, -54f) * CardScale, new Vector2(116f, 66f) * CardScale, 30f * CardScale, font);
            promoteButton.onClick.AddListener(() => OJ.DI.GameContainer.UI?.Get<UIPromotionPopup>()?.Open(diceType, Refresh));
            promoteButton.gameObject.SetActive(false);
        }

        /// <summary>카드를 3열용(283.54 폭)에서 4열용(210.8 폭)으로 줄인 비율. 프리팹의 자식 크기·위치에 이미 반영돼 있다.</summary>
        private const float CardScale = 210.8f / 283.54f;

        private Button CreateCornerButton(string name, string label, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, TMP_FontAsset font)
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
            image.sprite = OJ.Bounty.UIBountyUIFactory.LoadSprite("Ingame/Big_Btn_Yellow");
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.6f;
            var result = go.GetComponent<Button>();
            result.targetGraphic = image;

            var textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = go.layer;
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(0f, 5f);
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
            if (!promotionMode && canUpgradeNow && !QuickLevelUpSuspended && DiceLevelManager.Instance != null)
            {
                int before = DiceLevelManager.Instance.GetLevel(diceType);
                if (DiceLevelManager.Instance.TryLevelUp(diceType))
                {
                    punchStart = Time.unscaledTime;
                    Refresh();
                    PlayLevelUpFx(before);
                    return;
                }
            }

            onClick?.Invoke(diceType);
        }

        private void PlayLevelUpFx(int before)
        {
            UIDiceGrowthPage page = GetComponentInParent<UIDiceGrowthPage>();
            if (page == null)
                return;

            UIDiceLevelUpFx.Play((RectTransform)transform, page.FxLayer, page.FxShakeTarget,
                nameText != null ? nameText.font : null,
                LevelUpGains(diceType, before, DiceLevelManager.Instance.GetLevel(diceType)));
        }

        /// <summary>레벨업으로 <b>실제로 바뀐 것</b>만 적는다. 숫자는 정보 창과 같은 공식(1성 기준)에서 나온다.</summary>
        private static System.Collections.Generic.List<string> LevelUpGains(DiceType type, int before, int after)
        {
            var lines = new System.Collections.Generic.List<string>(3);

            int attack = DiceMetaDataProvider.CalculateDamage(type, 1, after) - DiceMetaDataProvider.CalculateDamage(type, 1, before);
            float percent = (DiceMetaDataProvider.GetAttackPercent(type, after) - DiceMetaDataProvider.GetAttackPercent(type, before)) * 100f;
            if (attack > 0)
                lines.Add("공격력 <color=#78FE04>+" + attack + "</color>");
            else if (percent > 0.04f)
                lines.Add("공격력 <color=#78FE04>+" + percent.ToString("0.#") + "%</color>");

            float cooldown = DiceMetaDataProvider.GetBaseCooldown(type)
                * (DiceMetaDataProvider.GetLevelCooldownMultiplier(type, before) - DiceMetaDataProvider.GetLevelCooldownMultiplier(type, after));
            if (cooldown > 0.004f)
                lines.Add("쿨타임 <color=#78FE04>-" + cooldown.ToString("0.##") + "초</color>");

            DiceMetaDataDatabase.DiceMeta meta = DiceMetaDataProvider.GetMeta(type);
            if (meta != null && meta.milestones != null)
            {
                foreach (var milestone in meta.milestones)
                {
                    if (milestone.level > before && milestone.level <= after)
                    {
                        lines.Add("<color=#FFE23F>새 효과!</color>");
                        break;
                    }
                }
            }

            return lines;
        }

    }
}

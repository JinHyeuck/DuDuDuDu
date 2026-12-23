using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.UI;

namespace OJ.Hunting
{
    /// <summary>
    /// 보상 한 칸. 재화든 다이스든 <b>이 칸 하나로 그린다.</b>
    ///
    /// <b>왜 다이스용 칸을 따로 안 만드나.</b> 이 프리팹
    /// (<c>Assets/Prefab/Hunting/UIRewardElement.prefab</c>)은 이미 결과창·스테이지 보상·
    /// 별 보상·스테이지 결과 <b>네 화면이 함께 참조</b>한다. 여기에 능력을 더하면 네 곳이
    /// 한 번에 따라오지만, 새 칸을 만들면 네 화면에 각각 배선을 심어야 하고
    /// 그중 하나를 빠뜨리면 <b>그 화면에서만 다이스가 안 보이는</b> 상태가 된다.
    /// </summary>
    public class UIRewardElement : MonoBehaviour
    {
        /// <summary>
        /// 아이콘 크기 / 칸 그림 크기. <b>모든 보상 화면의 아이콘 크기가 이 값 하나로 정해진다.</b>
        /// 칸 그림은 64px 중 45px 만 보이므로 45/64 가 보이는 프레임의 100% 다(2026-12-23 확정, 71% 는 작아서 물렸다).
        /// 값을 바꾸면 메뉴 "OJ/개발/공용 보상 칸/비율 맞추기" 로 프리팹에 다시 적는다.
        /// </summary>
        public const float IconRatio = 45f / 64f;

        [SerializeField] private Image frameImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text amountText;

        /// <summary>
        /// 아이콘 위에 겹치는 작은 아이콘. <b>이미 가진 다이스가 재화로 돌아온 경우</b>에만 켜진다.
        ///
        /// 환급 재화만 덩그러니 보여 주면 "무엇 때문에 받은 재화인지" 를 알 수 없다.
        /// 그래서 <b>다이스를 딤 처리해 밑에 깔고</b> 그 위에 재화 아이콘을 얹는다 —
        /// "이 다이스 대신 이걸 받았다" 가 그림 하나로 읽힌다.
        /// </summary>
        [SerializeField] private Image overlayIcon;

        /// <summary>이미 가진 다이스를 그릴 때의 색. 흑백에 가깝게 눌러 "이건 못 받았다" 를 말한다.</summary>
        private static readonly Color DimmedColor = new Color(0.42f, 0.42f, 0.46f, 1f);

        /// <summary>그림이 없는 재화의 바탕색. 이름 글자가 읽히는 어두운 판이다.</summary>
        private static readonly Color MissingIconColor = new Color(0.16f, 0.17f, 0.26f, 1f);

        /// <summary>그림이 없는 재화의 이름 글자. 처음 필요할 때 만든다.</summary>
        private TMP_Text fallbackLabel;

        // ── 등장 연출 ────────────────────────────────────────────────

        /// <summary>튀어나오기 시작하는 배율.</summary>
        private const float AppearStartScale = 0.4f;

        private const float AppearDuration = 0.26f;

        /// <summary>수량이 0 에서 목표까지 올라가는 시간(초).</summary>
        private const float CountDuration = 0.34f;

        /// <summary>
        /// 이 수를 넘어야 카운트업을 한다. <b>x1 이 0 에서 1 로 올라가는 것은 우스꽝스럽다</b> —
        /// 숫자가 도는 맛은 자릿수가 있을 때 난다.
        /// </summary>
        private const int MinCountUpAmount = 10;

        private CanvasGroup appearGroup;
        private int appearSequence;

        /// <summary>카운트업이 끝나면 써야 할 최종 문구. 중간에 끊겨도 이 값으로 맞춘다.</summary>
        private int pendingAmount;
        private string pendingFormat;

        /// <summary>아이콘 자리. 창이 닫힐 때 받은 것이 여기서 출발해 쓰는 곳으로 날아간다(<c>RewardHomeFly</c>).</summary>
        public RectTransform IconRect => iconImage != null ? iconImage.rectTransform : transform as RectTransform;

        public void Construct(Image icon, TMP_Text amount)
        {
            iconImage = icon;
            amountText = amount;
        }

        public void Bind(Sprite iconSprite, int amount)
        {
            Bind(iconSprite, amount, "x{0:#,##0}");
        }

        /// <summary>
        /// 재화 한 칸. <b>아이콘이 없는 재화</b>(핀볼 티켓·시너지 티켓은 아직 그림이 없다)는 흰 네모로 나오지 않게
        /// <paramref name="fallbackName"/> 을 어두운 칸 위에 적는다. 그림이 등록되면 저절로 그림이 이긴다.
        /// </summary>
        public void Bind(Sprite iconSprite, int amount, string amountFormat, string fallbackName)
        {
            Bind(iconSprite, amount, amountFormat);

            if (iconSprite != null || string.IsNullOrEmpty(fallbackName) || iconImage == null || amountText == null)
                return;

            iconImage.sprite = null;
            iconImage.color = MissingIconColor;

            if (fallbackLabel == null)
            {
                fallbackLabel = Instantiate(amountText, iconImage.transform);
                fallbackLabel.name = "FallbackName";
                fallbackLabel.raycastTarget = false;
                fallbackLabel.alignment = TextAlignmentOptions.Center;
                fallbackLabel.textWrappingMode = TextWrappingModes.Normal;
                fallbackLabel.enableAutoSizing = true;
                fallbackLabel.fontSizeMin = 14f;
                fallbackLabel.fontSizeMax = 36f;

                RectTransform rect = fallbackLabel.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(6f, 6f);
                rect.offsetMax = new Vector2(-6f, -6f);
            }

            fallbackLabel.gameObject.SetActive(true);
            fallbackLabel.SetText(fallbackName);
        }

        /// <summary>
        /// 재화 한 칸을 한 번에 그린다 — 그림(없으면 이름), 수량, 무작위 다이스 순환, 누르면 설명 창.
        /// <paramref name="info"/> 가 false 면 누름을 받지 않는다: 칸이 <b>수령 버튼 위</b>에 있고 지금 받을 수 있을 때 쓴다.
        /// </summary>
        public void BindPoint(OJ.PointType pointType, int amount, bool info = true)
        {
            Bind(OJ.Point.PointRewardUtility.GetPointIcon(pointType), amount, null,
                OJ.Point.PointRewardUtility.GetPointName(pointType));
            CycleRandom(pointType);
            if (info)
                SetInfo(pointType);
        }

        /// <summary>프레임만 있는 빈 칸.</summary>
        public void BindEmpty()
        {
            ResetVisual();

            if (iconImage != null)
                iconImage.enabled = false;

            SetAmountVisible(false);
            pendingAmount = 0;
            pendingFormat = null;
        }

        /// <summary>프레임 그림과 색. 상태(받을 수 있음·잠김)는 화면이 안다.</summary>
        public void SetFrame(Sprite sprite, Color color)
        {
            if (frameImage == null)
                return;

            frameImage.sprite = sprite;
            frameImage.color = color;
        }

        public void SetFrameColor(Color color)
        {
            if (frameImage != null)
                frameImage.color = color;
        }

        /// <summary>아이콘을 누르는 색(받은 칸). <b>Bind 뒤에</b> 부른다 — Bind 가 되돌린다.</summary>
        public void TintIcon(Color tint)
        {
            if (iconImage != null)
                iconImage.color *= tint;
        }

        /// <summary>수량 자리에 화면이 "완료" 같은 다른 글자를 놓을 때 끈다.</summary>
        public void SetAmountVisible(bool visible)
        {
            if (amountText != null)
                amountText.gameObject.SetActive(visible);
        }

        /// <summary>재화 한 칸. 다이스로 쓰였던 칸이 재사용될 수 있어 <b>상태를 되돌린다.</b></summary>
        public void Bind(Sprite iconSprite, int amount, string amountFormat)
        {
            ResetVisual();

            if (iconImage != null)
                iconImage.sprite = iconSprite;

            if (amountText != null)
            {
                amountText.gameObject.SetActive(true);

                pendingAmount = amount;
                pendingFormat = string.IsNullOrEmpty(amountFormat) ? "x{0:#,##0}" : amountFormat;
                WriteAmount(amount);
            }
        }

        private void WriteAmount(int value)
        {
            if (amountText == null)
                return;

            // TMP 의 SetText(format, 숫자) 는 쉼표 자리를 무시해 "x10000" 이 된다. 문자열로 만들어 넘긴다.
            amountText.SetText(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                string.IsNullOrEmpty(pendingFormat) ? "x{0:#,##0}" : pendingFormat, value));
        }

        /// <summary>
        /// 이 칸을 튀어나오게 한다. <paramref name="delay"/> 만큼 늦게 시작해서
        /// 칸들이 <b>하나씩</b> 나타나게 한다.
        ///
        /// <b>Bind 안에서 하지 않는 이유.</b> 이 칸은 네 화면이 함께 쓰는데, 목록을 채우는
        /// 시점과 창이 열리는 시점이 화면마다 다르다. 창이 스스로 "지금 보여 준다" 고
        /// 말하게 두면 그 차이를 각 화면이 알아서 정한다.
        /// </summary>
        public void PlayAppear(float delay)
        {
            if (!gameObject.activeInHierarchy)
                return;

            AppearAsync(++appearSequence, delay).Forget();
        }

        /// <summary>
        /// 연출을 건너뛰고 최종 상태로 못박는다. 창이 닫히거나 목록이 다시 채워질 때 쓴다.
        /// </summary>
        public void SkipAppear()
        {
            appearSequence++;

            transform.localScale = Vector3.one;

            if (appearGroup != null)
                appearGroup.alpha = 1f;

            WriteAmount(pendingAmount);
        }

        private async UniTaskVoid AppearAsync(int mine, float delay)
        {
            CanvasGroup group = EnsureAppearGroup();

            // 시작 상태를 이 프레임에 세운다. 한 프레임이라도 또렷하게 보이면
            // 칸이 깜빡였다가 다시 나타나는 것처럼 보인다.
            transform.localScale = Vector3.one * AppearStartScale;
            if (group != null)
                group.alpha = 0f;

            bool counts = pendingAmount >= MinCountUpAmount;
            if (counts)
                WriteAmount(0);

            float waited = 0f;
            while (waited < delay)
            {
                await UniTask.Yield(PlayerLoopTiming.Update);
                if (this == null || mine != appearSequence)
                    return;

                waited += Time.unscaledDeltaTime;
            }

            float total = counts ? Mathf.Max(AppearDuration, CountDuration) : AppearDuration;
            float elapsed = 0f;

            while (elapsed < total)
            {
                await UniTask.Yield(PlayerLoopTiming.Update);
                if (this == null || mine != appearSequence)
                    return;

                elapsed += Time.unscaledDeltaTime;

                float pop = Mathf.Clamp01(elapsed / AppearDuration);
                transform.localScale =
                    Vector3.one * Mathf.LerpUnclamped(AppearStartScale, 1f, UIEase.OutBack(pop));

                if (group != null)
                    group.alpha = UIEase.OutQuad(pop);

                if (counts)
                {
                    float c = Mathf.Clamp01(elapsed / CountDuration);
                    // 끝을 향해 느려진다. 마지막 자리가 천천히 맞춰져야 결과가 읽힌다.
                    WriteAmount(Mathf.RoundToInt(pendingAmount * UIEase.OutCubic(c)));
                }
            }

            if (this == null || mine != appearSequence)
                return;

            SkipAppear();
        }

        private CanvasGroup EnsureAppearGroup()
        {
            if (appearGroup != null)
                return appearGroup;

            appearGroup = GetComponent<CanvasGroup>();
            if (appearGroup == null)
                appearGroup = gameObject.AddComponent<CanvasGroup>();

            return appearGroup;
        }

        /// <summary>
        /// 처음 얻은 다이스. 개수는 언제나 하나라 숫자를 적지 않는다 —
        /// "x1" 은 알려 주는 것이 없고 아이콘만 좁힌다.
        /// </summary>
        public void BindDice(Sprite diceSprite)
        {
            ResetVisual();

            if (iconImage != null)
                iconImage.sprite = diceSprite;

            if (amountText != null)
                amountText.gameObject.SetActive(false);

            // 숫자가 없으니 카운트업도 없다. 남아 있던 앞 번 값이 새 다이스 칸에 찍히지
            // 않도록 여기서 지운다.
            pendingAmount = 0;
            pendingFormat = null;
        }

        /// <summary>
        /// 이미 가진 다이스라 재화로 돌아온 경우.
        /// 딤 처리한 다이스 + 그 위의 재화 아이콘 + 아래의 수량.
        /// </summary>
        public void BindDice(Sprite diceSprite, Sprite refundSprite, int refundAmount)
        {
            ResetVisual();

            if (iconImage != null)
            {
                iconImage.sprite = diceSprite;
                iconImage.color = DimmedColor;
            }

            if (overlayIcon != null)
            {
                overlayIcon.sprite = refundSprite;
                overlayIcon.gameObject.SetActive(true);
            }

            if (amountText != null)
            {
                amountText.gameObject.SetActive(true);

                pendingAmount = refundAmount;
                pendingFormat = "x{0:#,##0}";
                WriteAmount(refundAmount);
            }
        }

        /// <summary>
        /// 아직 무엇이 나올지 모르는 "무작위 다이스" 칸이면 후보 다이스 그림을 돌려 보인다. 아니면 아무것도 안 한다.
        /// <see cref="Bind(Sprite, int, string)"/> 뒤에 부른다.
        /// </summary>
        public void CycleRandom(OJ.PointType pointType)
        {
            if (OJ.Point.DiceCopyRewards.IsRandom(pointType))
                OJ.Point.RandomDiceIconCycle.Attach(iconImage, pointType);
        }

        /// <summary>
        /// 칸을 기본 상태로 되돌린다.
        ///
        /// <b>없으면 조용히 틀린다.</b> 이 칸들은 목록에서 <c>Instantiate</c> 후 재사용되므로,
        /// 앞 번에 딤 처리된 칸이 다음 번 재화 보상에 그대로 쓰이면 <b>골드가 회색으로</b> 뜬다.
        /// </summary>
        /// <summary>아이콘을 누르면 그 재화(다이스면 그 다이스)의 설명 창이 뜨게 한다. <b>Bind 뒤에</b> 부른다 — Bind 가 지운다.</summary>
        public void SetInfo(OJ.PointType pointType)
        {
            OJ.Bag.ItemInfoTap.Attach(iconImage, pointType);
        }

        private void ResetVisual()
        {
            if (iconImage != null)
            {
                // 칸은 재사용된다. 보석처럼 재화가 아닌 것을 그릴 때 앞 재화의 설명이 뜨지 않게 뗀다.
                OJ.Bag.ItemInfoTap.Attach(iconImage, default, false);

                iconImage.enabled = true;
                iconImage.color = Color.white;

                // 앞 번에 돌던 그림이 이번 그림을 덮어쓰지 않게 멈춘다.
                if (iconImage.TryGetComponent(out OJ.Point.RandomDiceIconCycle cycle))
                    cycle.enabled = false;
            }

            if (overlayIcon != null)
                overlayIcon.gameObject.SetActive(false);

            if (fallbackLabel != null)
                fallbackLabel.gameObject.SetActive(false);
        }

#if UNITY_EDITOR
        // ── 굽기 ───────────────────────────────────────────────────────

        public const string PrefabPath = "Assets/Prefab/Hunting/UIRewardElement.prefab";

        /// <summary>
        /// 화면 프리팹 안에 이 칸을 <b>프리팹 연결을 유지한 채</b> 넣는다. 화면마다 다른 것은 자리·크기·프레임 그림뿐이고,
        /// 아이콘·수량의 배치는 원본 프리팹을 따라간다.
        /// </summary>
        /// <param name="size">칸 <b>그림</b> 크기. 보이는 프레임은 그 45/64 다.</param>
        public static UIRewardElement CreateNested(
            Transform parent, string name, Sprite frame, float size, Vector2 position)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
                throw new System.InvalidOperationException("[굽기] 공용 보상 칸이 없다: " + PrefabPath);

            var go = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.SetActive(true); // 원본은 목록 견본이라 꺼져 있다.

            var element = go.GetComponent<UIRewardElement>();
            element.frameImage.sprite = frame;
            element.frameImage.raycastTarget = false;

            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = position;

            // Itme_Slot 그림은 오른쪽·아래 여백이 1px 넓다. 그 반만큼 왼쪽 위가 보이는 프레임의 한가운데다.
            element.iconImage.rectTransform.anchoredPosition = new Vector2(-size / 128f, size / 128f);

            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(element.frameImage);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(element.iconImage.rectTransform);
            return element;
        }
#endif
    }
}

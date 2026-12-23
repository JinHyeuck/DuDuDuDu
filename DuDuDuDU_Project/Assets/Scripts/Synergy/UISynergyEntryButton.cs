using OJ.ContentUnlock;
using OJ.Core;
using OJ.DI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OJ.Synergy
{
    /// <summary>
    /// 로비의 시너지 입구. 확정 콘텐츠가 아니라서 탭이 아니라 무한의 탑 입구 같은 버튼 하나로 둔다(사용자 결정 2026-10-28).
    /// 구조는 <c>UITowerEntryButton</c> 과 같다 — 씬에 넣는 일은 에디터 도구(<c>SynergyInstaller</c>)가 하고,
    /// 이 파일은 그 오브젝트가 하는 일만 갖는다.
    /// </summary>
    public class UISynergyEntryButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text titleText;
        /// <summary>계열 순서대로 네 칸. 열린 계열은 그 계열 색, 안 열린 계열은 어둡게.</summary>
        [SerializeField] private Image[] categoryPips;

        private static readonly Color ClosedPipColor = new Color(0.27f, 0.26f, 0.36f, 1f);

        /// <summary>로비 가이드가 "눌렀는가" 를 듣는 버튼.</summary>
        public Button Button => button;

        private void Awake()
        {
            if (button != null)
                button.onClick.AddListener(OnClick);
        }

        private void OnDestroy()
        {
            if (button != null)
                button.onClick.RemoveListener(OnClick);
        }

        private void OnEnable()
        {
            if (SynergyManager.Instance != null)
                SynergyManager.Instance.OnChanged += Refresh;
            if (ContentUnlockManager.Instance != null)
                ContentUnlockManager.Instance.OnChanged += Refresh;

            Refresh();
        }

        private void OnDisable()
        {
            if (SynergyManager.Instance != null)
                SynergyManager.Instance.OnChanged -= Refresh;
            if (ContentUnlockManager.Instance != null)
                ContentUnlockManager.Instance.OnChanged -= Refresh;
        }

        /// <summary>첫 판에서 지기 전에는 입구를 보이지도 눌리지도 않게 한다(사용자 지시 2026-10-29).</summary>
        private void ApplyLock()
        {
            bool open = ContentUnlockManager.Instance == null || ContentUnlockManager.Instance.Defeated;
            CanvasGroup group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                if (open)
                    return;

                group = gameObject.AddComponent<CanvasGroup>();
            }

            group.alpha = open ? 1f : 0f;
            group.interactable = open;
            group.blocksRaycasts = open;
        }

        private void Refresh()
        {
            ApplyLock();

            if (titleText != null)
                titleText.SetText("시너지");

            SynergyManager manager = SynergyManager.Instance;
            if (categoryPips == null || manager == null)
                return;

            for (int c = 0; c < categoryPips.Length && c < SynergyRules.CategoryCount; c++)
            {
                var category = (SynergyCategory)c;
                if (categoryPips[c] != null)
                    categoryPips[c].color = manager.IsOpen(category) ? UISynergyHud.CategoryColor(category) : ClosedPipColor;
            }
        }

        private void OnClick()
        {
            UISynergyDialog dialog = GameContainer.UI?.Get<UISynergyDialog>();
            if (dialog == null)
            {
                Debug.LogError("[시너지] 시너지 창을 열지 못했다. OJ/개발/시너지/설치 를 돌렸는지 볼 것.");
                return;
            }

            dialog.Enter();
        }

        // ──────────────────────────────────────────────────────────────
        // 에디터 설치 전용.
        // ──────────────────────────────────────────────────────────────

        // 왼쪽 아이콘 줄(멤버십·특별한 7일)과 같은 칸 크기.
        public const float Width = 160f;
        public const float Height = 160f;

        /// <summary>에디터 설치 전용. <c>SynergyInstaller</c> 가 부른다.</summary>
        public static UISynergyEntryButton Create(Transform parent, TMP_FontAsset font)
        {
            var go = new GameObject("UISynergyEntryButton", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            Image background = go.AddComponent<Image>();
            background.color = new Color(0.5f, 0.3f, 0.75f, 0.95f);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(Width, Height);

            var entry = go.AddComponent<UISynergyEntryButton>();
            entry.button = go.AddComponent<Button>();
            entry.button.targetGraphic = background;

            entry.titleText = CreateText("Title", go.transform, "시너지", 30f, Color.white, font, new Vector2(0f, -40f), new Vector2(Width - 12f, 42f));

            // 그림과 계열 칸의 정확한 자리는 로비 시안 도구(LobbyReskinInstaller)가 맞춘다.
            CreateImage(IconName, go.transform, new Vector2(0f, 20f), new Vector2(128f, 128f)).sprite = SynergyArt.Icon(SynergyCategory.Unified);
            entry.categoryPips = new Image[SynergyRules.CategoryCount];
            for (int i = 0; i < entry.categoryPips.Length; i++)
                entry.categoryPips[i] = CreateImage(PipName(i), go.transform, new Vector2((i - 1.5f) * 30f, -92f), new Vector2(24f, 24f));

            return entry;
        }

        public const string IconName = "Icon";

        public static string PipName(int index) => "Pip" + index;

        /// <summary>에디터 전용. 구운 칸 네 개를 연결한다.</summary>
        public void SetCategoryPips(Image[] pips) => categoryPips = pips;

        private static Image CreateImage(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            return image;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, Color color,
            TMP_FontAsset font, Vector2 position, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            if (font != null)
                label.font = font;
            label.raycastTarget = false;

            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = box;
            rect.anchoredPosition = position;
            return label;
        }
    }
}

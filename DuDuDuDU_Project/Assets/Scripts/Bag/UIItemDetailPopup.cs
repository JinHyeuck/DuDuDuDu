using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Point;
using OJ.UI;

namespace OJ.Bag
{
    /// <summary>
    /// 가방에서 재화 한 칸을 눌렀을 때 뜨는 작은 설명 창. 이름·그림·보유량·한 줄 설명.
    ///
    /// <b>가방과 별개의 창이다.</b> 가방 안에 끼워 넣으면 백키가 가방째 닫혀 버린다 —
    /// 따로 두면 백키 스택에 가방 위로 쌓여서 이 창만 먼저 닫힌다.
    /// </summary>
    public sealed class UIItemDetailPopup : DialogBase
    {
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private TMP_Text descriptionText;

        protected override void OnLoad()
        {
            UseBackBtn = true;
        }

        public void Open(PointType type)
        {
            Sprite sprite = PointRewardUtility.GetPointIcon(type);
            if (icon != null)
            {
                icon.sprite = sprite;
                icon.enabled = sprite != null;
            }

            if (nameText != null)
                nameText.text = PointRewardUtility.GetPointName(type);

            if (amountText != null)
            {
                int amount = PointManager.Instance != null ? PointManager.Instance.Get(type) : 0;
                amountText.text = "보유한 수량 : " + amount;
            }

            if (descriptionText != null)
                descriptionText.text = PointRewardUtility.GetPointDescription(type);

            // 선택권만 여기서 쓴다 — 쓰는 화면(카피 선택상자)으로 바로 잇는다. 다른 재화는 버튼이 없다.
            SetUseButton(type == PointType.SelectTicket);

            Enter();
        }

        private Button useButton;

        /// <summary>
        /// "사용" 버튼. 프리팹을 다시 굽지 않으려고 처음 필요할 때 코드로 만든다(설명 글 바로 아래).
        /// </summary>
        private void SetUseButton(bool on)
        {
            if (useButton == null)
            {
                if (!on || descriptionText == null)
                    return;

                RectTransform desc = descriptionText.rectTransform;
                var go = new GameObject("UseButton", typeof(RectTransform), typeof(Image), typeof(Button));
                go.layer = desc.gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(desc.parent, false);
                rect.anchorMin = desc.anchorMin;
                rect.anchorMax = desc.anchorMax;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(300f, 96f);
                rect.anchoredPosition = desc.anchoredPosition + new Vector2(0f, -(desc.rect.height * 0.5f + 70f));

                var back = go.GetComponent<Image>();
                back.color = new Color(0.24f, 0.62f, 0.34f, 1f);
                useButton = go.GetComponent<Button>();
                useButton.targetGraphic = back;
                useButton.onClick.AddListener(OnClickUse);

                var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelGo.layer = go.layer;
                var labelRect = (RectTransform)labelGo.transform;
                labelRect.SetParent(rect, false);
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
                var label = labelGo.GetComponent<TextMeshProUGUI>();
                label.font = descriptionText.font;
                label.fontSize = 38f;
                label.alignment = TextAlignmentOptions.Center;
                label.color = Color.white;
                label.raycastTarget = false;
                label.text = "사용";
            }

            useButton.gameObject.SetActive(on);
            useButton.interactable = PointManager.Instance == null || PointManager.Instance.Get(PointType.SelectTicket) > 0;
        }

        private void OnClickUse()
        {
            OJ.Dice.UIDiceCopySelectDialog dialog = OJ.DI.GameContainer.UI?.Get<OJ.Dice.UIDiceCopySelectDialog>();
            if (dialog != null)
                dialog.Open();
        }
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Bounty;
using OJ.Point;
using OJ.UI;

namespace OJ.Pinball
{
    /// <summary>
    /// 핀볼 보상 핀·칸을 눌렀을 때 뜨는 안내 창(2026-12-01 사용자 요청). 맞을/떨어질 확률, 필요 적중, 보상 줄(아이콘 + 이름·수량·확률).
    ///
    /// 모양은 다른 팝업(<c>UISoulBonusDialog</c>·행운 주사위 확률창)과 같은 킷을 쓴다 — 판은 <c>Ui_Popup_Bg</c>,
    /// 확인 버튼은 <c>Big_Btn_Yellow</c>, 바깥을 누르거나 백키로도 닫힌다. 범용 확인 창(색 사각형)을 빌려 쓰던 것을 바꿨다.
    /// 틀은 <see cref="Create"/> 로 굽고(<c>PinballInfoPopupPrefabBaker</c>), 줄 내용만 열 때 채운다.
    /// </summary>
    public sealed class UIPinballInfoPopup : DialogBase
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text headerText;
        [SerializeField] private Button confirmButton;
        [SerializeField] private List<Image> rowIcons = new List<Image>();
        [SerializeField] private List<TMP_Text> rowNames = new List<TMP_Text>();
        [SerializeField] private List<TMP_Text> rowValues = new List<TMP_Text>();

        /// <summary>보상 줄 하나. <see cref="Value"/> 는 "확정" / "60%" 같은 오른쪽 글자(서식 태그 가능).</summary>
        public readonly struct Row
        {
            public Row(IReadOnlyList<PointType> iconTypes, string name, string value)
            {
                IconTypes = iconTypes;
                Name = name;
                Value = value;
            }

            public IReadOnlyList<PointType> IconTypes { get; }
            public string Name { get; }
            public string Value { get; }
        }

        public const int MaxRows = 4;

        protected override void OnLoad()
        {
            UseBackBtn = true;
            if (confirmButton != null)
                confirmButton.onClick.AddListener(Exit);
        }

        public void Open(string title, string header, IReadOnlyList<Row> rows)
        {
            if (titleText != null)
                titleText.SetText(title);
            if (headerText != null)
                headerText.SetText(header);

            for (int i = 0; i < rowNames.Count; i++)
            {
                bool on = rows != null && i < rows.Count;
                Transform rowRoot = rowNames[i].transform.parent;
                rowRoot.gameObject.SetActive(on);
                if (!on)
                    continue;

                Row row = rows[i];
                Image icon = i < rowIcons.Count ? rowIcons[i] : null;
                bool hasIcon = icon != null && RandomDiceIconCycle.Attach(icon, row.IconTypes);
                if (icon != null)
                {
                    icon.enabled = hasIcon;
                    OJ.Bag.ItemInfoTap.Attach(icon, hasIcon ? row.IconTypes[0] : default, hasIcon);
                    icon.rectTransform.sizeDelta = Vector2.one * RowIconSize * SpriteVisibleScale.Of(icon.sprite);
                }

                rowNames[i].SetText(row.Name);
                rowValues[i].SetText(row.Value);
            }

            FitToRows(rows != null ? Mathf.Min(rows.Count, rowNames.Count) : 0);
            transform.SetAsLastSibling();
            Enter();
        }

        /// <summary>
        /// 줄 수만큼 판 높이를 맞춘다 — 보상이 1~2줄인 핀에서 판 아래가 텅 비어 보이지 않게. 굽기 때의 배치(<see cref="Create"/>)를
        /// 같은 식으로 다시 앉힌다: 제목·머리말은 위에서, 줄은 머리말 아래로, 확인 버튼은 아래에서.
        /// </summary>
        private void FitToRows(int rowCount)
        {
            RectTransform panel = titleText != null ? titleText.rectTransform.parent as RectTransform : null;
            if (panel == null)
                return;

            float visibleHeight = HeaderBlock + rowCount * RowHeight + FooterBlock;
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, visibleHeight + 24f);
            float top = visibleHeight / 2f;

            titleText.rectTransform.anchoredPosition = new Vector2(0f, top - 60f);
            if (headerText != null)
                headerText.rectTransform.anchoredPosition = new Vector2(0f, top - 162f);

            for (int i = 0; i < rowNames.Count; i++)
            {
                var row = (RectTransform)rowNames[i].transform.parent;
                row.anchoredPosition = new Vector2(0f, top - 250f - i * RowHeight);
            }

            if (confirmButton != null)
                ((RectTransform)confirmButton.transform).anchoredPosition = new Vector2(0f, -top + 80f);
        }

        /// <summary>판 위쪽(제목+머리말)과 아래쪽(버튼) 몫. 첫 줄 중심이 위에서 250, 버튼 중심이 아래에서 80.</summary>
        private const float HeaderBlock = 250f - RowHeight * 0.5f + 20f;
        private const float FooterBlock = 170f;

        // ── 굽기 (에디터 전용) ───────────────────────────────────────────

        private static readonly Vector2 PanelVisible = new Vector2(820f, 760f);
        private static readonly Color Gold = new Color(1f, 0.92f, 0.4f, 1f);
        private static readonly Color RowColor = new Color(0f, 0f, 0f, 0.28f);
        private const float RowHeight = 92f;
        private const float RowIconSize = 72f;

        public static UIPinballInfoPopup Create(Transform parent, TMP_FontAsset font)
        {
            GameObject root = UIBountyUIFactory.CreateRect("UIPinballInfoPopup", parent);
            UIBountyUIFactory.Stretch(root.GetComponent<RectTransform>());

            GameObject view = UIBountyUIFactory.CreateRect("DialogView", root.transform);
            UIBountyUIFactory.Stretch(view.GetComponent<RectTransform>());

            var dialog = root.AddComponent<UIPinballInfoPopup>();
            dialog.dialogView = view;
            dialog.UseBackBtn = true;

            // 어두운 막. 바깥을 누르면 닫힌다(안내 창이라 꼭 확인을 누르게 할 이유가 없다).
            Image blocker = UIBountyUIFactory.CreateImage("Blocker", view.transform, new Color(0f, 0f, 0f, 0.6f));
            UIBountyUIFactory.Stretch(blocker.rectTransform);
            blocker.raycastTarget = true;
            var outside = blocker.gameObject.AddComponent<Button>();
            outside.targetGraphic = blocker;
            outside.transition = Selectable.Transition.None;
            dialog.AddExitButton(outside);

            Image panelImage = UIBountyUIFactory.CreateSprite("Panel", view.transform,
                UIBountyUIFactory.LoadSprite("Upgrade/Ui_Popup_Bg"), 4f,
                PanelVisible + new Vector2(24f, 24f), Vector2.zero, true);
            panelImage.raycastTarget = true;
            RectTransform panel = panelImage.rectTransform;
            float top = PanelVisible.y / 2f;

            dialog.titleText = UIBountyUIFactory.CreateText("Title", panel, "보상 핀", 52f,
                TextAlignmentOptions.Center, Gold, font);
            UIBountyUIFactory.SetRect(dialog.titleText.rectTransform, new Vector2(PanelVisible.x - 60f, 70f), new Vector2(0f, top - 60f));

            dialog.headerText = UIBountyUIFactory.CreateText("Header", panel, string.Empty, 32f,
                TextAlignmentOptions.Center, Color.white, font);
            UIBountyUIFactory.SetRect(dialog.headerText.rectTransform, new Vector2(PanelVisible.x - 60f, 124f), new Vector2(0f, top - 162f));

            float firstRowY = top - 250f;
            for (int i = 0; i < MaxRows; i++)
            {
                Image row = UIBountyUIFactory.CreateImage("Row" + i, panel, RowColor);
                row.raycastTarget = false;
                UIBountyUIFactory.SetRect(row.rectTransform, new Vector2(PanelVisible.x - 80f, RowHeight - 10f), new Vector2(0f, firstRowY - i * RowHeight));
                float left = -(PanelVisible.x - 80f) * 0.5f;

                Image icon = UIBountyUIFactory.CreateImage("Icon", row.transform, Color.white);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                UIBountyUIFactory.SetRect(icon.rectTransform, new Vector2(RowIconSize, RowIconSize), new Vector2(left + 60f, 0f));
                dialog.rowIcons.Add(icon);

                TMP_Text name = UIBountyUIFactory.CreateText("Name", row.transform, string.Empty, 32f,
                    TextAlignmentOptions.MidlineLeft, Color.white, font);
                UIBountyUIFactory.SetRect(name.rectTransform, new Vector2(420f, RowHeight - 10f), new Vector2(left + 120f + 210f, 0f));
                dialog.rowNames.Add(name);

                TMP_Text value = UIBountyUIFactory.CreateText("Value", row.transform, string.Empty, 32f,
                    TextAlignmentOptions.MidlineRight, Gold, font);
                UIBountyUIFactory.SetRect(value.rectTransform, new Vector2(180f, RowHeight - 10f), new Vector2(-left - 110f, 0f));
                dialog.rowValues.Add(value);
            }

            // 확인 버튼: 킷 노란 버튼(32², x3).
            Image button = UIBountyUIFactory.CreateSprite("ConfirmButton", panel,
                UIBountyUIFactory.LoadSprite("Ingame/Big_Btn_Yellow"), 3f,
                new Vector2(300f, 100f) + new Vector2(24f, 24f), new Vector2(0f, -top + 80f), true);
            button.raycastTarget = true;
            dialog.confirmButton = button.gameObject.AddComponent<Button>();
            dialog.confirmButton.targetGraphic = button;
            TMP_Text label = UIBountyUIFactory.CreateText("Label", button.transform, "확인", 44f,
                TextAlignmentOptions.Center, Color.white, font);
            UIBountyUIFactory.SetRect(label.rectTransform, new Vector2(300f, 90f), new Vector2(0f, 6f));

            return dialog;
        }
    }
}

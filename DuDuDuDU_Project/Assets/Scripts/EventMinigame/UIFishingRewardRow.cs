using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OJ.Hunting;
using OJ.Mission;
using OJ.Point;

namespace OJ.EventMinigame
{
    /// <summary>
    /// 낚시 보상 판의 한 줄(아트 시안 <c>Event_Fish_Reward</c>): 점수 머리띠 + 재화 칸 최대 5개 + 받기 버튼.
    /// 좌표는 시안 PSD(<c>Art/0PSD/낚시.psd</c>)의 줄 상자(817x227) 기준이다.
    /// </summary>
    public sealed class UIFishingRewardRow : MonoBehaviour
    {
        public const int SlotCount = 5;
        public static readonly Vector2 RowSize = new Vector2(817f, 227f);
        public const float Spacing = 20f;

        [SerializeField] private TMP_Text headerText;
        [SerializeField] private UIRewardElement[] cells;
        [SerializeField] private Button claimButton;
        [SerializeField] private TMP_Text doneText;

        private Action onClaim;

        private void Awake()
        {
            if (claimButton != null)
                claimButton.onClick.AddListener(OnClaimClicked);
        }

        private void OnDestroy()
        {
            if (claimButton != null)
                claimButton.onClick.RemoveListener(OnClaimClicked);
        }

        private void OnClaimClicked()
        {
            if (onClaim != null)
                onClaim();
        }

        /// <summary>
        /// 받을 수 있으면 노란 "받기", 이미 받았으면 "받음", 아직 못 넘었으면 꺼진 "받기".
        /// 그림이 없는 재화(시너지 티켓)는 칸에 이름을 적는다.
        /// </summary>
        public void Bind(string header, IReadOnlyList<PointRewardEntry> rewards, UIEventMilestoneRow.RowState state,
            Action onClaimClick)
        {
            headerText.text = header;
            onClaim = onClaimClick;

            for (int i = 0; i < cells.Length; i++)
            {
                bool used = rewards != null && i < rewards.Count;
                cells[i].gameObject.SetActive(used);
                if (used)
                    cells[i].BindPoint(rewards[i].PointType, rewards[i].Amount);
            }

            bool reached = state == UIEventMilestoneRow.RowState.Reached;
            doneText.gameObject.SetActive(reached);
            claimButton.gameObject.SetActive(!reached);
            claimButton.interactable = state == UIEventMilestoneRow.RowState.Claimable;
        }

        // ── 굽기 ───────────────────────────────────────────────────────

        public static UIFishingRewardRow Create(Transform parent, TMP_FontAsset font)
        {
            GameObject root = UIMissionUIFactory.CreateRect("FishingRewardRow", parent);
            UIMissionUIFactory.SetRect(root.GetComponent<RectTransform>(), RowSize, Vector2.zero);

            var row = root.AddComponent<UIFishingRewardRow>();
            UIEventMinigameFactory.Box(root.transform, "Back", UIEventMinigameFactory.SmallBox, 4f,
                RowSize, Vector2.zero, UIMissionUIFactory.Hex(0x45465f));

            // 목록(VerticalLayoutGroup)이 폭을 늘리므로, 안의 것은 모두 줄 가운데 기준으로 놓는다.
            Image band = UIEventMinigameFactory.Box(root.transform, "Header", UIEventMinigameFactory.SmallBox, 2f,
                new Vector2(793f, 65f), new Vector2(0f, 72f), UIMissionUIFactory.Hex(0x2d2d3d));

            row.headerText = UIMissionUIFactory.CreateText(
                "Threshold", band.transform, string.Empty, 35f, TextAlignmentOptions.MidlineLeft,
                UIMissionUIFactory.Hex(0xffde00), font);
            UIMissionUIFactory.SetRect(row.headerText.rectTransform, new Vector2(740f, 50f), new Vector2(3f, 0f));

            // 칸 그림(64 캔버스 중 45 가 그림)이 화면에서 104 가 되게.
            row.cells = new UIRewardElement[SlotCount];
            for (int i = 0; i < SlotCount; i++)
                row.cells[i] = UIMissionUIFactory.RewardCell(root.transform, "RewardCell" + i,
                    UIEventMinigameFactory.SlotGrey, 148f, new Vector2(-344f + i * 115f, -32f));

            // 시안의 "버튼 2배": 보이는 190x106 = 그림 여백(좌우 4, 위 6, 아래 2)을 더한 206x122.
            row.claimButton = UIEventMinigameFactory.KitButton(
                root.transform, "ClaimButton", "받기", EventButtonKind.Primary,
                new Vector2(206f, 122f), new Vector2(290f, -30f), 30f, font);
            row.claimButton.GetComponent<Image>().pixelsPerUnitMultiplier = 0.5f;

            row.doneText = UIMissionUIFactory.CreateText(
                "Done", root.transform, "받음", 30f, TextAlignmentOptions.Center, UIEventMinigameFactory.MutedText, font);
            UIMissionUIFactory.SetRect(row.doneText.rectTransform, new Vector2(190f, 60f), new Vector2(290f, -34f));

            return row;
        }
    }
}

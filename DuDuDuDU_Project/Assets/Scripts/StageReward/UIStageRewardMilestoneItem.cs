using System;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace OJ.StageReward
{
    [RequireComponent(typeof(CanvasGroup))]
    public class UIStageRewardMilestoneItem : MonoBehaviour
    {
        [Header("Labels")]
        [FormerlySerializedAs("chapterText")]
        [SerializeField] private TMP_Text stageText;
        [SerializeField] private TMP_Text requirementText;

        [Header("State")]
        [SerializeField] private GameObject selectedRoot;
        [SerializeField] private GameObject redDot;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private float unselectedScale = 0.82f;
        [SerializeField, Range(0f, 1f)] private float selectedAlpha = 1f;
        [SerializeField, Range(0f, 1f)] private float unselectedAlpha = 0.65f;
        [SerializeField] private float lockedAlpha = 0.58f;

        [Header("Input")]
        [SerializeField] private Button selectButton;

        private Action<UIStageRewardMilestoneItem> onSelected;
        private StageRewardMilestone milestone;

        public StageRewardMilestone Milestone => milestone;

        /// <summary>가운데가 아닐 때의 투명도. 넘기는 동안 <see cref="SetFocus"/> 가 이 값과 가운데 값 사이를 오간다.</summary>
        private float sideAlpha = 1f;

        /// <summary>가운데에 얼마나 가까운가(0~1). 손가락을 따라 움직이는 동안 크기와 투명도를 이어 준다.</summary>
        public void SetFocus(float focus)
        {
            transform.localScale = Vector3.one * Mathf.Lerp(Mathf.Max(0.1f, unselectedScale), 1f, focus);
            if (canvasGroup != null)
                canvasGroup.alpha = Mathf.Lerp(sideAlpha, milestone != null ? selectedAlpha : sideAlpha, focus);
        }

        private void Awake()
        {
            ResolveReferences();

            if (selectButton != null)
                selectButton.onClick.AddListener(HandleSelectClicked);
        }

        private void Reset()
        {
            ResolveReferences();
        }

        private void OnValidate()
        {
            ResolveReferences();
        }

        private void OnDestroy()
        {
            if (selectButton != null)
                selectButton.onClick.RemoveListener(HandleSelectClicked);
        }

        public void Bind(
            StageRewardMilestone nextMilestone,
            StageRewardState state,
            bool isSelected,
            Action<UIStageRewardMilestoneItem> selectedCallback)
        {
            milestone = nextMilestone;
            onSelected = selectedCallback;

            if (milestone == null)
                return;

            if (stageText != null)
                stageText.SetText("Stage{0}", Mathf.Max(1, milestone.stageIndex));

            if (requirementText != null)
                requirementText.SetText(milestone.ShortRequirementText);

            if (selectedRoot != null && selectedRoot != gameObject)
                selectedRoot.SetActive(isSelected);
            if (redDot != null)
                redDot.SetActive(state == StageRewardState.Claimable);

            sideAlpha = state == StageRewardState.Locked ? Mathf.Min(unselectedAlpha, lockedAlpha) : unselectedAlpha;
            SetFocus(isSelected ? 1f : 0f);

            if (canvasGroup != null)
            {
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
        }

        public void BindEmpty()
        {
            milestone = null;
            onSelected = null;

            gameObject.SetActive(true);

            if (stageText != null)
                stageText.SetText(string.Empty);

            if (requirementText != null)
                requirementText.SetText(string.Empty);

            if (selectedRoot != null && selectedRoot != gameObject)
                selectedRoot.SetActive(false);

            if (redDot != null)
                redDot.SetActive(false);

            sideAlpha = unselectedAlpha;
            SetFocus(0f);

            if (canvasGroup != null)
            {
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
        }

        private void HandleSelectClicked()
        {
            onSelected?.Invoke(this);
        }

        private void ResolveReferences()
        {
            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();
        }
    }
}

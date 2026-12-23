using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using OJ.Hunting;

namespace OJ.EditorTools
{
    /// <summary>
    /// 공용 보상 칸(<see cref="UIRewardElement"/>)의 배치를 <b>비율로</b> 적는다.
    ///
    /// 화면마다 칸 크기가 다르므로(104 ~ 180) 고정 여백으로 두면 작은 칸에서 아이콘만 쪼그라든다.
    /// 여기를 고쳐 다시 돌리면 이 칸을 쓰는 모든 화면이 함께 바뀐다.
    /// </summary>
    public static class RewardCellPrefabTool
    {
        [MenuItem("OJ/개발/공용 보상 칸/비율 맞추기")]
        private static void Apply()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(UIRewardElement.PrefabPath);
            try
            {
                var so = new SerializedObject(root.GetComponent<UIRewardElement>());
                so.FindProperty("frameImage").objectReferenceValue = root.GetComponent<Image>();
                so.ApplyModifiedPropertiesWithoutUndo();

                Center(root.transform.Find("Icon"), UIRewardElement.IconRatio);
                // 이미 가진 다이스 위에 얹는 환급 아이콘. 밑의 다이스가 보이게 조금 작다.
                Center(root.transform.Find("OverlayIcon"), UIRewardElement.IconRatio * 0.65f);

                // 수량 — 보이는 프레임의 아래쪽 안. 자릿수가 데이터에 달려 자동 축소를 건다.
                var amount = root.transform.Find("AmountText").GetComponent<TMP_Text>();
                SetAnchors(amount.rectTransform, new Vector2(0.172f, 0.208f), new Vector2(0.828f, 0.438f));
                amount.alignment = TextAlignmentOptions.Center;
                amount.textWrappingMode = TextWrappingModes.NoWrap;
                amount.enableAutoSizing = true;
                amount.fontSizeMin = 12f;
                amount.fontSizeMax = 45f;
                amount.transform.SetAsLastSibling();

                PrefabUtility.SaveAsPrefabAsset(root, UIRewardElement.PrefabPath, out bool ok);
                if (ok)
                    Debug.Log("[공용 보상 칸] 비율을 맞췄다: " + UIRewardElement.PrefabPath);
                else
                    Debug.LogError("[공용 보상 칸] 저장에 실패했다: " + UIRewardElement.PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void Center(Transform target, float ratio)
        {
            SetAnchors((RectTransform)target,
                Vector2.one * (0.5f - ratio * 0.5f), Vector2.one * (0.5f + ratio * 0.5f));
        }

        private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
        }
    }
}

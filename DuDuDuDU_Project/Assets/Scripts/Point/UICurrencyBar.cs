using System.Collections.Generic;
using UnityEngine;

namespace OJ.Point
{
    /// <summary>
    /// 화면 위쪽의 재화 줄. <b>그 화면에서 실제로 쓰는 재화만</b> 왼쪽부터 늘어놓는다.
    /// 로비 HUD·핀볼·시너지가 같은 칸(<see cref="UIPointItem"/>)을 쓴다 — 화면마다 칸을 따로 그리지 않는다.
    ///
    /// <b>안 쓰는 칸은 지우거나 바꿔 끼우지 않고 꺼 둔다.</b> 보상이 날아가는 연출(<c>RewardHomeFly</c>)이
    /// 꺼진 골드·젬·고기 칸을 본떠 세우기 때문이다. 칸의 재화를 바꾸면 그 목적지가 사라진다.
    /// </summary>
    public class UICurrencyBar : MonoBehaviour
    {
        [SerializeField] private UIPointItem itemPrefab;

        [Tooltip("처음에 보일 재화. 로비처럼 탭마다 바뀌는 곳은 Show 가 덮는다.")]
        [SerializeField] private List<PointType> types = new List<PointType>();

        [Tooltip("첫 칸의 자리.")]
        [SerializeField] private Vector2 origin;

        [Tooltip("칸 사이 간격(칸 가운데에서 다음 칸 가운데까지).")]
        [SerializeField] private float spacing = 221f;

        private readonly List<UIPointItem> items = new List<UIPointItem>();
        private bool collected;

        /// <summary>코드로 화면을 만드는 곳이 쓴다. 자리는 돌려받은 뒤에 정한다.</summary>
        public static UICurrencyBar Create(Transform parent, UIPointItem prefab, params PointType[] show)
        {
            var go = new GameObject("CurrencyBar", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = Vector2.zero;

            UICurrencyBar bar = go.AddComponent<UICurrencyBar>();
            bar.itemPrefab = prefab;
            bar.Show(show);
            return bar;
        }

        private void Awake()
        {
            if (types.Count > 0)
                Show(types);
        }

        public void Show(IReadOnlyList<PointType> show)
        {
            Collect();

            for (int i = 0; i < items.Count; i++)
            {
                if (IndexOf(show, items[i].pointType) < 0)
                    items[i].gameObject.SetActive(false);
            }

            for (int i = 0; i < show.Count; i++)
            {
                UIPointItem item = ItemOf(show[i]);
                if (item == null)
                    continue;

                ((RectTransform)item.transform).anchoredPosition = origin + new Vector2(spacing * i, 0f);
                item.gameObject.SetActive(true);
            }
        }

        /// <summary>씬에 미리 놓인 칸을 거둔다. 만든 칸도 자식이라 한 번만 센다.</summary>
        private void Collect()
        {
            if (collected)
                return;

            collected = true;
            GetComponentsInChildren(true, items);
        }

        private UIPointItem ItemOf(PointType type)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].pointType == type)
                    return items[i];
            }

            if (itemPrefab == null)
            {
                Debug.LogError("[재화 줄] 칸 프리팹이 비어 있어 " + type + " 칸을 만들지 못했다: " + name, this);
                return null;
            }

            UIPointItem item = Instantiate(itemPrefab, transform);
            item.name = "UIPointItem_" + type;
            item.pointType = type;
            item.RefreshAll();
            items.Add(item);
            return item;
        }

        private static int IndexOf(IReadOnlyList<PointType> list, PointType type)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == type)
                    return i;
            }

            return -1;
        }
    }
}

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using OJ.DI;

namespace OJ.Bag
{
    /// <summary>
    /// 재화·다이스 아이콘을 누르면 설명 창(<see cref="UIItemDetailPopup"/>)을 띄운다. 어느 화면이든
    /// 아이콘을 그린 뒤 <see cref="Attach"/> 한 줄이면 된다.
    ///
    /// <b>Button 이 아니라 클릭만 받는다.</b> Button 을 붙이면 눌림색이 아이콘에 곱해지고, 드래그는 받지 않으므로
    /// 목록 스크롤은 그대로 부모로 올라간다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemInfoTap : MonoBehaviour, IPointerClickHandler
    {
        private PointType type;

        /// <summary>
        /// <paramref name="on"/> 이 false 면 뗀다 — 아이콘이 <b>수령 버튼 위</b>에 있고 지금 받을 수 있을 때처럼,
        /// 누름이 버튼으로 가야 하는 자리에서 쓴다.
        /// </summary>
        public static void Attach(Graphic icon, PointType type, bool on = true)
        {
            if (icon == null)
                return;

            icon.TryGetComponent(out ItemInfoTap tap);
            if (!on)
            {
                if (tap == null)
                    return;

                tap.enabled = false;
                icon.raycastTarget = false;
                return;
            }

            if (tap == null)
                tap = icon.gameObject.AddComponent<ItemInfoTap>();

            tap.type = type;
            tap.enabled = true;
            icon.raycastTarget = true;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            Show(type);
        }

        public static void Show(PointType type)
        {
            UIItemDetailPopup popup = GameContainer.UI?.Get<UIItemDetailPopup>();
            if (popup == null)
            {
                Debug.LogError("[재화 설명] 창을 열지 못했다. DialogCatalog 에 등재됐는지 확인할 것.");
                return;
            }

            popup.Open(type);
        }
    }
}

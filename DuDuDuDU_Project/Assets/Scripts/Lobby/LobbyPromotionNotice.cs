using OJ.Dice;
using OJ.DI;
using OJ.UI;
using UnityEngine;

namespace OJ.Lobby
{
    /// <summary>
    /// 승급이 끝났을 때 로비에서 알려 주는 창. 승급은 미션을 다 채우는 순간 저절로 끝나서(<see cref="PromotionManager"/>)
    /// 알림이 없으면 유저가 모르고 지나간다.
    ///
    /// 미션은 전투 중(처치·스테이지)에 끝나는 일이 많다. 그때는 <see cref="PromotionManager.TakePendingPromotion"/> 에
    /// 쌓여 있다가 로비가 열릴 때(<c>Start</c>) 뜨고, 로비에 있는 동안 끝나면(이벤트 미니게임 재화 등) 바로 뜬다.
    /// 여러 개가 쌓였으면 확인을 누를 때마다 다음 것을 띄운다. 환급 알림(<see cref="LobbyRefundNotice"/>)과 같은 방식으로
    /// <c>LobbySceneController.Awake</c> 가 코드로 붙인다.
    /// </summary>
    public sealed class LobbyPromotionNotice : MonoBehaviour
    {
        private void Start()
        {
            PromotionManager manager = PromotionManager.Instance;
            if (manager == null)
                return;

            manager.OnPromoted += OnPromoted;
            ShowNext();
        }

        private void OnDestroy()
        {
            PromotionManager manager = PromotionManager.Instance;
            if (manager != null)
                manager.OnPromoted -= OnPromoted;
        }

        private void OnPromoted(DiceType diceType, int tier)
        {
            ShowNext();
        }

        private void ShowNext()
        {
            PromotionManager manager = PromotionManager.Instance;
            if (manager == null || !manager.HasPendingPromotion)
                return;

            UIConfirmDialog dialog = GameContainer.UI?.Get<UIConfirmDialog>();
            if (dialog == null)
                return;

            // 다른 알림(환급 등)이 떠 있으면 그것을 덮지 않는다 — 다음 승급 이벤트나 다음 로비 진입 때 뜬다.
            if (dialog.isEnter)
                return;

            manager.TakePendingPromotion(out DiceType diceType, out int tier);

            string message = "<b>" + PromotionText.DiceName(diceType) + "</b> " + tier + "단계 승급 완료!\n"
                + "<size=28><color=#7FE3FF>" + PromotionText.Describe(diceType, tier) + "</color>\n"
                + PromotionText.CommonLine + "</size>";

            dialog.transform.SetAsLastSibling();
            dialog.Open("승급 완료", message, "확인", null, ShowNext);
        }
    }
}

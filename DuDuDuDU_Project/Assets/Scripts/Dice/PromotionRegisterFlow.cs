using System;
using OJ.Core;
using OJ.DI;
using OJ.UI;

namespace OJ.Dice
{
    /// <summary>
    /// "이 다이스로 승급을 시작할까요?" 확인 창. 다이스 목록의 승급 버튼, 승급 탭의 대기 목록, 다이스 정보 창이 모두 이것을 부른다 —
    /// 세 곳이 각자 문구를 가지면 한 곳만 고쳐진다.
    ///
    /// 등록하면 승급 큐에 들어가고 그때부터 쓴 분만 미션으로 센다(<see cref="PromotionManager.TryRegister"/>).
    /// 등록 뒤 24시간은 다른 다이스로 바꿀 수 없다(<see cref="PromotionRules.ReplaceLockHours"/>). 교체 잠금 중이면 알림만 띄운다.
    /// </summary>
    public static class PromotionRegisterFlow
    {
        /// <summary>확인 창을 띄운다. 등록에 성공하면 <paramref name="onRegistered"/> 를 부른다.</summary>
        public static void Open(DiceType diceType, Action onRegistered = null)
        {
            PromotionManager manager = PromotionManager.Instance;
            UIConfirmDialog confirm = GameContainer.UI?.Get<UIConfirmDialog>();
            if (manager == null || confirm == null || !PromotionManager.IsPromotable(diceType))
                return;

            DateTime now = DateTime.UtcNow;
            PromotionRegisterResult result = manager.CanRegister(diceType, now);
            int targetTier = manager.GetTier(diceType) + 1;
            string name = PromotionText.DiceName(diceType);

            confirm.transform.SetAsLastSibling();

            switch (result)
            {
                case PromotionRegisterResult.Ok:
                    break;

                case PromotionRegisterResult.ReplaceLocked:
                    manager.TryGetQueue(out PromotionQueueView queue);
                    confirm.Open("승급 진행 중",
                        PromotionText.DiceName(queue.DiceType) + " 승급 중이라\n"
                        + PromotionText.FormatLock(manager.ReplaceLockRemaining(now)) + " 뒤에 바꿀 수 있어요.",
                        "확인", null, null);
                    return;

                case PromotionRegisterResult.LevelTooLow:
                    confirm.Open("승급",
                        "Lv." + PromotionRules.RequiredDiceLevel(targetTier) + " 이 되면 승급할 수 있어요.",
                        "확인", null, null);
                    return;

                default:
                    // 이미 진행 중이거나 다 마쳤다 — 버튼이 안 보여야 하는 상태라 조용히 넘어간다.
                    return;
            }

            string message = PromotionText.RegisterMessage(name, targetTier,
                manager.TryGetQueue(out PromotionQueueView current) ? PromotionText.DiceName(current.DiceType) : null);

            confirm.Open("승급 시작", message, "확인", "취소", () =>
            {
                if (manager.TryRegister(diceType, DateTime.UtcNow) == PromotionRegisterResult.Ok)
                    onRegistered?.Invoke();
            });
        }
    }
}

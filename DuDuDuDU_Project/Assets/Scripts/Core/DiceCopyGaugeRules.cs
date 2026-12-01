using System;

namespace OJ.Core
{
    /// <summary>
    /// 카피 선택상자의 게이지 규칙. 엔진을 쓰지 않는다.
    ///
    /// 게이지가 꽉 차는 값은 "다음 레벨업"이 아니라 <b>다음 승급 요구 레벨까지 드는 카피 합</b>이다
    /// (2026-12-01 사용자 요청 — 레퍼런스처럼 "이만큼 모으면 승급할 수 있다"가 한눈에 보여야 한다).
    /// 승급 요구 레벨은 <see cref="PromotionRules.RequiredLevels"/>(5/15/30)가 정본이다.
    /// </summary>
    public static class DiceCopyGaugeRules
    {
        /// <summary>
        /// 지금 레벨보다 높은 첫 승급 요구 레벨. 남은 승급이 없거나(최대 단계) 요구 레벨을 모두 넘었으면 최대 레벨.
        /// <paramref name="tier"/> 는 지금 승급 단계, <paramref name="maxTier"/> 는 이 다이스의 최대 단계다.
        /// </summary>
        public static int NextPromotionLevel(int level, int tier, int maxTier, int maxLevel)
        {
            for (int target = Math.Max(1, tier + 1); target <= maxTier; target++)
            {
                int need = PromotionRules.RequiredDiceLevel(target);
                if (need > level)
                    return Math.Min(need, maxLevel);
            }

            return maxLevel;
        }

        /// <summary>지금 레벨에서 <paramref name="targetLevel"/> 까지 올리는 데 드는 카피 합. 이미 넘었으면 0.</summary>
        public static int CopiesToLevel(int level, int targetLevel)
        {
            if (targetLevel <= level)
                return 0;

            return DiceCopyCurve.CumulativeCopies(targetLevel) - DiceCopyCurve.CumulativeCopies(Math.Max(1, level));
        }

        /// <summary>
        /// 게이지 두 칸: 이미 가진 몫(<paramref name="owned"/>)과 그 뒤에 더해질 몫(<paramref name="added"/>).
        /// 둘 다 0~1 이고 합이 1 을 넘지 않는다. 필요량이 0 이면 꽉 찬 것으로 본다.
        /// </summary>
        public static void Fill(int owned, int added, int need, out float ownedFill, out float addedFill)
        {
            if (need <= 0)
            {
                ownedFill = 1f;
                addedFill = 0f;
                return;
            }

            ownedFill = Clamp01((float)Math.Max(0, owned) / need);
            float total = Clamp01((float)(Math.Max(0, owned) + Math.Max(0, added)) / need);
            addedFill = total - ownedFill;
        }

        private static float Clamp01(float value)
        {
            return value < 0f ? 0f : (value > 1f ? 1f : value);
        }
    }
}

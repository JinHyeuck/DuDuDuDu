using System;

namespace OJ.Core
{
    /// <summary>
    /// 다이스 탭 목록의 정렬 키. 우선순위는 <b>획득 유무 → 레어리티 → 승급 단계 → 레벨</b>이고 전부 큰 쪽이 앞이다
    /// (보유한 것, 레어(킹 포함, 같은 위상), 승급 단계가 높은 것, 레벨이 높은 것).
    /// 키가 같으면 호출부가 원래 순서(기본 배치)로 가른다.
    /// </summary>
    public static class DiceListSortRules
    {
        public const int MaxTier = 9;
        public const int MaxLevel = 999;

        /// <summary>클수록 앞. 네 값이 자리를 나눠 쓰므로 윗 우선순위가 아래를 항상 이긴다.</summary>
        public static long SortKey(bool owned, bool rare, int promotionTier, int level)
        {
            long tier = Math.Max(0, Math.Min(MaxTier, promotionTier));
            long lv = Math.Max(0, Math.Min(MaxLevel, level));
            return (owned ? 1_000_000L : 0L) + (rare ? 100_000L : 0L) + tier * 1_000L + lv;
        }
    }
}

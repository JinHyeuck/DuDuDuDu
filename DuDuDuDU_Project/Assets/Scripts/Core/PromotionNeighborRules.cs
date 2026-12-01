using System.Collections.Generic;

namespace OJ.Core
{
    /// <summary>
    /// 자리(이웃) 승급 효과의 <b>범위 계산</b>. 보드를 모르는 순수 규칙이라 헤드리스 테스트가 돈다.
    ///
    /// 단계가 오를수록 범위가 넓어진다(2026-12-01 사용자 확정): T1 좌우 → T2 상하좌우 → T3 8방향.
    /// 칸 번호는 <c>UIBoard</c> 의 그리드 순서(행 우선) — 칸 = 줄 × 열 수 + 열.
    /// 빈 칸·잠긴 칸은 여기서 거르지 않는다. 호출부가 다이스가 있는 칸만 쓴다.
    /// </summary>
    public static class PromotionNeighborRules
    {
        public enum Range
        {
            None,
            Sides,
            Cross,
            All8,
        }

        public static Range RangeOf(int tier)
        {
            if (tier >= 3) return Range.All8;
            if (tier == 2) return Range.Cross;
            if (tier == 1) return Range.Sides;
            return Range.None;
        }

        /// <summary><paramref name="slot"/> 의 이웃 칸 번호를 <paramref name="into"/> 에 채운다(먼저 비운다).</summary>
        public static void Neighbors(int slot, int columns, int slotCount, int tier, List<int> into)
        {
            into.Clear();
            Range range = RangeOf(tier);
            if (range == Range.None || columns <= 0 || slot < 0 || slot >= slotCount)
                return;

            int row = slot / columns;
            int col = slot % columns;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                        continue;

                    if (range == Range.Sides && dy != 0)
                        continue;

                    if (range == Range.Cross && dx != 0 && dy != 0)
                        continue;

                    int c = col + dx;
                    int r = row + dy;
                    if (c < 0 || c >= columns || r < 0)
                        continue;

                    int index = r * columns + c;
                    if (index < slotCount)
                        into.Add(index);
                }
            }
        }

        /// <summary>두 칸이 <paramref name="tier"/> 범위 안의 이웃인가.</summary>
        public static bool IsNeighbor(int center, int other, int columns, int tier)
        {
            if (columns <= 0 || center < 0 || other < 0 || center == other)
                return false;

            Range range = RangeOf(tier);
            if (range == Range.None)
                return false;

            int dx = other % columns - center % columns;
            int dy = other / columns - center / columns;
            if (dx < -1 || dx > 1 || dy < -1 || dy > 1)
                return false;

            switch (range)
            {
                case Range.Sides: return dy == 0;
                case Range.Cross: return dx == 0 || dy == 0;
                default: return true;
            }
        }
    }
}

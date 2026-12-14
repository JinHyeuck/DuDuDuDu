using System.Collections.Generic;
using NUnit.Framework;

namespace OJ.Core.Tests
{
    /// <summary>
    /// 자리(이웃) 승급 효과의 범위. 전투 보드는 8열이고 칸 번호는 행 우선이다(칸 = 줄 × 8 + 열).
    /// T1 좌우 → T2 상하좌우 → T3 8방향, 가장자리에서는 그만큼 준다.
    /// </summary>
    public class PromotionNeighborRulesTests
    {
        private const int Columns = 8;
        private const int Slots = 32; // 8열 × 4줄

        private static List<int> Of(int slot, int tier, int slotCount = Slots)
        {
            var list = new List<int>();
            PromotionNeighborRules.Neighbors(slot, Columns, slotCount, tier, list);
            list.Sort();
            return list;
        }

        [Test]
        public void TierZeroHasNoNeighbors()
        {
            CollectionAssert.IsEmpty(Of(10, 0));
        }

        [Test]
        public void MiddleSlotGrowsTwoFourEight()
        {
            // 칸 10 = 1줄 2열.
            CollectionAssert.AreEqual(new[] { 9, 11 }, Of(10, 1));
            CollectionAssert.AreEqual(new[] { 2, 9, 11, 18 }, Of(10, 2));
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 9, 11, 17, 18, 19 }, Of(10, 3));
        }

        [Test]
        public void CornerLosesOutsideCells()
        {
            CollectionAssert.AreEqual(new[] { 1 }, Of(0, 1));
            CollectionAssert.AreEqual(new[] { 1, 8 }, Of(0, 2));
            CollectionAssert.AreEqual(new[] { 1, 8, 9 }, Of(0, 3));
        }

        [Test]
        public void RowEdgeDoesNotWrapToNextRow()
        {
            // 칸 7 은 0줄 끝. 오른쪽 이웃이 다음 줄 첫 칸(8)이 되면 안 된다.
            CollectionAssert.AreEqual(new[] { 6 }, Of(7, 1));
            CollectionAssert.AreEqual(new[] { 6, 14, 15 }, Of(7, 3));
        }

        [Test]
        public void BottomRowStopsAtSlotCount()
        {
            CollectionAssert.AreEqual(new[] { 19, 26 }, Of(27, 2, 28));
        }

        [TestCase(10, 11, 1, true)]
        [TestCase(10, 18, 1, false)]
        [TestCase(10, 18, 2, true)]
        [TestCase(10, 19, 2, false)]
        [TestCase(10, 19, 3, true)]
        [TestCase(7, 8, 3, false)]
        [TestCase(10, 10, 3, false)]
        [TestCase(10, 12, 3, false)]
        public void IsNeighborMatchesRange(int center, int other, int tier, bool expected)
        {
            Assert.AreEqual(expected, PromotionNeighborRules.IsNeighbor(center, other, Columns, tier));
        }

        [Test]
        public void NeighborsAndIsNeighborAgree()
        {
            for (int tier = 1; tier <= 3; tier++)
            {
                for (int center = 0; center < Slots; center++)
                {
                    List<int> list = Of(center, tier);
                    for (int other = 0; other < Slots; other++)
                        Assert.AreEqual(list.Contains(other), PromotionNeighborRules.IsNeighbor(center, other, Columns, tier), $"t{tier} {center}->{other}");
                }
            }
        }
    }
}
